using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    /// Bölmenin basınçlı yıkama hortumu. Tavandaki döner koldan sarkar, ucunda tabanca vardır.
    /// Tabancayı oyuncu ya da çırak tutmuyorsa makinenin yanındaki askıda durur.
    /// Hortum yerde sürünür, araca ve oyuncunun bacaklarına çarpar, bölmenin dışına yetmez.
    [DefaultExecutionOrder(200)]
    public class Hortum : MonoBehaviour
    {
        public static readonly List<Hortum> All = new List<Hortum>();
        public Bay bay;

        const int N = 36;
        const float R = 0.0135f;                           // hortumun yarıçapı (yaklaşık 27 mm)
        public const float ArmLen = 2.1f, ArmY = 3.72f, MaxLen = 7.8f;
        /// Bölmenin içinde kalınması gereken alan (kapılar ±8 m'de, ofis duvarı bölme 2'nin 4,15 m sağında)
        public const float InL = 3.35f, InR = 3.15f, InZ = 7.6f;

        readonly Vector3[] p = new Vector3[N], q = new Vector3[N];
        Transform pivot, arm, tip, hookGun, hookInlet;
        Mesh mesh;
        float len = 5f, armYaw, armVel;
        bool init;

        // ---------- kurulum ----------
        public static void BuildAll()
        {
            foreach (var h in All) if (h) Destroy(h.gameObject);
            All.Clear();
            if (!GameManager.I) return;
            foreach (var b in GameManager.I.bays) Build(b);
        }

        public static Hortum For(Bay b) { foreach (var h in All) if (h && h.bay == b) return h; return null; }

        static Vector3 W(Bay b, float x, float y, float z) => new Vector3(b.transform.position.x + x, y, z);

        static void Build(Bay b)
        {
            var A = GameAssets.I;
            var go = new GameObject($"Hortum{b.index + 1}");
            var h = go.AddComponent<Hortum>(); h.bay = b; All.Add(h);
            var steel = Tabanca.Galvaniz(A);
            var rubber = Tabanca.Rubber(A);

            // tavana asılı döner kol: tavandan inen mil, yatak, kol ve ucundaki döner bağlantı
            h.pivot = new GameObject("DonerKol").transform; h.pivot.SetParent(go.transform, false);
            h.pivot.position = W(b, 0.9f, 0, 0);
            Tabanca.P(h.pivot, PrimitiveType.Cylinder, new Vector3(0, 4.2f, 0), new Vector3(0.07f, 0.4f, 0.07f), Vector3.zero, steel, true);
            Tabanca.P(h.pivot, PrimitiveType.Cube, new Vector3(0, 4.58f, 0), new Vector3(0.3f, 0.03f, 0.3f), Vector3.zero, steel, true);
            Tabanca.P(h.pivot, PrimitiveType.Cylinder, new Vector3(0, 3.8f, 0), new Vector3(0.13f, 0.05f, 0.13f), Vector3.zero, A.toolYellow, true);
            h.arm = new GameObject("Kol").transform; h.arm.SetParent(h.pivot, false); h.arm.localPosition = new Vector3(0, ArmY, 0);
            Tabanca.P(h.arm, PrimitiveType.Cube, new Vector3(0, 0, ArmLen / 2), new Vector3(0.07f, 0.07f, ArmLen), Vector3.zero, steel, true);
            Tabanca.P(h.arm, PrimitiveType.Cube, new Vector3(0, 0.07f, ArmLen * 0.3f), new Vector3(0.025f, 0.08f, ArmLen * 0.6f), Vector3.zero, steel, true);
            // kolun altından uca giden hortum parçası
            Tabanca.P(h.arm, PrimitiveType.Cylinder, new Vector3(0, -0.05f, ArmLen / 2), new Vector3(R * 2, ArmLen / 2, R * 2), new Vector3(90, 0, 0), rubber, true);
            Tabanca.P(h.arm, PrimitiveType.Cylinder, new Vector3(0, -0.07f, ArmLen), new Vector3(0.045f, 0.03f, 0.045f), Vector3.zero, A.toolMetal, true);
            h.tip = new GameObject("Uc").transform; h.tip.SetParent(h.arm, false); h.tip.localPosition = new Vector3(0, -0.1f, ArmLen);

            // makineden döner kola giden sabit hortum: makaradan yukarı, tavan boyunca kolun miline
            var supply = new GameObject("BeslemeHortumu");
            supply.transform.SetParent(go.transform, false);
            var pts = new List<Vector3>
            {
                W(b, -2.85f, 1.42f, 6.6f), W(b, -2.85f, 1.9f, 6.62f), W(b, -2.85f, 4.02f, 6.62f),
                W(b, -2.6f, 4.04f, 6.62f), W(b, 0.65f, 4.04f, 6.62f), W(b, 0.9f, 4.04f, 6.4f),
                W(b, 0.9f, 4.04f, 0.3f), W(b, 0.9f, 4.0f, 0.12f), W(b, 0.9f, 3.85f, 0.08f),
            };
            var sm = new Mesh { name = "BeslemeHortumu" };
            Tube(sm, Smooth(pts, 4), R, 8);
            supply.AddComponent<MeshFilter>().sharedMesh = sm;
            supply.AddComponent<MeshRenderer>().sharedMaterial = rubber;
            // hortum kelepçeleri
            foreach (var z in new[] { 5.2f, 3.4f, 1.6f })
                Tabanca.P(go.transform, PrimitiveType.Cube, W(b, 0.9f, 4.08f, z), new Vector3(0.05f, 0.06f, 0.03f), Vector3.zero, steel, true);
            foreach (var x in new[] { -1.6f, -0.2f })
                Tabanca.P(go.transform, PrimitiveType.Cube, W(b, x, 4.08f, 6.62f), new Vector3(0.03f, 0.06f, 0.05f), Vector3.zero, steel, true);

            // askı: makinenin araca bakan yüzünde çelik kanca, tabanca namlusu aşağıda asılı durur
            var hook = new GameObject("TabancaAskisi").transform; hook.SetParent(go.transform, false);
            hook.position = W(b, -2.85f, 1.06f, 6.33f);
            Tabanca.P(hook, PrimitiveType.Cube, new Vector3(0, 0.06f, 0.035f), new Vector3(0.12f, 0.035f, 0.07f), Vector3.zero, steel, true);
            Tabanca.P(hook, PrimitiveType.Cube, new Vector3(0, -0.28f, 0.03f), new Vector3(0.07f, 0.05f, 0.06f), Vector3.zero, steel, true);
            h.hookGun = new GameObject("AskidakiTabanca").transform; h.hookGun.SetParent(hook, false);
            h.hookGun.localPosition = new Vector3(0, 0.02f, -0.025f);
            h.hookGun.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            Tabanca.Build(h.hookGun, A, false, 0.62f, true, out _, out h.hookInlet);
            var col = hook.gameObject.AddComponent<BoxCollider>(); col.isTrigger = true;
            col.center = new Vector3(0, -0.2f, -0.03f); col.size = new Vector3(0.35f, 0.9f, 0.3f);
            hook.gameObject.AddComponent<TabancaAskisi>().bay = b;

            // sarkan hortum
            var rope = new GameObject("Hortum");
            rope.transform.SetParent(go.transform, false);
            h.mesh = new Mesh { name = "Hortum" }; h.mesh.MarkDynamic();
            rope.AddComponent<MeshFilter>().sharedMesh = h.mesh;
            var mr = rope.AddComponent<MeshRenderer>(); mr.sharedMaterial = rubber;
        }

        // ---------- bölme sınırı ----------
        public static bool Inside(Bay b, Vector3 w, float m = 0f)
        {
            float bx = b.transform.position.x;
            return w.x > bx - InL - m && w.x < bx + InR + m && Mathf.Abs(w.z) < InZ + m;
        }

        public static Vector3 Clamp(Bay b, Vector3 w)
        {
            float bx = b.transform.position.x;
            return new Vector3(Mathf.Clamp(w.x, bx - InL, bx + InR), w.y, Mathf.Clamp(w.z, -InZ, InZ));
        }

        /// Hortumun tabancaya girdiği nokta: oyuncunun ya da çırağın elindeki tabanca, yoksa askı
        Transform End(out bool hooked)
        {
            hooked = false;
            var tc = ToolController.I;
            if (tc && tc.HoseBay == bay && tc.Inlet) return tc.Inlet;
            // ortak oyunda tabanca başka bir oyuncunun elinde olabilir
            var other = OrtakOyuncu.Holder(bay);
            if (other && other.Inlet) return other.Inlet;
            var ap = Apprentice.I;
            if (ap && ap.HoseBay == bay && ap.Inlet) return ap.Inlet;
            hooked = true;
            return hookInlet;
        }

        /// Test için: hortumun durumu
        public string Durum()
        {
            float lowest = 9; foreach (var v in p) lowest = Mathf.Min(lowest, v.y);
            End(out bool hooked);
            return $"bölme {bay.index + 1}: {(hooked ? "askıda" : "elde")}, uzunluk {len:0.0} m, kol açısı {armYaw:0}°, en alçak nokta {lowest:0.00} m";
        }

        // ---------- simülasyon ----------
        void LateUpdate()
        {
            if (!pivot) return;
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            var e = End(out bool hooked);
            if (hookGun.gameObject.activeSelf != hooked) hookGun.gameObject.SetActive(hooked);
            Vector3 end = e.position;

            // kol tabancaya doğru döner (yaylı ve gecikmeli)
            Vector3 d = end - pivot.position; d.y = 0;
            if (d.sqrMagnitude > 0.04f)
            {
                float target = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                armYaw = init ? Mathf.SmoothDampAngle(armYaw, target, ref armVel, 0.45f, 240f, dt) : target;
            }
            arm.localRotation = Quaternion.Euler(0, armYaw, 0);
            Vector3 a = tip.position;

            // dengeleyici makara: gevşek hortumu toplar, gerekince salar
            float straight = Vector3.Distance(a, end);
            float want = Mathf.Clamp(straight + 1.3f, 3.2f, MaxLen);
            len = Mathf.MoveTowards(len, want, dt * 3f);
            len = Mathf.Max(len, straight + 0.02f);
            float seg = len / (N - 1);

            if (!init)
            {
                init = true;
                for (int i = 0; i < N; i++)
                {
                    float t = i / (N - 1f);
                    p[i] = q[i] = Vector3.Lerp(a, end, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * 0.8f;
                }
            }

            CarAgent car = bay.car && (bay.car.state == CarAgent.State.InBay || bay.car.state == CarAgent.State.ToBay) ? bay.car : null;
            if (!car && bay.exiting && Inside(bay, bay.exiting.transform.position, 1f)) car = bay.exiting;
            var pc = PlayerController.I;
            Vector3 pp = pc ? pc.transform.position : new Vector3(0, -100, 0);

            const int sub = 2;
            float h = dt / sub;
            for (int s = 0; s < sub; s++)
            {
                for (int i = 1; i < N - 1; i++)
                {
                    Vector3 v = (p[i] - q[i]) * 0.982f;
                    q[i] = p[i];
                    p[i] += v + Vector3.down * (9.81f * h * h);
                }
                p[0] = a; p[N - 1] = end;
                for (int it = 0; it < 14; it++)
                {
                    for (int i = 0; i < N - 1; i++)
                    {
                        Vector3 dv = p[i + 1] - p[i];
                        float l = dv.magnitude;
                        if (l < 1e-6f) continue;
                        float w0 = i == 0 ? 0 : 1, w1 = i + 1 == N - 1 ? 0 : 1, ws = w0 + w1;
                        if (ws <= 0) continue;
                        Vector3 corr = dv * ((l - seg) / l / ws);
                        p[i] += corr * w0; p[i + 1] -= corr * w1;
                    }
                    if ((it & 3) == 3 || it == 13) Collide(car, pp);
                }
            }
            BuildMesh();
        }

        void Collide(CarAgent car, Vector3 pp)
        {
            for (int i = 1; i < N - 1; i++)
            {
                Vector3 v = p[i];
                // zemin: üstünde sürtünerek durur
                if (v.y < R)
                {
                    v.y = R;
                    q[i].x = Mathf.Lerp(q[i].x, v.x, 0.35f); q[i].z = Mathf.Lerp(q[i].z, v.z, 0.35f); q[i].y = v.y;
                }
                // araç: alt gövde ve kabin iki kutu sayılır
                if (car)
                {
                    var ct = car.transform;
                    Vector3 lp = ct.InverseTransformPoint(v);
                    float hw = car.width * 0.5f + R, hl = car.length * 0.5f + R;
                    bool moved = PushOut(ref lp, new Vector3(-hw, -1f, -hl), new Vector3(hw, car.height * 0.58f + R, hl));
                    moved |= PushOut(ref lp, new Vector3(-hw + 0.12f, -1f, -hl * 0.48f), new Vector3(hw - 0.12f, car.height + R, hl * 0.42f));
                    if (moved) { v = ct.TransformPoint(lp); q[i] = Vector3.Lerp(q[i], v, 0.5f); }
                }
                // oyuncunun bacakları (tabancaya yakın son parçalar hariç)
                if (i < N - 5 && v.y < 1.6f)
                {
                    Vector3 o = v - pp; o.y = 0;
                    float m = o.magnitude;
                    if (m < 0.26f) v += (m > 1e-4f ? o / m : Vector3.right) * (0.26f - m);
                }
                p[i] = v;
            }
        }

        static bool PushOut(ref Vector3 lp, Vector3 min, Vector3 max)
        {
            if (lp.x <= min.x || lp.x >= max.x || lp.y <= min.y || lp.y >= max.y || lp.z <= min.z || lp.z >= max.z) return false;
            float dx0 = lp.x - min.x, dx1 = max.x - lp.x, dy1 = max.y - lp.y, dz0 = lp.z - min.z, dz1 = max.z - lp.z;
            float m = Mathf.Min(Mathf.Min(dx0, dx1), Mathf.Min(dy1, Mathf.Min(dz0, dz1)));
            if (m == dy1) lp.y = max.y;
            else if (m == dx0) lp.x = min.x;
            else if (m == dx1) lp.x = max.x;
            else if (m == dz0) lp.z = min.z;
            else lp.z = max.z;
            return true;
        }

        readonly List<Vector3> smooth = new List<Vector3>();
        void BuildMesh()
        {
            smooth.Clear();
            for (int i = 0; i < N - 1; i++)
            {
                Vector3 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, N - 1)];
                for (int k = 0; k < 3; k++) smooth.Add(CR(p0, p1, p2, p3, k / 3f));
            }
            smooth.Add(p[N - 1]);
            Tube(mesh, smooth, R, 8);
        }

        static Vector3 CR(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        static List<Vector3> Smooth(List<Vector3> c, int per)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < c.Count - 1; i++)
            {
                Vector3 p0 = c[Mathf.Max(i - 1, 0)], p1 = c[i], p2 = c[i + 1], p3 = c[Mathf.Min(i + 2, c.Count - 1)];
                for (int k = 0; k < per; k++) o.Add(CR(p0, p1, p2, p3, k / (float)per));
            }
            o.Add(c[c.Count - 1]);
            return o;
        }

        static readonly List<Vector3> tv = new List<Vector3>(), tn = new List<Vector3>();
        static readonly List<Vector2> tuv = new List<Vector2>();
        static readonly List<int> tt = new List<int>();

        /// Nokta dizisinden boru ağı (paralel taşınan çerçeveyle, burulmasız)
        public static void Tube(Mesh m, IList<Vector3> pts, float r, int sides)
        {
            tv.Clear(); tn.Clear(); tuv.Clear(); tt.Clear();
            int n = pts.Count;
            Vector3 prevT = (pts[1] - pts[0]).normalized;
            Vector3 nrm = Vector3.Cross(prevT, Mathf.Abs(prevT.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            float vAcc = 0;
            for (int i = 0; i < n; i++)
            {
                Vector3 t = i == 0 ? pts[1] - pts[0] : i == n - 1 ? pts[n - 1] - pts[n - 2] : pts[i + 1] - pts[i - 1];
                if (t.sqrMagnitude < 1e-10f) t = prevT; t.Normalize();
                // çerçeveyi bir önceki teğetten bu teğete döndür
                nrm = Quaternion.FromToRotation(prevT, t) * nrm;
                nrm = (nrm - Vector3.Dot(nrm, t) * t).normalized;
                Vector3 bin = Vector3.Cross(t, nrm);
                prevT = t;
                if (i > 0) vAcc += Vector3.Distance(pts[i], pts[i - 1]);
                for (int k = 0; k <= sides; k++)
                {
                    float ang = k / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = nrm * Mathf.Cos(ang) + bin * Mathf.Sin(ang);
                    tv.Add(pts[i] + dir * r); tn.Add(dir); tuv.Add(new Vector2(k / (float)sides, vAcc * 4f));
                }
            }
            int ring = sides + 1;
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = i * ring + k, b = a + 1, c = a + ring, d = c + 1;
                    tt.Add(a); tt.Add(b); tt.Add(c); tt.Add(b); tt.Add(d); tt.Add(c);
                }
            m.Clear();
            m.SetVertices(tv); m.SetNormals(tn); m.SetUVs(0, tuv); m.SetTriangles(tt, 0);
            m.RecalculateBounds();
        }
    }

    /// Makinenin yanındaki tabanca askısı: E ile tabancayı alır ya da geri asar.
    public class TabancaAskisi : Interactable
    {
        public Bay bay;
        bool Mine => ToolController.I && ToolController.I.HoseBay == bay;
        public override string Prompt => Mine ? "Tabancayı askıya as" : !bay.Unlocked ? "Bu bölme kapalı" : "Basınçlı yıkama tabancasını al";
        public override void Interact(PlayerController p)
        {
            var tc = ToolController.I; if (!tc) return;
            if (Mine) tc.Holster();
            else if (bay.Unlocked) tc.SetTool(ToolType.Pressure);
        }
    }

    /// Basınçlı yıkama tabancası, lans ve köpük lansı: oyuncunun elinde, askıda ve çırakta aynı model.
    public static class Tabanca
    {
        static Material brass, rubber, galv, tipMat, soapBand, grip;

        static void Mats(GameAssets A)
        {
            if (brass) return;
            brass = new Material(A.toolMetal) { name = "Pirinc" };
            brass.SetColor("_BaseColor", new Color(0.8f, 0.62f, 0.33f)); brass.SetFloat("_Metallic", 1f); brass.SetFloat("_Smoothness", 0.62f);
            rubber = new Material(A.toolDark) { name = "HortumKaucuk" };
            rubber.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.035f)); rubber.SetFloat("_Smoothness", 0.58f); rubber.SetFloat("_Metallic", 0f);
            galv = new Material(A.toolMetal) { name = "Galvaniz" };
            galv.SetColor("_BaseColor", new Color(0.66f, 0.69f, 0.71f)); galv.SetFloat("_Metallic", 0.85f); galv.SetFloat("_Smoothness", 0.45f);
            tipMat = new Material(A.toolDark) { name = "Meme25" };
            tipMat.SetColor("_BaseColor", new Color(0.12f, 0.55f, 0.22f)); tipMat.SetFloat("_Smoothness", 0.5f);
            soapBand = new Material(A.toolDark) { name = "KopukEtiketi" };
            soapBand.SetColor("_BaseColor", new Color(0.16f, 0.45f, 0.85f)); soapBand.SetFloat("_Smoothness", 0.55f);
            grip = new Material(A.toolDark) { name = "KabzaLastik" };
            grip.SetColor("_BaseColor", new Color(0.09f, 0.095f, 0.1f)); grip.SetFloat("_Smoothness", 0.25f);
        }
        public static Material Rubber(GameAssets A) { Mats(A); return rubber; }
        public static Material Galvaniz(GameAssets A) { Mats(A); return galv; }

        public static GameObject P(Transform parent, PrimitiveType t, Vector3 pos, Vector3 sc, Vector3 rot, Material m, bool shadows)
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = sc; g.transform.localEulerAngles = rot;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        /// Kökü gövdenin ortası, +z namlu yönü, kabza -y'de. foam: lans yerine şişeli köpük lansı.
        public static void Build(Transform t, GameAssets A, bool foam, float lanceLen, bool shadows, out Transform tip, out Transform inlet)
        {
            Mats(A);
            // gövde: sarı, arkası yuvarlak, üstünde lastik şerit
            P(t, PrimitiveType.Cube, new Vector3(0, 0, 0.005f), new Vector3(0.044f, 0.058f, 0.15f), Vector3.zero, A.toolYellow, shadows);
            P(t, PrimitiveType.Sphere, new Vector3(0, 0, -0.068f), new Vector3(0.043f, 0.056f, 0.034f), Vector3.zero, A.toolYellow, shadows);
            P(t, PrimitiveType.Cube, new Vector3(0, 0.03f, 0.0f), new Vector3(0.03f, 0.006f, 0.11f), Vector3.zero, grip, shadows);
            // kabza, tetik ve tetik korkuluğu
            P(t, PrimitiveType.Cube, new Vector3(0, -0.075f, -0.045f), new Vector3(0.034f, 0.12f, 0.046f), new Vector3(17, 0, 0), grip, shadows);
            P(t, PrimitiveType.Cube, new Vector3(0, -0.058f, 0.012f), new Vector3(0.012f, 0.075f, 0.016f), new Vector3(12, 0, 0), A.toolDark, shadows);
            P(t, PrimitiveType.Cube, new Vector3(0, -0.072f, 0.05f), new Vector3(0.008f, 0.09f, 0.008f), new Vector3(8, 0, 0), grip, shadows);
            P(t, PrimitiveType.Cube, new Vector3(0, -0.118f, 0.012f), new Vector3(0.008f, 0.008f, 0.08f), Vector3.zero, grip, shadows);
            // kabzanın altındaki döner hortum bağlantısı
            P(t, PrimitiveType.Cylinder, new Vector3(0, -0.142f, -0.064f), new Vector3(0.026f, 0.016f, 0.026f), new Vector3(17, 0, 0), brass, shadows);
            P(t, PrimitiveType.Cylinder, new Vector3(0, -0.162f, -0.07f), new Vector3(0.03f, 0.01f, 0.03f), new Vector3(17, 0, 0), A.toolDark, shadows);
            inlet = new GameObject("HortumGirisi").transform; inlet.SetParent(t, false); inlet.localPosition = new Vector3(0, -0.175f, -0.074f);
            // ön hızlı bağlantı
            P(t, PrimitiveType.Cylinder, new Vector3(0, 0.002f, 0.095f), new Vector3(0.032f, 0.02f, 0.032f), new Vector3(90, 0, 0), A.toolMetal, shadows);
            tip = new GameObject("Uc").transform; tip.SetParent(t, false);
            if (!foam)
            {
                float z0 = 0.11f, z1 = z0 + lanceLen;
                P(t, PrimitiveType.Cylinder, new Vector3(0, 0.002f, (z0 + z1) / 2), new Vector3(0.012f, lanceLen / 2, 0.012f), new Vector3(90, 0, 0), A.toolMetal, shadows);
                P(t, PrimitiveType.Cylinder, new Vector3(0, 0.002f, z0 + 0.09f), new Vector3(0.03f, 0.065f, 0.03f), new Vector3(90, 0, 0), grip, shadows);
                P(t, PrimitiveType.Cylinder, new Vector3(0, 0.002f, z1), new Vector3(0.024f, 0.022f, 0.024f), new Vector3(90, 0, 0), A.toolDark, shadows);
                P(t, PrimitiveType.Cylinder, new Vector3(0, 0.002f, z1 + 0.027f), new Vector3(0.017f, 0.007f, 0.017f), new Vector3(90, 0, 0), tipMat, shadows);
                tip.localPosition = new Vector3(0, 0.002f, z1 + 0.036f);
            }
            else
            {
                // köpük lansı: pirinç gövde, ayar düğmesi, altta sabun şişesi, geniş yelpaze memesi
                P(t, PrimitiveType.Cube, new Vector3(0, 0.004f, 0.14f), new Vector3(0.042f, 0.05f, 0.065f), Vector3.zero, brass, shadows);
                P(t, PrimitiveType.Cylinder, new Vector3(0, 0.04f, 0.14f), new Vector3(0.032f, 0.012f, 0.032f), Vector3.zero, A.toolDark, shadows);
                P(t, PrimitiveType.Cylinder, new Vector3(0, -0.032f, 0.14f), new Vector3(0.034f, 0.014f, 0.034f), Vector3.zero, A.toolDark, shadows);
                P(t, PrimitiveType.Cylinder, new Vector3(0, -0.13f, 0.14f), new Vector3(0.095f, 0.085f, 0.095f), Vector3.zero, A.bottle, shadows);
                P(t, PrimitiveType.Cylinder, new Vector3(0, -0.14f, 0.14f), new Vector3(0.097f, 0.03f, 0.097f), Vector3.zero, soapBand, shadows);
                P(t, PrimitiveType.Cylinder, new Vector3(0, 0.004f, 0.26f), new Vector3(0.02f, 0.085f, 0.02f), new Vector3(90, 0, 0), A.toolMetal, shadows);
                P(t, PrimitiveType.Cylinder, new Vector3(0, 0.004f, 0.36f), new Vector3(0.052f, 0.018f, 0.052f), new Vector3(90, 0, 0), A.toolDark, shadows);
                P(t, PrimitiveType.Cube, new Vector3(0, 0.004f, 0.382f), new Vector3(0.04f, 0.006f, 0.008f), Vector3.zero, brass, shadows);
                tip.localPosition = new Vector3(0, 0.004f, 0.39f);
            }
        }
    }
}
