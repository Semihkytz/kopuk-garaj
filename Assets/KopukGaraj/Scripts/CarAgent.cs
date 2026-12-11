using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    /// Müşteri ya da sokaktan geçen araç: yolu izler, tekerleri döndürür, müşteri bilgilerini taşır.
    public class CarAgent : MonoBehaviour
    {
        public enum State { Arriving, Queued, Advancing, ToBay, InBay, Leaving, Traffic }

        public State state;
        public WashableCar wash;
        public string customer, colorName, typeName, quote, plate;
        public int service, price, spot;
        public float patience, patience0, timeLeft;
        public Bay bay;
        public bool Moving => path != null;
        public bool regular;
        public Color paintColor;
        public float lastTouch = -999f;                  // oyuncunun bu araca en son alet uyguladığı an
        public readonly float[] interiorProgress = new float[3];
        public float InteriorDone
        {
            get { float s = 0; for (int i = 0; i < 3; i++) s += Mathf.Clamp01(interiorProgress[i] / Defs.InteriorTasks[i].seconds); return s / 3f; }
        }
        public float length = 4.5f, width = 1.9f, height = 1.5f;
        /// Araç büyüklüğü: ücret ve süre çarpanı (Kariyer.ApplySize)
        public float sizeMul = 1f, time0 = 240f;
        public int sizeClass = 1, contract = -1;
        public string sizeName = "orta araç";
        /// Ortak oyun: ağdaki numarası, modeli, kir hazırlığı ve tohumu (her bilgisayarda aynı araç ve aynı kir)
        public ushort netId;
        public string modelId = "";
        public int presetIndex = -1, seed;
        /// Katılan için: kurucunun ölçtüğü temizlik (test ve denetim)
        public float hostClean = -1f;
        List<Vector3> lastPts; float lastSpd;

        SplinePath path;
        float s, speed;
        System.Action onDone;
        readonly List<Transform> wheels = new List<Transform>();
        readonly List<float> wheelR = new List<float>();
        AudioSource engine;

        public void Setup()
        {
            // tekerleri bul: adında "wheel" geçen, merkezinde dönen parçalar
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLowerInvariant();
                if (!(n.Contains("wheel") || n.Contains("tekerlek")) || n.Contains("steer") || n.Contains("collider") || n.Contains("direksiyon")) continue;
                bool parentIsWheel = false;
                for (var p = t.parent; p != null && p != transform; p = p.parent) if (wheels.Contains(p)) parentIsWheel = true;
                if (parentIsWheel) continue;
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                // pivot dingil üzerinde değilse döndürme (dingil boyunca kayık olması sorun değil)
                var off = b.center - t.position; off -= Vector3.Project(off, transform.right);
                if (off.magnitude > 0.06f) continue;
                wheels.Add(t); wheelR.Add(Mathf.Max(0.2f, b.extents.y));
            }
            engine = gameObject.AddComponent<AudioSource>();
            engine.clip = AudioFx.Engine; engine.loop = true; engine.spatialBlend = 1; engine.minDistance = 3; engine.maxDistance = 30; engine.volume = 0;
            engine.dopplerLevel = 0.3f; engine.Play();
        }

        public void SetPath(IList<Vector3> pts, float spd, System.Action done)
        {
            if (Net.IsHost && state != State.Traffic) NetSync.CarPath(this, pts, spd);
            var list = new List<Vector3>(pts.Count + 1) { transform.position };
            foreach (var p in pts) if ((p - list[list.Count - 1]).sqrMagnitude > 0.01f) list.Add(p);
            if (list.Count < 2) { done?.Invoke(); return; }
            // bölmeden çıkarken sürücü kapıyı kapatır, motor çalışır
            if (state == State.Leaving && path == null && bay && bay.exiting == this) AudioFx.PlayAt(AudioFx.CarDoor, transform.position + transform.right * 0.9f + Vector3.up, 0.8f, 0.95f + Random.value * 0.1f);
            path = new SplinePath(list); s = 0; speed = spd; onDone = done;
            lastPts = list; lastSpd = spd;
        }

        /// Ortak oyun: yolda giden aracı yerinde durdurur (kurucunun gönderdiği konuma konacak)
        public void StopPath() { path = null; onDone = null; }

        /// Ortak oyun: sonradan katılana gönderilecek, aracın henüz geçmediği yol noktaları
        public List<Vector3> RemainingPath(out float spd)
        {
            var rest = new List<Vector3>(); spd = 0;
            if (path == null || lastPts == null) return rest;
            spd = lastSpd;
            float acc = 0;
            for (int i = 1; i < lastPts.Count; i++)
            {
                acc += Vector3.Distance(lastPts[i - 1], lastPts[i]);
                if (acc > s + 0.05f) rest.Add(lastPts[i]);
            }
            return rest;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            // sırada beklerken rölanti, bölmede motor kapalı
            float target = path != null ? 0.35f : (state == State.Queued || state == State.Arriving || state == State.Advancing ? 0.12f : 0f);
            if (engine) { engine.volume = Mathf.MoveTowards(engine.volume, target, dt); if (path == null) engine.pitch = Mathf.MoveTowards(engine.pitch, 0.62f, dt); }
            if (path == null && engine && engine.volume <= 0 && engine.isPlaying) engine.Pause();
            else if (engine && engine.volume > 0 && !engine.isPlaying) engine.UnPause();
            if (path == null) return;
            float remain = path.Length - s;
            float v = Mathf.Min(speed, 0.6f + remain * 1.2f);
            float ds = Mathf.Min(remain, v * dt);
            s += ds;
            path.Sample(s, out var p, out var t);
            transform.position = p;
            var flat = new Vector3(t.x, 0, t.z);
            if (flat.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(flat);
            for (int i = 0; i < wheels.Count; i++) wheels[i].Rotate(transform.right, ds / wheelR[i] * Mathf.Rad2Deg, Space.World);
            if (engine) engine.pitch = 0.7f + v * 0.06f;
            if (s >= path.Length - 1e-4f)
            {
                path = null;
                if (state == State.ToBay) AudioFx.PlayAt(AudioFx.CarDoor, transform.position + transform.right * 0.9f + Vector3.up, 0.8f, 0.95f + Random.value * 0.1f);
                var d = onDone; onDone = null; d?.Invoke();
            }
        }
    }

    /// Araçları üretir: Resources/Cars klasöründe model varsa onları, yoksa yedek aracı kullanır.
    public static class CarFactory
    {
        static GameObject[] prefabs;

        /// Prefab adı → oyunda görünen model adı
        static readonly Dictionary<string, string> DisplayNames = new Dictionary<string, string>
        {
            { "CarConcept", "Konsept Spor" }, { "Milano95", "Milano Hatchback" }, { "Kiri10", "Kiri Sedan" },
            { "Urban10", "Urban SUV" }, { "Ace11", "Ace Hatchback" }, { "Compact07", "Compact Mini" },
            { "Sigil07", "Sigil Station" }, { "Tozzo98", "Tozzo Sedan" }, { "Kiri94", "Kiri Klasik" },
            { "Conquer89", "Conquer Pikap" }, { "Shvan92", "Shvan Minibüs" },
        };
        public static string DisplayName(string prefab) => DisplayNames.TryGetValue(prefab, out var n) ? n : prefab;
        public static string[] ModelIds { get { Load(); return System.Array.ConvertAll(prefabs, p => p.name); } }
        static void Load() { if (prefabs == null) prefabs = Resources.LoadAll<GameObject>("Cars"); }

        /// forceModel: prefab adı ya da görünen ad (sadık müşteri aynı arabayla gelir)
        /// Test turu için: bir sonraki müşteri aracının modeli
        public static string NextModel;

        public static CarAgent Create(DirtPreset preset, bool traffic, Color? forceColor = null, string forceColorName = null, string forceModel = null, int seed = 0)
        {
            string modelId = "";
            Load();
            if (!traffic && NextModel != null) { forceModel = NextModel; NextModel = null; }
            var (colorName, color) = Defs.Pick(Defs.Colors);
            if (forceColor.HasValue) { color = forceColor.Value; colorName = forceColorName ?? colorName; }
            GameObject model; string typeName;
            if (prefabs.Length > 0)
            {
                var pf = forceModel != null ? System.Array.Find(prefabs, p => p.name == forceModel || DisplayName(p.name) == forceModel) : null;
                if (!pf) pf = Defs.Pick(prefabs);
                model = Object.Instantiate(pf);
                typeName = DisplayName(pf.name); modelId = pf.name;
                Strip(model);
                Repaint(model, color);
            }
            else model = ProceduralCar.Build(out typeName, color, traffic);

            // kök: tabanın ortası zemine otursun, ön taraf +Z
            var root = new GameObject("Arac_" + typeName);
            model.transform.SetParent(root.transform, false);
            var rends = model.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
                // lastikler zemine değsin: modelde lastiklerden aşağı sarkan parçalar araç havada duruyormuş gibi gösteriyordu
                float ground = float.MaxValue;
                foreach (var r in rends)
                {
                    string n = r.name.ToLowerInvariant();
                    if (n.Contains("wheel") && !n.Contains("steer") && !n.Contains("brake") && !n.Contains("rim")) ground = Mathf.Min(ground, r.bounds.min.y);
                }
                if (ground == float.MaxValue) ground = b.min.y;
                if (!groundLogged) { groundLogged = true; Debug.Log($"Araç zemini: en alt nokta {b.min.y:0.000}, lastik altı {ground:0.000}"); }
                model.transform.position -= new Vector3(b.center.x, ground, b.center.z);
            }
            var agent = root.AddComponent<CarAgent>();
            agent.typeName = typeName; agent.colorName = colorName; agent.paintColor = color;
            agent.modelId = modelId; agent.seed = seed != 0 ? seed : Random.Range(1, 100000);
            agent.presetIndex = preset != null ? System.Array.IndexOf(Defs.Presets, preset) : -1;
            agent.plate = model.name.Contains(" ") ? model.name : ProceduralCar.RandomPlate();
            if (rends.Length > 0)
            {
                var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
                agent.length = b.size.z; agent.width = b.size.x; agent.height = b.size.y;
            }
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;

            // temas gölgesi
            if (GameAssets.I.contactShadow)
            {
                var sh = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(sh.GetComponent<Collider>());
                sh.name = "TemasGolgesi"; sh.transform.SetParent(root.transform, false);
                sh.transform.localPosition = new Vector3(0, 0.012f, 0); sh.transform.localRotation = Quaternion.Euler(90, 0, 0);
                sh.transform.localScale = new Vector3(agent.width + 0.5f, agent.length + 0.5f, 1);
                var r = sh.GetComponent<Renderer>(); r.sharedMaterial = GameAssets.I.contactShadow; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            if (traffic)
            {
                var bc = root.AddComponent<BoxCollider>();
                bc.center = new Vector3(0, agent.height / 2, 0); bc.size = new Vector3(agent.width, agent.height, agent.length);
            }
            else
            {
                agent.wash = root.AddComponent<WashableCar>();
                agent.wash.Init(GameAssets.I.washOverlay, preset, agent.seed);
            }
            agent.Setup();
            return agent;
        }

        /// Aracı başka renge boyar (mağaza görüntüleri için)
        static bool groundLogged;
        public static void DebugRepaint(CarAgent car, string name, Color c) { Repaint(car.gameObject, c); car.paintColor = c; car.colorName = name; }

        static readonly int[] ColorIds ={ Shader.PropertyToID("baseColorFactor"), Shader.PropertyToID("_BaseColor"), Shader.PropertyToID("_Color") };

        /// Adında "paint" ya da "boya" geçen malzemeleri müşterinin rengine boyar.
        static void Repaint(GameObject go, Color c)
        {
            var cache = new Dictionary<Material, Material>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (!m) continue;
                    string n = m.name.ToLowerInvariant();
                    if (!(n.Contains("paint") || n.Contains("boya") || n.Contains("bodymat"))) continue;
                    if (!cache.TryGetValue(m, out var inst))
                    {
                        inst = new Material(m);
                        foreach (var id in ColorIds) if (inst.HasProperty(id)) inst.SetColor(id, c);
                        cache[m] = inst;
                    }
                    mats[i] = inst; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// Hazır modellerdeki sürüş betiklerini, fizik ve kamera bileşenlerini kapatır.
        static void Strip(GameObject go)
        {
            foreach (var j in go.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(j);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(r);
            foreach (var c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || c is MeshFilter || c is Renderer) continue;
                if (c is Camera || c is AudioListener || c is AudioSource) { Object.Destroy(c); continue; }
                if (c is Behaviour bh && !(c is Light)) bh.enabled = false;
            }
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
        }
    }
}
