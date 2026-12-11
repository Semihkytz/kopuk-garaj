using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    /// Resources/Cars klasöründe model yoksa kullanılan, kodla üretilmiş yedek araç.
    /// Gövde, enine kesitlerin boyuna dizilmesiyle oluşur; camlar, farlar ve stoplar ayrı malzeme bölümleridir.
    public static class ProceduralCar
    {
        public class CarType
        {
            public string name; public float L, W, R, wf, wr, sill, belt0, beltK, roofY, cwIn, tumble;
            public Vector2[] top; public float aB, aT, cB, cT, xB;
            public Vector4 hl, tl; public Vector3 grille; public float plateF, plateR;
        }

        public static readonly CarType[] Types =
        {
            new CarType { name = "Sedan", L = 4.68f, W = 1.84f, R = 0.33f, wf = 1.40f, wr = -1.42f, sill = 0.30f, belt0 = 0.975f, beltK = -0.012f, roofY = 1.45f, cwIn = 0.075f, tumble = 0.17f,
                top = V(-2.34f,0.90f, -2.16f,0.98f, -1.6f,1.01f, -1.42f,1.03f, -0.78f,1.42f, -0.25f,1.47f, 0.22f,1.45f, 0.98f,1.0f, 1.55f,0.92f, 2.05f,0.83f, 2.34f,0.74f),
                aB = 0.98f, aT = 0.22f, cB = -1.42f, cT = -0.78f, xB = -0.22f, hl = new Vector4(0.60f,0.71f,0.40f,0.80f), tl = new Vector4(0.78f,0.90f,0.44f,0.83f), grille = new Vector3(0.44f,0.58f,0.34f), plateF = 0.40f, plateR = 0.62f },
            new CarType { name = "Hatchback", L = 4.08f, W = 1.80f, R = 0.32f, wf = 1.28f, wr = -1.30f, sill = 0.30f, belt0 = 0.995f, beltK = -0.02f, roofY = 1.48f, cwIn = 0.075f, tumble = 0.16f,
                top = V(-2.04f,1.00f, -2.0f,1.22f, -1.9f,1.40f, -1.72f,1.47f, -0.6f,1.50f, 0.15f,1.47f, 0.86f,1.01f, 1.4f,0.92f, 1.8f,0.84f, 2.04f,0.76f),
                aB = 0.86f, aT = 0.15f, cB = -1.98f, cT = -1.68f, xB = -0.38f, hl = new Vector4(0.62f,0.73f,0.40f,0.80f), tl = new Vector4(0.84f,0.98f,0.50f,0.84f), grille = new Vector3(0.45f,0.59f,0.33f), plateF = 0.40f, plateR = 0.66f },
            new CarType { name = "SUV", L = 4.75f, W = 1.94f, R = 0.38f, wf = 1.45f, wr = -1.45f, sill = 0.44f, belt0 = 1.17f, beltK = -0.012f, roofY = 1.78f, cwIn = 0.08f, tumble = 0.15f,
                top = V(-2.37f,1.12f, -2.34f,1.42f, -2.24f,1.70f, -2.0f,1.78f, -0.5f,1.81f, 0.25f,1.78f, 1.02f,1.20f, 1.6f,1.12f, 2.1f,1.05f, 2.37f,0.96f),
                aB = 1.02f, aT = 0.25f, cB = -2.26f, cT = -2.0f, xB = -0.30f, hl = new Vector4(0.82f,0.94f,0.45f,0.85f), tl = new Vector4(1.02f,1.30f,0.62f,0.87f), grille = new Vector3(0.56f,0.79f,0.42f), plateF = 0.52f, plateR = 0.84f },
        };

        static Vector2[] V(params float[] f) { var r = new Vector2[f.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(f[i * 2], f[i * 2 + 1]); return r; }

        class Mono
        {
            readonly float[] xs, ys, m;
            public Mono(Vector2[] p)
            {
                int n = p.Length; xs = new float[n]; ys = new float[n]; m = new float[n]; var d = new float[n - 1];
                for (int i = 0; i < n; i++) { xs[i] = p[i].x; ys[i] = p[i].y; }
                for (int i = 0; i < n - 1; i++) d[i] = (ys[i + 1] - ys[i]) / (xs[i + 1] - xs[i]);
                m[0] = d[0]; m[n - 1] = d[n - 2];
                for (int i = 1; i < n - 1; i++) m[i] = d[i - 1] * d[i] <= 0 ? 0 : (d[i - 1] + d[i]) / 2;
                for (int i = 0; i < n - 1; i++)
                {
                    if (d[i] == 0) { m[i] = 0; m[i + 1] = 0; continue; }
                    float a = m[i] / d[i], b = m[i + 1] / d[i], s = a * a + b * b;
                    if (s > 9) { float t = 3 / Mathf.Sqrt(s); m[i] = t * a * d[i]; m[i + 1] = t * b * d[i]; }
                }
            }
            public float F(float x)
            {
                int n = xs.Length;
                if (x <= xs[0]) return ys[0]; if (x >= xs[n - 1]) return ys[n - 1];
                int i = 0; while (x > xs[i + 1]) i++;
                float h = xs[i + 1] - xs[i], t = (x - xs[i]) / h, t2 = t * t, t3 = t2 * t;
                return (2 * t3 - 3 * t2 + 1) * ys[i] + (t3 - 2 * t2 + t) * h * m[i] + (-2 * t3 + 3 * t2) * ys[i + 1] + (t3 - t2) * h * m[i + 1];
            }
        }

        static List<Vector2> Resample(List<Vector2> P, int K)
        {
            var cum = new float[P.Count];
            for (int i = 1; i < P.Count; i++) cum[i] = cum[i - 1] + Vector2.Distance(P[i], P[i - 1]);
            float total = cum[P.Count - 1]; var o = new List<Vector2>(K); int j = 0;
            for (int k = 0; k < K; k++)
            {
                float t = total * k / (K - 1);
                while (j < P.Count - 2 && cum[j + 1] < t) j++;
                float seg = Mathf.Max(1e-6f, cum[j + 1] - cum[j]);
                o.Add(Vector2.Lerp(P[j], P[j + 1], Mathf.Clamp01((t - cum[j]) / seg)));
            }
            return o;
        }

        /// Gövdeyi üretir. Koordinatlar: x yan, y yukarı, z ileri (Unity düzeni).
        static Mesh BuildBody(CarType T, bool roofBlack, out float frontZ, out float rearZ)
        {
            float L = T.L, W = T.W, zf = L / 2, zr = -L / 2, Rn = 0.13f; int K = 52, M = 2 * K - 2, Nc = 6;
            var topF = new Mono(T.top);
            float Ra = T.R + 0.065f;
            float BeltF(float z) => T.belt0 + T.beltK * z;
            float BotF(float z) { float b = T.sill; foreach (var wz in new[] { T.wf, T.wr }) { float d = z - wz; if (Mathf.Abs(d) < Ra) b = Mathf.Max(b, T.R + Mathf.Sqrt(Ra * Ra - d * d)); } return b; }
            float HwF(float z) { float h = W / 2, tf = (z - (zf - 0.7f)) / 0.7f, tr = ((zr + 0.6f) - z) / 0.6f; if (tf > 0) h *= 1 - 0.11f * tf * tf; if (tr > 0) h *= 1 - 0.08f * tr * tr; return h; }
            float cwB = W / 2 - T.cwIn;
            float CwF(float y, float belt) => cwB - T.tumble * Mathf.Clamp01((y - belt) / (T.roofY - belt));

            List<Vector2> Section(float z)
            {
                float Tt = topF.F(z), B = BotF(z), hw = HwF(z), belt = BeltF(z);
                var P = new List<Vector2>();
                float top = Mathf.Min(Tt, belt), H = top - B;
                float rb = Mathf.Min(0.07f, H * 0.25f), rs = Mathf.Min(0.07f, H * 0.3f);
                float SideX(float s) => s < 0.6f ? hw - 0.045f * Mathf.Pow((0.6f - s) / 0.6f, 2) : hw - 0.012f * Mathf.Pow((s - 0.6f) / 0.4f, 2);
                float xb = SideX(0), xt = SideX(1);
                P.Add(new Vector2(0, B)); P.Add(new Vector2((xb - rb) * 0.5f, B)); P.Add(new Vector2(xb - rb, B));
                for (int i = 1; i <= 4; i++) { float a = -Mathf.PI / 2 + i / 4f * Mathf.PI / 2; P.Add(new Vector2(xb - rb + rb * Mathf.Cos(a), B + rb + rb * Mathf.Sin(a))); }
                for (int i = 1; i < 8; i++) { float s = (rb + (H - rb - rs) * i / 8f) / H; P.Add(new Vector2(SideX(s), B + s * H)); }
                float cx = xt - rs, cy = top - rs;
                for (int i = 0; i <= 4; i++) { float a = i / 4f * Mathf.PI / 2; P.Add(new Vector2(cx + rs * Mathf.Cos(a), cy + rs * Mathf.Sin(a))); }
                if (Tt > belt + 0.004f)
                {
                    float cwb = Mathf.Min(cx - 0.004f, CwF(belt, belt));
                    P.Add(new Vector2(cwb, top + 0.004f));
                    float gh = Tt - belt, rr = Mathf.Min(0.1f, gh * 0.42f), y1 = Tt - rr;
                    for (int i = 1; i <= 6; i++) { float y = belt + 0.004f + (y1 - belt - 0.004f) * i / 6f; P.Add(new Vector2(Mathf.Min(cwb, CwF(y, belt)), y)); }
                    float ccx = Mathf.Max(0.05f, Mathf.Min(cwb, CwF(y1, belt)) - rr);
                    for (int i = 1; i <= 4; i++) { float a = i / 4f * Mathf.PI / 2; P.Add(new Vector2(ccx + rr * Mathf.Cos(a), y1 + rr * Mathf.Sin(a))); }
                    for (int i = 1; i <= 4; i++) { float x = ccx * (1 - i / 4f); P.Add(new Vector2(x, Tt + 0.015f * (1 - Mathf.Pow(x / ccx, 2)))); }
                }
                else
                {
                    for (int i = 1; i <= 5; i++) { float x = cx * (1 - i / 5f); P.Add(new Vector2(x, top + 0.02f * (1 - Mathf.Pow(x / cx, 2)))); }
                }
                return Resample(P, K);
            }

            var verts = new List<Vector3>();
            void Ring(float z, List<Vector2> sec, float sc, float cyc)
            {
                for (int k = 0; k < K; k++) verts.Add(new Vector3(sec[k].x * sc, cyc + (sec[k].y - cyc) * sc, z));
                for (int k = K - 2; k >= 1; k--) verts.Add(new Vector3(-sec[k].x * sc, cyc + (sec[k].y - cyc) * sc, z));
            }
            float z0 = zr + Rn, z1 = zf - Rn;
            var s0 = Section(z0); float c0 = (s0[0].y + s0[K - 1].y) / 2;
            for (int j = Nc; j >= 1; j--) { float th = j / (float)Nc * Mathf.PI / 2; Ring(z0 - Rn * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(th))), s0, Mathf.Sqrt(Mathf.Max(0f, Mathf.Cos(th))), c0); }
            int N = Mathf.CeilToInt((z1 - z0) / 0.035f);
            var s1 = s0;
            for (int i = 0; i <= N; i++) { float z = z0 + (z1 - z0) * i / N; s1 = Section(z); Ring(z, s1, 1, 0); }
            float c1 = (s1[0].y + s1[K - 1].y) / 2;
            for (int j = 1; j <= Nc; j++) { float th = j / (float)Nc * Mathf.PI / 2; Ring(z1 + Rn * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(th))), s1, Mathf.Sqrt(Mathf.Max(0f, Mathf.Cos(th))), c1); }
            frontZ = zf; rearZ = zr;

            int rings = verts.Count / M;
            var tris = new List<int>((rings - 1) * M * 6);
            for (int r = 0; r < rings - 1; r++)
            {
                int o0 = r * M, o1 = (r + 1) * M;
                for (int k = 0; k < M; k++) { int k2 = (k + 1) % M; tris.Add(o0 + k); tris.Add(o0 + k2); tris.Add(o1 + k2); tris.Add(o0 + k); tris.Add(o1 + k2); tris.Add(o1 + k); }
            }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, name = "GovdeMesh" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            int mid = (Nc + N / 2) * M + (K - 1);
            if (mesh.normals[mid].y < 0)
            {
                for (int i = 0; i < tris.Count; i += 3) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }
                mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
            }

            // üçgenleri malzemelere ayır
            var nr = mesh.normals;
            var subs = new List<int>[6]; for (int i = 0; i < 6; i++) subs[i] = new List<int>();
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 p = (verts[tris[i]] + verts[tris[i + 1]] + verts[tris[i + 2]]) / 3f;
                Vector3 n = (nr[tris[i]] + nr[tris[i + 1]] + nr[tris[i + 2]]).normalized;
                int c = Classify(T, p, n, cwB, BeltF(p.z), zf, zr, roofBlack);
                subs[c].Add(tris[i]); subs[c].Add(tris[i + 1]); subs[c].Add(tris[i + 2]);
            }
            mesh.subMeshCount = 6;
            for (int i = 0; i < 6; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        static float RBox(Vector2 p, Vector2 c, Vector2 hs, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - hs + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
        }

        // 0 boya, 1 cam, 2 siyah trim, 3 krom, 4 far, 5 stop
        static int Classify(CarType T, Vector3 p, Vector3 n, float cwB, float belt, float zf, float zr, bool roofBlack)
        {
            float ax = Mathf.Abs(p.x), side = Mathf.Abs(n.x), fwd = n.z;
            if (n.y < -0.55f) return 2;
            if (p.y > belt + 0.012f && p.z < T.aB + 0.15f && p.z > T.cB - 0.15f)
            {
                float t = Mathf.Clamp01((p.y - belt) / (T.roofY - belt));
                float cw = cwB - T.tumble * t;
                float d = -1;
                if (side > Mathf.Abs(fwd) && side > 0.4f)
                {
                    float za = Mathf.Lerp(T.aB, T.aT, t) - 0.05f, zc = Mathf.Lerp(T.cB, T.cT, t) + 0.05f;
                    d = Mathf.Min(Mathf.Min(za - p.z, p.z - zc), Mathf.Min(p.y - belt - 0.035f, T.roofY - 0.075f - p.y));
                    if (Mathf.Abs(p.z - T.xB) < 0.042f && p.y < T.roofY - 0.075f && p.y > belt + 0.035f) return 2;
                    d = Mathf.Min(d, Mathf.Abs(p.z - T.xB) - 0.042f);
                }
                else if (fwd > 0.2f && fwd >= side) d = Mathf.Min(Mathf.Min(cw - 0.085f - ax, p.y - belt - 0.045f), T.roofY - 0.06f - p.y);
                else if (-fwd > 0.2f && -fwd >= side) d = Mathf.Min(Mathf.Min(cw - 0.1f - ax, p.y - belt - 0.06f), T.roofY - 0.08f - p.y);
                if (d > 0) return 1;
                if (d > -0.035f) return 2;
                if (roofBlack && n.y > 0.6f) return 2;
                return 0;
            }
            if (fwd > 0.22f && p.z > zf - 0.5f)
            {
                var hc = new Vector2((T.hl.z + T.hl.w) / 2, (T.hl.x + T.hl.y) / 2); var hs = new Vector2((T.hl.w - T.hl.z) / 2, (T.hl.y - T.hl.x) / 2);
                float hd = RBox(new Vector2(ax, p.y), hc, hs, 0.035f);
                if (hd < 0) return 4;
                if (hd < 0.008f) return 2;
                if (p.y > T.grille.x && p.y < T.grille.y && ax < T.grille.z) return 2;
                if (p.y > T.grille.x - 0.016f && p.y < T.grille.y + 0.016f && ax < T.grille.z + 0.016f) return 3;
                if (p.y > T.sill - 0.05f && p.y < T.sill + 0.06f && ax < T.grille.z + 0.22f) return 2;
            }
            if (-fwd > 0.22f && p.z < zr + 0.5f)
            {
                var tc = new Vector2((T.tl.z + T.tl.w) / 2, (T.tl.x + T.tl.y) / 2); var ts = new Vector2((T.tl.w - T.tl.z) / 2, (T.tl.y - T.tl.x) / 2);
                float td = RBox(new Vector2(ax, p.y), tc, ts, 0.03f);
                if (td < 0) return 5;
                if (td < 0.008f) return 2;
                if (p.y < T.sill + 0.12f) return 2;
            }
            return 0;
        }

        static Mesh Lathe(List<Vector2> prof, int seg, bool planarUV, float uvR)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int P = prof.Count;
            for (int s = 0; s <= seg; s++)
            {
                float a = s / (float)seg * Mathf.PI * 2, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                for (int i = 0; i < P; i++)
                {
                    var p = new Vector3(prof[i].y, prof[i].x * ca, prof[i].x * sa);
                    v.Add(p);
                    uv.Add(planarUV ? new Vector2(p.z / (2 * uvR) + 0.5f, p.y / (2 * uvR) + 0.5f) : new Vector2(s / (float)seg, i / (float)(P - 1)));
                }
            }
            for (int s = 0; s < seg; s++) for (int i = 0; i < P - 1; i++)
            {
                int a = s * P + i, b = (s + 1) * P + i;
                t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static void FlipIf(Mesh m, bool flip)
        {
            if (!flip) return;
            var t = m.triangles; for (int i = 0; i < t.Length; i += 3) { int x = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = x; }
            m.triangles = t; m.RecalculateNormals();
        }

        public static GameObject Build(out string typeName, Color paint, bool forTraffic = false)
        {
            var A = GameAssets.I;
            var T = Defs.Pick(Types);
            typeName = T.name;
            var root = new GameObject("Model_" + T.name);
            bool roofBlack = T.name != "SUV" && Random.value < 0.25f;

            var paintMat = new Material(A.carPaint);
            paintMat.SetColor("_BaseColor", paint);
            var body = BuildBody(T, roofBlack, out float frontZ, out float rearZ);
            var bodyGO = new GameObject("Govde");
            bodyGO.transform.SetParent(root.transform, false);
            bodyGO.AddComponent<MeshFilter>().sharedMesh = body;
            bodyGO.AddComponent<MeshRenderer>().sharedMaterials = new[] { paintMat, A.carGlass, A.carTrim, A.carChrome, A.carHeadlamp, A.carTaillamp };

            // tekerlekler
            float R = T.R, rimR = R - 0.105f;
            var tireProf = new List<Vector2> { new Vector2(rimR, -0.1f), new Vector2(R - 0.04f, -0.108f), new Vector2(R - 0.008f, -0.075f), new Vector2(R, -0.03f), new Vector2(R, 0.03f), new Vector2(R - 0.008f, 0.075f), new Vector2(R - 0.04f, 0.108f), new Vector2(rimR, 0.1f) };
            float k = rimR / 0.225f;
            var rimProf = new List<Vector2>();
            foreach (var q in new[] { new Vector2(0.001f, 0.06f), new Vector2(0.03f, 0.064f), new Vector2(0.05f, 0.06f), new Vector2(0.085f, 0.05f), new Vector2(0.16f, 0.045f), new Vector2(0.2f, 0.06f), new Vector2(0.218f, 0.08f), new Vector2(0.228f, 0.082f), new Vector2(0.232f, 0.07f), new Vector2(0.228f, -0.09f) })
                rimProf.Add(new Vector2(q.x * k, q.y));
            var tireMesh = Lathe(tireProf, 56, false, 1);
            { var vv = tireMesh.vertices; var nn = tireMesh.normals; int bi = 0; float best = 0; for (int i = 0; i < vv.Length; i++) { float r2 = vv[i].y * vv[i].y + vv[i].z * vv[i].z; if (r2 > best) { best = r2; bi = i; } } FlipIf(tireMesh, vv[bi].y * nn[bi].y + vv[bi].z * nn[bi].z < 0); }
            var rimMesh = Lathe(rimProf, 56, true, rimR);
            { var nn = rimMesh.normals; var vv = rimMesh.vertices; float s = 0; for (int i = 0; i < vv.Length; i++) if (vv[i].y * vv[i].y + vv[i].z * vv[i].z < 0.49f * rimR * rimR) s += nn[i].x; FlipIf(rimMesh, s < 0); }
            foreach (var wz in new[] { T.wf, T.wr })
            foreach (var sd in new[] { 1, -1 })
            {
                var w = new GameObject("Wheel");
                w.transform.SetParent(root.transform, false);
                w.transform.localPosition = new Vector3(sd * (T.W / 2 - 0.155f), R, wz);
                w.transform.localRotation = sd > 0 ? Quaternion.identity : Quaternion.Euler(0, 180, 0);
                var tire = new GameObject("Lastik"); tire.transform.SetParent(w.transform, false);
                tire.AddComponent<MeshFilter>().sharedMesh = tireMesh; tire.AddComponent<MeshRenderer>().sharedMaterial = A.carRubber;
                var rim = new GameObject("Jant"); rim.transform.SetParent(w.transform, false);
                rim.AddComponent<MeshFilter>().sharedMesh = rimMesh; rim.AddComponent<MeshRenderer>().sharedMaterial = A.carRim;
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(disc.GetComponent<Collider>());
                disc.name = "Disk"; disc.transform.SetParent(w.transform, false);
                disc.transform.localScale = new Vector3(rimR * 1.6f, 0.012f, rimR * 1.6f); disc.transform.localRotation = Quaternion.Euler(0, 0, 90); disc.transform.localPosition = new Vector3(-0.03f, 0, 0);
                disc.GetComponent<Renderer>().sharedMaterial = A.carDisc;
                // kaliper tekerle dönmez
                var cal = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(cal.GetComponent<Collider>());
                cal.name = "Kaliper"; cal.transform.SetParent(root.transform, false);
                cal.transform.localPosition = new Vector3(sd * (T.W / 2 - 0.19f), R + rimR * 0.35f, wz - rimR * 0.5f);
                cal.transform.localScale = new Vector3(0.05f, rimR * 0.5f, 0.08f); cal.transform.localRotation = Quaternion.Euler(-35, 0, 0);
                cal.GetComponent<Renderer>().sharedMaterial = Random.value < 0.25f ? A.carTaillamp : A.carTrim;
            }

            // çamurluk içi: tekerlek boşluğu karanlık görünsün
            foreach (var wz in new[] { T.wf, T.wr })
            {
                var liner = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(liner.GetComponent<Collider>());
                liner.name = "CamurlukIci"; liner.transform.SetParent(root.transform, false);
                liner.transform.localPosition = new Vector3(0, R + 0.06f, wz); liner.transform.localRotation = Quaternion.Euler(0, 0, 90);
                liner.transform.localScale = new Vector3((R + 0.04f) * 2, T.W / 2 - 0.05f, (R + 0.04f) * 2);
                liner.GetComponent<Renderer>().sharedMaterial = A.carTrim;
            }

            // aynalar, silecekler, egzoz
            float beltA = T.belt0 + T.beltK * (T.aB - 0.16f);
            foreach (var sd in new[] { 1, -1 })
            {
                var mir = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(mir.GetComponent<Collider>());
                mir.name = "Ayna"; mir.transform.SetParent(root.transform, false);
                mir.transform.localPosition = new Vector3(sd * (T.W / 2 + 0.06f), beltA + 0.1f, T.aB - 0.16f);
                mir.transform.localScale = new Vector3(0.12f, 0.12f, 0.2f); mir.transform.localRotation = Quaternion.Euler(0, sd * 8f, 0);
                mir.GetComponent<Renderer>().sharedMaterial = paintMat;
                var arm = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(arm.GetComponent<Collider>());
                arm.transform.SetParent(root.transform, false);
                arm.transform.localPosition = new Vector3(sd * (T.W / 2 + 0.0f), beltA + 0.05f, T.aB - 0.12f); arm.transform.localScale = new Vector3(0.08f, 0.04f, 0.06f);
                arm.GetComponent<Renderer>().sharedMaterial = A.carTrim;
                var wip = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(wip.GetComponent<Collider>());
                wip.name = "Silecek"; wip.transform.SetParent(root.transform, false);
                wip.transform.localPosition = new Vector3(sd * 0.3f, topF_At(T, T.aB + 0.07f) + 0.015f, T.aB + 0.07f);
                wip.transform.localScale = new Vector3(0.55f, 0.012f, 0.02f); wip.transform.localRotation = Quaternion.Euler(0, sd * 10f, 0);
                wip.GetComponent<Renderer>().sharedMaterial = A.carTrim;
            }
            var ex = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(ex.GetComponent<Collider>());
            ex.name = "Egzoz"; ex.transform.SetParent(root.transform, false);
            ex.transform.localPosition = new Vector3(-(T.W / 2 - 0.38f), T.sill + 0.03f, rearZ + 0.1f); ex.transform.localRotation = Quaternion.Euler(90, 0, 0);
            ex.transform.localScale = new Vector3(0.07f, 0.06f, 0.07f); ex.GetComponent<Renderer>().sharedMaterial = A.carChrome;

            // plakalar
            string plate = RandomPlate();
            AddPlate(root.transform, body, T.plateF, true, plate);
            AddPlate(root.transform, body, T.plateR, false, plate);
            root.name = plate;
            return root;
        }

        static float topF_At(CarType T, float z) => new Mono(T.top).F(z);

        public static string RandomPlate()
        {
            const string letters = "ABCDEFGHJKLMNPRSTUVYZ";
            string city = Random.Range(1, 82).ToString("00");
            int nl = Random.Range(1, 4); string l = ""; for (int i = 0; i < nl; i++) l += letters[Random.Range(0, letters.Length)];
            int nd = nl == 1 ? 4 : (nl == 2 ? Random.Range(3, 5) : Random.Range(2, 4)); string d = ""; for (int i = 0; i < nd; i++) d += Random.Range(0, 10);
            return $"{city} {l} {d}";
        }

        static void AddPlate(Transform root, Mesh body, float y, bool front, string text)
        {
            var A = GameAssets.I;
            var vs = body.vertices; float z = front ? -99 : 99;
            foreach (var v in vs) if (Mathf.Abs(v.x) < 0.27f && Mathf.Abs(v.y - y) < 0.06f) z = front ? Mathf.Max(z, v.z) : Mathf.Min(z, v.z);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Plaka"; q.transform.SetParent(root, false);
            q.transform.localPosition = new Vector3(0, y, z + (front ? 0.008f : -0.008f));
            q.transform.localRotation = Quaternion.Euler(0, front ? 180 : 0, 0);
            q.transform.localScale = new Vector3(0.52f, 0.112f, 1);
            q.GetComponent<Renderer>().sharedMaterial = A.carPlate;
            var tg = new GameObject("PlakaYazi"); tg.transform.SetParent(q.transform, false);
            tg.transform.localPosition = new Vector3(0.05f, 0, -0.01f);
            tg.transform.localScale = new Vector3(1f / 0.52f * 0.012f, 1f / 0.112f * 0.012f, 1);
            var tm = tg.AddComponent<TextMesh>();
            tm.text = text; tm.font = A.font; tm.fontSize = 64; tm.characterSize = 0.5f; tm.anchor = TextAnchor.MiddleCenter; tm.color = new Color(0.05f, 0.05f, 0.05f);
            tg.GetComponent<MeshRenderer>().sharedMaterial = A.font.material;
        }
    }
}
