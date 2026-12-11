using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KopukGaraj
{
    public struct WashMetrics { public float clean, foam, wet, spots, scratch, wax, stains, bird, bug, sap; }

    public struct ToolStats { public float removed, scratch, wetDry, stainRemoved; public int stainTouched; }

    /// Herhangi bir araç modelini yıkanabilir yapar.
    /// Aracın çevresi 4 cm'lik küplerden oluşan bir ızgaraya bölünür; her küpte toz, yol kiri, köpük, su,
    /// gevşeme, cila, kireç lekesi, çizik ve kimyasal değeri tutulur. Görüntü WashOverlay shader'ı ile çizilir.
    public class WashableCar : MonoBehaviour
    {
        public WashMetrics metrics;
        public bool Ready { get; private set; }
        /// Kir ızgarası başlangıçtan beri değişti mi (ortak oyunda sonradan katılana gönderilir)
        public bool Touched { get; private set; }
        public float SurfaceCount => surface != null ? surface.Length : 1;

        float cell = 0.04f;
        Vector3 bmin, bsize;
        int nx, ny, nz, N;
        float[] dust, grime, foam, water, loosen, wax, spots, scratch, chem;
        float[] stain, soak; byte[] stype;          // lekeler: miktar, ıslanıp yumuşama, tür (1 kuş, 2 böcek, 3 reçine)
        float[] stain0 = new float[4];             // türlere göre başlangıç toplamı
        Texture3D texC; byte[] bufC;
        public bool HasStain(int type) => stain0[type] > 0;
        Vector3[] nrm;
        byte[] flag;           // 0 boş, 1 kabuk (yüzeye yakın), 2 dış yüzey
        int[] shell, surface;  // kabuk ve görünür dış yüzey indeksleri
        float[] vis0;
        Texture3D texA, texB;
        byte[] bufA, bufB;
        Material mat;
        bool texDirty;
        float uploadT;

        static readonly int IdDirt = Shader.PropertyToID("_DirtTex"), IdState = Shader.PropertyToID("_StateTex"),
            IdStain = Shader.PropertyToID("_StainTex"), IdMin = Shader.PropertyToID("_BoundsMin"), IdSize = Shader.PropertyToID("_BoundsSize"),
            IdW0 = Shader.PropertyToID("_W2C0"), IdW1 = Shader.PropertyToID("_W2C1"), IdW2 = Shader.PropertyToID("_W2C2");

        /// Dünya > araç dönüşümü malzemenin kendi tamponunda durmalı; aksi halde SRP Batcher onu araç başına göndermez ve katman yanlış araçta ya da hiç çizilmez
        void PushTransform() { var m = transform.worldToLocalMatrix; mat.SetVector(IdW0, m.GetRow(0)); mat.SetVector(IdW1, m.GetRow(1)); mat.SetVector(IdW2, m.GetRow(2)); }

        int Idx(int x, int y, int z) => x + y * nx + z * nx * ny;

        public void Init(Material overlayTemplate, DirtPreset preset, int seed)
        {
            var w2c = transform.worldToLocalMatrix;
            var meshes = new List<(Mesh mesh, Matrix4x4 m, Renderer r)>();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r.gameObject.name == "WashOverlay" || r.gameObject.name == "TemasGolgesi" || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.GetComponent<TextMesh>()) continue;
                if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf && mf.sharedMesh) meshes.Add((mf.sharedMesh, w2c * r.transform.localToWorldMatrix, r));
                }
                else if (r is SkinnedMeshRenderer smr && smr.sharedMesh)
                {
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    var t = r.transform;
                    meshes.Add((baked, w2c * Matrix4x4.TRS(t.position, t.rotation, Vector3.one), r));
                }
            }
            if (meshes.Count == 0) return;

            // sınırlar
            Vector3 mn = Vector3.one * 1e9f, mx = -Vector3.one * 1e9f;
            var vbuf = new List<Vector3>();
            foreach (var (mesh, m, _) in meshes)
            {
                if (!mesh.isReadable) continue;
                mesh.GetVertices(vbuf);
                foreach (var v in vbuf) { var p = m.MultiplyPoint3x4(v); mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p); }
            }
            if (mn.x > mx.x) return;
            mn -= Vector3.one * 0.12f; mx += Vector3.one * 0.12f;
            Vector3 sz = mx - mn;
            cell = 0.04f;
            while ((sz.x / cell + 1) * (sz.y / cell + 1) * (sz.z / cell + 1) > 700000) cell += 0.005f;
            nx = Mathf.CeilToInt(sz.x / cell) + 1; ny = Mathf.CeilToInt(sz.y / cell) + 1; nz = Mathf.CeilToInt(sz.z / cell) + 1;
            N = nx * ny * nz;
            bmin = mn; bsize = new Vector3(nx * cell, ny * cell, nz * cell);

            // yüzeyleri örnekle
            var occ = new bool[N];
            var sumN = new Vector3[N];
            var rnd = new System.Random(seed);
            var nbuf = new List<Vector3>();
            var tris = new List<int>();
            float sampleArea = cell * cell * 0.3f;
            foreach (var (mesh, m, _) in meshes)
            {
                if (!mesh.isReadable) continue;
                mesh.GetVertices(vbuf); mesh.GetNormals(nbuf);
                bool hasN = nbuf.Count == vbuf.Count;
                var pv = new Vector3[vbuf.Count]; var pn = new Vector3[vbuf.Count];
                for (int i = 0; i < vbuf.Count; i++) { pv[i] = m.MultiplyPoint3x4(vbuf[i]); pn[i] = hasN ? m.MultiplyVector(nbuf[i]).normalized : Vector3.zero; }
                for (int sm = 0; sm < mesh.subMeshCount; sm++)
                {
                    if (mesh.GetTopology(sm) != MeshTopology.Triangles) continue;
                    mesh.GetTriangles(tris, sm);
                    for (int t = 0; t + 2 < tris.Count; t += 3)
                    {
                        int ia = tris[t], ib = tris[t + 1], ic = tris[t + 2];
                        Vector3 a = pv[ia], b = pv[ib], c = pv[ic];
                        Vector3 cr = Vector3.Cross(b - a, c - a);
                        float area = cr.magnitude * 0.5f;
                        int samples = Mathf.Clamp(Mathf.CeilToInt(area / sampleArea), 1, 6000);
                        Vector3 fn = hasN ? (pn[ia] + pn[ib] + pn[ic]).normalized : cr.normalized;
                        for (int s = 0; s < samples; s++)
                        {
                            float r1 = (float)rnd.NextDouble(), r2 = (float)rnd.NextDouble();
                            if (r1 + r2 > 1) { r1 = 1 - r1; r2 = 1 - r2; }
                            Vector3 p = samples == 1 ? (a + b + c) / 3f : a + (b - a) * r1 + (c - a) * r2;
                            int x = (int)((p.x - bmin.x) / cell), y = (int)((p.y - bmin.y) / cell), z = (int)((p.z - bmin.z) / cell);
                            if (x < 0 || y < 0 || z < 0 || x >= nx || y >= ny || z >= nz) continue;
                            int id = Idx(x, y, z);
                            occ[id] = true; sumN[id] += fn;
                        }
                    }
                }
            }

            // dışarıdan doldurma: araç dışındaki hava
            var outside = new bool[N];
            var q = new Queue<int>();
            for (int z = 0; z < nz; z++) for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
            {
                if (x == 0 || y == 0 || z == 0 || x == nx - 1 || y == ny - 1 || z == nz - 1)
                {
                    int id = Idx(x, y, z);
                    if (!occ[id] && !outside[id]) { outside[id] = true; q.Enqueue(id); }
                }
            }
            int sxy = nx * ny;
            while (q.Count > 0)
            {
                int id = q.Dequeue();
                int x = id % nx, y = (id / nx) % ny, z = id / sxy;
                void Visit(int j) { if (!occ[j] && !outside[j]) { outside[j] = true; q.Enqueue(j); } }
                if (x > 0) Visit(id - 1); if (x < nx - 1) Visit(id + 1);
                if (y > 0) Visit(id - nx); if (y < ny - 1) Visit(id + nx);
                if (z > 0) Visit(id - sxy); if (z < nz - 1) Visit(id + sxy);
            }

            // dış yüzey ve normaller
            flag = new byte[N]; nrm = new Vector3[N];
            var surf = new List<int>();
            for (int z = 1; z < nz - 1; z++) for (int y = 1; y < ny - 1; y++) for (int x = 1; x < nx - 1; x++)
            {
                int id = Idx(x, y, z);
                if (!occ[id]) continue;
                Vector3 outDir = Vector3.zero;
                if (outside[id - 1]) outDir.x -= 1; if (outside[id + 1]) outDir.x += 1;
                if (outside[id - nx]) outDir.y -= 1; if (outside[id + nx]) outDir.y += 1;
                if (outside[id - sxy]) outDir.z -= 1; if (outside[id + sxy]) outDir.z += 1;
                if (outDir == Vector3.zero)
                {
                    // çapraz komşulara da bak (ince parçalar)
                    bool any = false;
                    for (int dz = -1; dz <= 1 && !any; dz++) for (int dy = -1; dy <= 1 && !any; dy++) for (int dx = -1; dx <= 1 && !any; dx++)
                        if (outside[id + dx + dy * nx + dz * sxy]) { any = true; outDir = new Vector3(dx, dy, dz); }
                    if (!any) continue;
                }
                outDir.Normalize();
                Vector3 n = sumN[id];
                n = n.sqrMagnitude > 1e-6f ? n.normalized : outDir;
                if (Vector3.Dot(n, outDir) < -0.2f) n = -n;
                n = (n + outDir * 0.6f).normalized;
                nrm[id] = n; flag[id] = 2; surf.Add(id);
            }
            // kabuk: yüzeyin 2 küp çevresi (görüntü yumuşak örneklensin diye)
            var shellList = new List<int>(surf);
            foreach (int id in surf)
            {
                int x = id % nx, y = (id / nx) % ny, z = id / sxy;
                for (int dz = -2; dz <= 2; dz++) for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++)
                {
                    int xx = x + dx, yy = y + dy, zz = z + dz;
                    if (xx < 0 || yy < 0 || zz < 0 || xx >= nx || yy >= ny || zz >= nz) continue;
                    int j = Idx(xx, yy, zz);
                    if (flag[j] != 0) continue;
                    flag[j] = 1; nrm[j] = nrm[id]; shellList.Add(j);
                }
            }
            shell = shellList.ToArray();

            // görünür yüzey: alt taraf ve zemin teması sayılmaz
            var vis = new List<int>();
            foreach (int id in surf)
            {
                float py = bmin.y + ((id / nx) % ny + 0.5f) * cell;
                if (nrm[id].y < -0.6f || py < 0.06f) continue;
                vis.Add(id);
            }
            surface = vis.ToArray();

            dust = new float[N]; grime = new float[N]; foam = new float[N]; water = new float[N]; loosen = new float[N];
            wax = new float[N]; spots = new float[N]; scratch = new float[N]; chem = new float[N];
            vis0 = new float[surface.Length];
            stain = new float[N]; soak = new float[N]; stype = new byte[N];
            if (preset != null) { SeedDirt(preset, seed); SeedStains(preset, seed); }

            texA = new Texture3D(nx, ny, nz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "KirIzgarasi" };
            texB = new Texture3D(nx, ny, nz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "DurumIzgarasi" };
            texC = new Texture3D(nx, ny, nz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "LekeIzgarasi" };
            bufA = new byte[N * 4]; bufB = new byte[N * 4]; bufC = new byte[N * 4];

            mat = new Material(overlayTemplate);
            mat.SetTexture(IdDirt, texA); mat.SetTexture(IdState, texB); mat.SetTexture(IdStain, texC);
            mat.SetVector(IdMin, bmin); mat.SetVector(IdSize, bsize);
            PushTransform();

            foreach (var (mesh, _, r) in meshes)
            {
                var go = new GameObject("WashOverlay");
                go.layer = r.gameObject.layer;
                go.transform.SetParent(r.transform, false);
                if (r is SkinnedMeshRenderer) { go.transform.localScale = new Vector3(1 / r.transform.lossyScale.x, 1 / r.transform.lossyScale.y, 1 / r.transform.lossyScale.z); }
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                var mats = new Material[Mathf.Max(1, mesh.subMeshCount)];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                mr.lightProbeUsage = LightProbeUsage.Off;
                if (r is MeshRenderer && !r.GetComponent<Collider>() && mesh.isReadable)
                {
                    var mc = r.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                }
            }
            Ready = true;
            Upload();
            Measure();
        }

        void SeedDirt(DirtPreset P, int seed)
        {
            float sd = (seed % 1000) * 0.0371f;
            float zf = bmin.z + bsize.z - 0.12f, zr = bmin.z + 0.12f;
            var visIndex = new Dictionary<int, int>(surface.Length);
            for (int k = 0; k < surface.Length; k++) visIndex[surface[k]] = k;
            foreach (int id in shell)
            {
                int x = id % nx, y = (id / nx) % ny, z = id / (nx * ny);
                float px = bmin.x + (x + 0.5f) * cell, py = bmin.y + (y + 0.5f) * cell, pz = bmin.z + (z + 0.5f) * cell;
                Vector3 n = nrm[id];
                float n1 = Noise.Fbm(px * 1.7f + sd, py * 1.7f, pz * 1.7f), n2 = Noise.Fbm(px * 4.3f, py * 4.3f + sd, pz * 4.3f);
                float low = Noise.Smooth(0.9f, 0.25f, py), top = Mathf.Max(0, n.y);
                float front = Noise.Smooth(zf - 0.55f, zf + 0.05f, pz) * (n.z > 0.2f ? 1f : 0.35f);
                float rear = Noise.Smooth(zr + 0.4f, zr - 0.05f, pz) * 0.5f;
                float d = P.dust * (0.2f + 0.6f * n1 * n1) + top * 0.3f * P.dust + low * P.mud * 0.6f * n1 + rear * 0.25f;
                float g = P.grime * (0.3f + 0.6f * n2) + low * P.mud * (0.4f + 0.7f * n2) + front * P.bugs * (n2 > 0.42f ? 0.85f : 0.3f) + rear * 0.25f;
                // jant bölgesi: alçak ve yan yüzeyler fren tozuyla koyu
                if (py < 0.75f && Mathf.Abs(n.x) > 0.6f) g += 0.25f * low;
                dust[id] = Mathf.Clamp01(d); grime[id] = Mathf.Clamp01(g);
                if (visIndex.TryGetValue(id, out int k)) vis0[k] = Noise.Smooth(0.1f, 0.8f, dust[id] + grime[id]);
            }
        }

        /// Kuş pisliği (üst yüzeyler), böcek kalıntısı (ön yüzler), ağaç reçinesi (üst yüzeyler) yerleştirir.
        void SeedStains(DirtPreset P, int seed)
        {
            var r = new System.Random(seed * 7 + 3);
            float zf = bmin.z + bsize.z - 0.12f;
            var top = new List<int>(); var front = new List<int>();
            foreach (int id in surface)
            {
                var n = nrm[id];
                float pz = bmin.z + (id / (nx * ny) + 0.5f) * cell, py = bmin.y + ((id / nx) % ny + 0.5f) * cell;
                if (n.y > 0.6f) top.Add(id);
                if (n.z > 0.35f && pz > zf - 0.7f && py > 0.25f) front.Add(id);
            }
            void Blob(int center, float radius, byte type)
            {
                int cx = center % nx, cy = (center / nx) % ny, cz = center / (nx * ny);
                int rr = Mathf.CeilToInt(radius / cell) + 1;
                for (int z = Mathf.Max(0, cz - rr); z <= Mathf.Min(nz - 1, cz + rr); z++)
                for (int y = Mathf.Max(0, cy - rr); y <= Mathf.Min(ny - 1, cy + rr); y++)
                for (int x = Mathf.Max(0, cx - rr); x <= Mathf.Min(nx - 1, cx + rr); x++)
                {
                    int id = Idx(x, y, z);
                    if (flag[id] == 0) continue;
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy) + (z - cz) * (z - cz)) * cell;
                    float wob = 0.75f + 0.5f * Noise.Value(x * 0.9f + seed, y * 0.9f, z * 0.9f);
                    if (d > radius * wob) continue;
                    float v = Mathf.Clamp01(1.2f - d / (radius * wob) * 0.4f);
                    if (v > stain[id]) { stain[id] = v; stype[id] = type; }
                }
            }
            int birds = r.Next(0, 4) + (P.dust > 0.8f ? 2 : 0);
            for (int i = 0; i < birds && top.Count > 0; i++) Blob(top[r.Next(top.Count)], 0.05f + (float)r.NextDouble() * 0.04f, 1);
            int bugPatches = P.bugs > 0.5f ? 3 + r.Next(3) : r.Next(0, 2);
            for (int i = 0; i < bugPatches && front.Count > 0; i++) Blob(front[r.Next(front.Count)], 0.14f + (float)r.NextDouble() * 0.12f, 2);
            if (r.NextDouble() < 0.45 && top.Count > 0) for (int i = 0; i < 1 + r.Next(2); i++) Blob(top[r.Next(top.Count)], 0.1f + (float)r.NextDouble() * 0.06f, 3);
            for (int k = 0; k < 4; k++) stain0[k] = 0;
            foreach (int id in surface) stain0[stype[id]] += stain[id];
        }

        void LateUpdate()
        {
            if (!Ready) return;
            PushTransform();
            uploadT -= Time.deltaTime;
            if (texDirty && uploadT <= 0) { Upload(); uploadT = 0.08f; }
        }

        void Upload()
        {
            foreach (int id in shell)
            {
                int j = id * 4;
                bufA[j] = B(dust[id]); bufA[j + 1] = B(grime[id]); bufA[j + 2] = B(foam[id]); bufA[j + 3] = B(water[id]);
                bufB[j] = B(wax[id]); bufB[j + 1] = B(spots[id]); bufB[j + 2] = B(scratch[id]); bufB[j + 3] = B(chem[id]);
                bufC[j] = B(stain[id]); bufC[j + 1] = (byte)(stype[id] * 85); bufC[j + 2] = B(soak[id]);
            }
            texA.SetPixelData(bufA, 0); texA.Apply(false);
            texB.SetPixelData(bufB, 0); texB.Apply(false);
            texC.SetPixelData(bufC, 0); texC.Apply(false);
            texDirty = false;
        }
        static byte B(float v) => (byte)(Mathf.Clamp01(v) * 255f + 0.5f);

        /// Mağaza görüntüleri ve testler için: kiri oranla azaltır, köpük, ıslaklık ve cilayı doğrudan ayarlar.
        public void DebugSet(float dirtScale, float foamV, float wetV, float waxV)
        {
            if (!Ready) return;
            Touched = true;
            foreach (int id in shell)
            {
                dust[id] *= dirtScale; grime[id] *= dirtScale; stain[id] *= dirtScale;
                foam[id] = foamV; water[id] = wetV; wax[id] = waxV;
                spots[id] = 0; scratch[id] = 0; chem[id] = 0;
            }
            texDirty = true; uploadT = 0;
            Measure();
        }

        /// Aletin etkisini bir küre içindeki küplere uygular.
        public void Apply(ToolType tool, Vector3 worldPoint, Vector3 worldDir, float radius, float dt, float power, float mv, float mittDirt, float scrMult, ref ToolStats st)
        {
            if (!Ready) return;
            Touched = true;
            if (NetSync.Recording) NetSync.RecordStroke(this, tool, worldPoint, worldDir, radius, dt, power, mv, mittDirt, scrMult);
            Vector3 p = transform.InverseTransformPoint(worldPoint);
            Vector3 d = transform.InverseTransformDirection(worldDir).normalized;
            int r = Mathf.CeilToInt(radius / cell);
            int cx = (int)((p.x - bmin.x) / cell), cy = (int)((p.y - bmin.y) / cell), cz = (int)((p.z - bmin.z) / cell);
            float r2 = radius * radius;
            for (int z = Mathf.Max(0, cz - r); z <= Mathf.Min(nz - 1, cz + r); z++)
            for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(ny - 1, cy + r); y++)
            for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(nx - 1, cx + r); x++)
            {
                int id = Idx(x, y, z);
                if (flag[id] == 0) continue;
                float ex = bmin.x + (x + 0.5f) * cell - p.x, ey = bmin.y + (y + 0.5f) * cell - p.y, ez = bmin.z + (z + 0.5f) * cell - p.z;
                float dd = ex * ex + ey * ey + ez * ez;
                if (dd > r2) continue;
                float f = -Vector3.Dot(nrm[id], d);
                if (f < 0.08f) continue;
                float w = (1 - dd / r2) * Mathf.Min(1, f * 1.6f);
                Op(tool, id, w, dt, power, mv, mittDirt, scrMult, ref st);
            }
            texDirty = true;
        }

        void Op(ToolType tool, int i, float w, float dt, float pow, float mv, float mittDirt, float scrMult, ref ToolStats st)
        {
            switch (tool)
            {
                case ToolType.Pressure:
                {
                    float a = dt * w * pow;
                    dust[i] = Mathf.Max(0, dust[i] - a * 1.3f);
                    float lo = loosen[i];
                    float floorG = 0.3f * (1 - 0.8f * lo);
                    if (grime[i] > floorG) grime[i] = Mathf.Max(floorG, grime[i] - a * (0.07f + 0.6f * lo));
                    foam[i] = Mathf.Max(0, foam[i] - a * 2.2f);
                    chem[i] = Mathf.Max(0, chem[i] - a * 2.5f);
                    water[i] = Mathf.Min(1, water[i] + dt * w * 4f);
                    soak[i] = Mathf.Min(1, soak[i] + dt * w * 0.8f);
                    if (stain[i] > 0)
                    {
                        float s0 = stain[i];
                        if (stype[i] == 1 && soak[i] > 0.55f) stain[i] = Mathf.Max(0, stain[i] - a * 1.2f);
                        else if (stype[i] == 2) stain[i] = Mathf.Max(0, stain[i] - a * 1.1f * Mathf.Max(0, loosen[i] - 0.3f));
                        if (flag[i] == 2) { st.stainRemoved += s0 - stain[i]; st.stainTouched = stype[i]; }
                    }
                    break;
                }
                case ToolType.Foam:
                {
                    float a = dt * w * pow;
                    foam[i] = Mathf.Min(1.2f, foam[i] + a * 6f);
                    water[i] = Mathf.Min(1, water[i] + a * 2f);
                    soak[i] = Mathf.Min(1, soak[i] + a * 0.3f);
                    break;
                }
                case ToolType.Clay:
                {
                    // kil bar: kayganlaştırılmış (ıslak/köpüklü) yüzeyde yapışık kirleri söker
                    float a = dt * w * mv;
                    if (a <= 0) return;
                    float lube = Mathf.Clamp01(foam[i] + water[i] * 0.6f);
                    if (lube < 0.3f)
                    {
                        float scr = a * 0.9f * scrMult;
                        scratch[i] = Mathf.Min(1, scratch[i] + scr);
                        if (flag[i] == 2) { st.scratch += scr; st.wetDry += a; }
                    }
                    float s0 = stain[i];
                    if (stype[i] == 3) stain[i] = Mathf.Max(0, stain[i] - a * 2.5f * (0.3f + lube));
                    else if (stype[i] == 2) stain[i] = Mathf.Max(0, stain[i] - a * 2f);
                    else if (stype[i] == 1) stain[i] = Mathf.Max(0, stain[i] - a * 0.4f);
                    if (flag[i] == 2 && s0 > 0) { st.stainRemoved += s0 - stain[i]; st.stainTouched = stype[i]; }
                    spots[i] = Mathf.Max(0, spots[i] - a * 0.8f * lube);
                    grime[i] = Mathf.Max(0, grime[i] - a * 0.8f);
                    break;
                }
                case ToolType.Chem:
                {
                    float a = dt * w * 3f;
                    loosen[i] = Mathf.Min(1, loosen[i] + a * 0.8f);
                    chem[i] = Mathf.Min(1, chem[i] + a * 1.5f);
                    water[i] = Mathf.Min(1, water[i] + a);
                    break;
                }
                case ToolType.Mitt:
                {
                    float a = dt * w * mv;
                    if (a <= 0) return;
                    float lube = Mathf.Clamp01(foam[i] + water[i] * 0.55f);
                    float d0 = dust[i], g0 = grime[i];
                    float nd = Mathf.Max(0, d0 - a * 3.2f), ng = Mathf.Max(0, g0 - a * 3f * (0.35f + 0.65f * lube));
                    if (flag[i] == 2) st.removed += d0 - nd + g0 - ng;
                    dust[i] = nd; grime[i] = ng;
                    float scr = a * (0.35f * (1 - lube) * (1 - lube) + 1.25f * Mathf.Min(1, d0) * (1 - 0.4f * lube) + 0.6f * mittDirt * mittDirt) * scrMult;
                    scratch[i] = Mathf.Min(1, scratch[i] + scr);
                    if (flag[i] == 2) { st.scratch += scr; if (lube < 0.3f) st.wetDry += a; }
                    spots[i] = Mathf.Max(0, spots[i] - a * 0.5f * lube);
                    foam[i] = Mathf.Min(1, foam[i] + a * 0.35f);
                    water[i] = Mathf.Min(1, water[i] + a * 0.25f);
                    if (stain[i] > 0)
                    {
                        float s0 = stain[i];
                        if (stype[i] == 1)
                        {
                            // yumuşamamış kuş pisliği kumlu ve aşındırıcıdır
                            if (soak[i] > 0.35f) stain[i] = Mathf.Max(0, stain[i] - a * 2.5f);
                            else { float bscr = a * 1.6f * scrMult; scratch[i] = Mathf.Min(1, scratch[i] + bscr); if (flag[i] == 2) { st.scratch += bscr; st.wetDry += a; } }
                        }
                        else if (stype[i] == 2) stain[i] = Mathf.Max(0, stain[i] - a * 0.8f * (0.3f + loosen[i]));
                        if (flag[i] == 2) { st.stainRemoved += s0 - stain[i]; st.stainTouched = stype[i]; }
                    }
                    break;
                }
                case ToolType.Towel:
                {
                    float a = dt * w * mv;
                    if (a <= 0) return;
                    water[i] = Mathf.Max(0, water[i] - a * 4.5f);
                    foam[i] = Mathf.Max(0, foam[i] - a * 2.5f);
                    float scr = a * Mathf.Min(1, dust[i] + grime[i]) * 0.8f * scrMult;
                    scratch[i] = Mathf.Min(1, scratch[i] + scr);
                    if (flag[i] == 2) st.scratch += scr;
                    break;
                }
                case ToolType.Wax:
                {
                    float a = dt * w * mv;
                    if (a <= 0) return;
                    float ok = (1 - Mathf.Min(1, water[i] * 1.4f)) * (1 - Mathf.Min(1, (dust[i] + grime[i]) * 1.5f)) * (1 - Mathf.Min(1, foam[i] * 2f));
                    wax[i] = Mathf.Min(1, wax[i] + a * 2.2f * ok);
                    if (flag[i] == 2 && ok < 0.4f) st.wetDry += a;
                    break;
                }
            }
        }

        /// Zamanla değişenler: köpük kiri gevşetir ve akar, su buharlaşır ve kireç lekesi bırakır.
        public float Simulate(float dt, float spotK, float evapMul = 1f)
        {
            if (!Ready) return 0;
            Touched = true;
            if (NetSync.Recording) NetSync.RecordSim(this, dt, spotK, evapMul);
            float spotGain = 0;
            foreach (int i in shell)
            {
                if (stain[i] > 0)
                {
                    if (water[i] > 0.3f || foam[i] > 0.1f) soak[i] = Mathf.Min(1, soak[i] + dt * 0.05f);
                    else soak[i] = Mathf.Max(0, soak[i] - dt * 0.01f * evapMul);
                }
                float fo = foam[i];
                if (fo > 0.002f)
                {
                    loosen[i] = Mathf.Min(1, loosen[i] + dt * 0.07f * Mathf.Min(1, fo));
                    fo = Mathf.Max(0, fo - dt * (0.011f + 0.02f * (1 - Mathf.Abs(nrm[i].y))));
                    foam[i] = fo;
                    if (water[i] < fo * 0.7f) water[i] = fo * 0.7f;
                }
                else
                {
                    loosen[i] = Mathf.Max(0, loosen[i] - dt * 0.004f);
                    float wv = water[i];
                    if (wv > 0)
                    {
                        float nw = Mathf.Max(0, wv - dt * 0.0085f * evapMul * (nrm[i].y > 0.6f ? 1.25f : 1f));
                        if (wv < 0.3f)
                        {
                            float g = (wv - nw) * spotK * (1 - 0.6f * wax[i]);
                            spots[i] = Mathf.Min(1, spots[i] + g);
                            if (flag[i] == 2) spotGain += g;
                        }
                        water[i] = nw;
                    }
                }
                chem[i] = Mathf.Max(0, chem[i] - dt * 0.01f);
            }
            texDirty = true;
            return spotGain;
        }

        public float AverageLoosenUnderFoam()
        {
            float s = 0; int n = 0;
            foreach (int i in surface) if (foam[i] > 0.1f) { s += loosen[i]; n++; }
            return n > 50 ? s / n : 0;
        }

        public WashMetrics Measure()
        {
            if (!Ready) return metrics;
            float vis = 0, v0 = 0, fo = 0, we = 0, sp = 0, sc = 0; int wx = 0;
            for (int k = 0; k < surface.Length; k++)
            {
                int i = surface[k];
                vis += Noise.Smooth(0.1f, 0.8f, dust[i] + grime[i]); v0 += vis0[k];
                fo += Mathf.Min(1, foam[i]); we += Mathf.Min(1, water[i]); sp += spots[i]; sc += scratch[i];
                if (wax[i] > 0.5f) wx++;
            }
            float n = Mathf.Max(1, surface.Length);
            var left = new float[4];
            foreach (int i in surface) left[stype[i]] += stain[i];
            float S(int k) => stain0[k] > 0 ? Mathf.Clamp01(left[k] / stain0[k]) : 0;
            float total0 = stain0[1] + stain0[2] + stain0[3];
            metrics = new WashMetrics
            {
                clean = v0 > 0 ? Mathf.Clamp01(1 - vis / v0) : 1,
                foam = fo / n, wet = we / n, spots = sp / n, scratch = sc / n, wax = wx / n,
                bird = S(1), bug = S(2), sap = S(3),
                stains = total0 > 0 ? Mathf.Clamp01((left[1] + left[2] + left[3]) / total0) : 0
            };
            return metrics;
        }

        /// Islak yüzeylerden damla düşürmek için rastgele bir ıslak nokta verir.
        public bool RandomWetPoint(out Vector3 world, out bool foamy)
        {
            world = default; foamy = false;
            if (!Ready || surface.Length == 0) return false;
            for (int t = 0; t < 6; t++)
            {
                int i = surface[Random.Range(0, surface.Length)];
                if (water[i] > 0.55f && nrm[i].y < 0.1f)
                {
                    int x = i % nx, y = (i / nx) % ny, z = i / (nx * ny);
                    world = transform.TransformPoint(new Vector3(bmin.x + (x + 0.5f) * cell, bmin.y + (y + 0.5f) * cell, bmin.z + (z + 0.5f) * cell));
                    foamy = foam[i] > 0.6f;
                    return true;
                }
            }
            return false;
        }

        /// Bir noktada belirli türde leke var mı (çırak kil barı yalnızca reçineye sürer).
        public bool StainAt(Vector3 world, int type)
        {
            if (!Ready) return false;
            var p = transform.InverseTransformPoint(world);
            int x = (int)((p.x - bmin.x) / cell), y = (int)((p.y - bmin.y) / cell), z = (int)((p.z - bmin.z) / cell);
            for (int dz = -1; dz <= 1; dz++) for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
            {
                int xx = x + dx, yy = y + dy, zz = z + dz;
                if (xx < 0 || yy < 0 || zz < 0 || xx >= nx || yy >= ny || zz >= nz) continue;
                int id = Idx(xx, yy, zz);
                if (stype[id] == type && stain[id] > 0.05f) return true;
            }
            return false;
        }

        /// Çırak ve test için: aracın görünür yüzeyinden rastgele bir nokta ve dışa bakan normal.
        public bool RandomSurfacePoint(out Vector3 world, out Vector3 normal)
        {
            world = default; normal = Vector3.up;
            if (!Ready || surface.Length == 0) return false;
            int i = surface[Random.Range(0, surface.Length)];
            int x = i % nx, y = (i / nx) % ny, z = i / (nx * ny);
            world = transform.TransformPoint(new Vector3(bmin.x + (x + 0.5f) * cell, bmin.y + (y + 0.5f) * cell, bmin.z + (z + 0.5f) * cell));
            normal = transform.TransformDirection(nrm[i]);
            return true;
        }

        // ---------- ortak oyun: sonradan katılana ızgaranın o anki hâli ----------
        /// Kabuk hücrelerinin durumunu bayt olarak sıkıştırır (her hücre 12 bayt)
        public byte[] Snapshot()
        {
            if (!Ready) return new byte[0];
            int n = shell.Length;
            var raw = new byte[n * 12];
            for (int k = 0; k < n; k++)
            {
                int i = shell[k], j = k * 12;
                raw[j] = B(dust[i]); raw[j + 1] = B(grime[i]); raw[j + 2] = B(foam[i] / 1.2f); raw[j + 3] = B(water[i]);
                raw[j + 4] = B(loosen[i]); raw[j + 5] = B(wax[i]); raw[j + 6] = B(spots[i]); raw[j + 7] = B(scratch[i]);
                raw[j + 8] = B(chem[i]); raw[j + 9] = B(stain[i]); raw[j + 10] = B(soak[i]); raw[j + 11] = stype[i];
            }
            using (var ms = new System.IO.MemoryStream())
            {
                using (var z = new System.IO.Compression.DeflateStream(ms, System.IO.Compression.CompressionLevel.Fastest, true)) z.Write(raw, 0, raw.Length);
                return ms.ToArray();
            }
        }

        public void Restore(byte[] data)
        {
            if (!Ready || data == null || data.Length == 0) return;
            int n = shell.Length;
            var raw = new byte[n * 12];
            using (var z = new System.IO.Compression.DeflateStream(new System.IO.MemoryStream(data), System.IO.Compression.CompressionMode.Decompress))
            {
                int got = 0;
                while (got < raw.Length) { int r = z.Read(raw, got, raw.Length - got); if (r <= 0) break; got += r; }
                if (got < raw.Length) { Debug.LogWarning($"Kir ızgarası eksik geldi ({got}/{raw.Length})"); return; }
            }
            const float k255 = 1f / 255f;
            for (int k = 0; k < n; k++)
            {
                int i = shell[k], j = k * 12;
                dust[i] = raw[j] * k255; grime[i] = raw[j + 1] * k255; foam[i] = raw[j + 2] * k255 * 1.2f; water[i] = raw[j + 3] * k255;
                loosen[i] = raw[j + 4] * k255; wax[i] = raw[j + 5] * k255; spots[i] = raw[j + 6] * k255; scratch[i] = raw[j + 7] * k255;
                chem[i] = raw[j + 8] * k255; stain[i] = raw[j + 9] * k255; soak[i] = raw[j + 10] * k255; stype[i] = raw[j + 11];
            }
            Touched = true; texDirty = true; uploadT = 0;
            Measure();
        }

        void OnDestroy()
        {
            if (texA) Destroy(texA);
            if (texB) Destroy(texB);
            if (texC) Destroy(texC);
            if (mat) Destroy(mat);
        }
    }
}
