using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    /// Müşteriler: araç bölmeye girince sürücü iner, ofisteki bekleme bankına yürüyüp oturur ya da ayakta telefonuna bakar.
    /// Araç teslim edilince geldiği yoldan geri döner, aracına biner; araç ancak o zaman çıkar.
    public class Musteriler : MonoBehaviour
    {
        static Musteriler inst;
        static Musteriler I { get { if (!inst) inst = new GameObject("Musteriler").AddComponent<Musteriler>(); return inst; } }

        public static readonly string[] Men = { "Brian", "Josh", "Joe" }, Women = { "Elizabeth", "Martha", "Kate" };

        class Kisi
        {
            public CarAgent car; public Insan h;
            public readonly List<Vector3> route = new List<Vector3>();
            public int seat = -1, stand = -1;
            public bool seated, leaving;
        }
        readonly List<Kisi> list = new List<Kisi>();

        /// Müşteri sayısı (test için)
        public static int Count => inst ? inst.list.Count : 0;
        /// Sahnedeki müşteriler (test için)
        public static List<Insan> All { get { var r = new List<Insan>(); if (inst) foreach (var k in inst.list) if (k.h) r.Add(k.h); return r; } }
        public static string Describe()
        {
            if (!inst || inst.list.Count == 0) return "müşteri yok";
            var parts = new List<string>();
            foreach (var k in inst.list) if (k.h) parts.Add($"{k.car.customer}={k.h.name.Replace("Insan_", "")} {k.h.State} ({k.h.transform.position.x:0.0}, {k.h.transform.position.z:0.0}){(k.seat >= 0 ? " bank " + (k.seat + 1) : k.stand >= 0 ? " ayakta " + (k.stand + 1) : "")}{(k.leaving ? " dönüyor" : "")}");
            return string.Join("; ", parts);
        }
        public static int SeatedCount { get { int n = 0; if (inst) foreach (var k in inst.list) if (k.seated) n++; return n; } }

        /// Ada göre model: "Bey" erkek, "Hanım" kadın. Aynı müşteri her gelişinde aynı görünür.
        public static string ModelFor(string customer, ICollection<string> taken = null)
        {
            bool woman = customer != null && customer.EndsWith("Hanım");
            var pool = woman ? Women : Men;
            int h = 7; if (customer != null) foreach (char c in customer) h = h * 31 + c;
            int i0 = (h & 0x7fffffff) % pool.Length;
            for (int k = 0; k < pool.Length; k++)
            {
                string m = pool[(i0 + k) % pool.Length];
                if (taken == null || !taken.Contains(m)) return m;
            }
            return pool[i0];
        }

        /// Sürücü kapısının önü (soldan direksiyonlu: aracın sol yanı, biraz önde)
        public static Vector3 Door(CarAgent car)
        {
            var t = car.transform;
            var p = t.position - t.right * (car.width / 2f + 0.42f) + t.forward * (car.length * 0.07f);
            p.y = 0; return p;
        }

        // ---------- yollar ----------
        /// 0: 1. bölme, 1: 2. bölme, 2: ofis
        static int Region(Vector3 p) => p.x < -3.6f ? 0 : p.x < 3.75f ? 1 : 2;

        /// Duvarlardan geçmeden a'dan b'ye giden yol noktaları (a hariç, b dahil).
        /// Bölmeler arasında ön kapıların içinden (z 6.1), ofise duvarın açık ucundan geçilir.
        public static List<Vector3> Route(Vector3 a, Vector3 b)
        {
            var pts = new List<Vector3>();
            int ra = Region(a), rb = Region(b);
            Vector3 lane1 = new Vector3(-5.3f, 0, 6.1f), lane2W = new Vector3(-2.9f, 0, 6.1f), lane2E = new Vector3(3.15f, 0, 6.1f);
            Vector3 corr = new Vector3(3.15f, 0, 3.6f), gate = new Vector3(4.45f, 0, 2.9f);
            if (ra != rb)
            {
                if (ra == 0) { pts.Add(lane1); if (rb == 1) pts.Add(lane2W); else { pts.Add(lane2E); pts.Add(corr); pts.Add(gate); } }
                else if (ra == 1) { if (rb == 0) { pts.Add(lane2W); pts.Add(lane1); } else { pts.Add(corr); pts.Add(gate); } }
                else { pts.Add(gate); pts.Add(corr); if (rb == 0) { pts.Add(lane2E); pts.Add(lane1); } }
            }
            pts.Add(new Vector3(b.x, 0, b.z));
            return pts;
        }

        // ---------- varış ----------
        public static void Arrive(CarAgent car)
        {
            if (!car || !Insan.Prefab(Men[0])) return;
            I.StartCoroutine(I.GetOut(car));
        }

        IEnumerator GetOut(CarAgent car)
        {
            yield return new WaitForSeconds(0.8f);
            if (!car || car.state != CarAgent.State.InBay || list.Exists(x => x.car == car)) yield break;
            var taken = new HashSet<string>(); foreach (var x in list) if (x.h) taken.Add(x.h.name.Replace("Insan_", ""));
            Vector3 door = Door(car);
            var h = Insan.Spawn(ModelFor(car.customer, taken), door, Quaternion.LookRotation(-car.transform.right));
            if (!h) yield break;
            var k = new Kisi { car = car, h = h };
            list.Add(k);
            // yer seç: boş bank (çoğunlukla) ya da ayakta bekleme noktası
            var seats = Layout.Seats; var stands = Layout.StandSpots;
            var freeSeats = new List<int>(); for (int i = 0; i < seats.Length; i++) if (!list.Exists(x => x.seat == i)) freeSeats.Add(i);
            var freeStands = new List<int>(); for (int i = 0; i < stands.Length; i++) if (!list.Exists(x => x.stand == i)) freeStands.Add(i);
            Vector3 dest;
            if (freeSeats.Count > 0 && (Random.value < 0.7f || freeStands.Count == 0))
            {
                k.seat = freeSeats[Random.Range(0, freeSeats.Count)];
                dest = seats[k.seat] + Vector3.right * Layout.SeatStep;
            }
            else if (freeStands.Count > 0) { k.stand = freeStands[Random.Range(0, freeStands.Count)]; dest = stands[k.stand]; }
            else dest = Layout.Gate + new Vector3(1.2f + Random.value, 0, -1.5f - Random.value * 2f);
            k.route.AddRange(Route(door, dest));
            h.WalkTo(k.route, () => Settle(k), Random.Range(1.2f, 1.4f));
        }

        void Settle(Kisi k)
        {
            if (!k.h || k.leaving) return;
            if (k.seat >= 0)
            {
                k.h.SitAt(Layout.Seats[k.seat], Vector3.right, () => { if (!k.leaving) k.seated = true; });
            }
            else
            {
                // ayakta: çoğu telefonuna bakar
                k.h.Face(k.stand >= 0 ? Layout.StandFace[k.stand] : Vector3.left);
                k.h.SetIdle(Random.value < 0.7f ? "Mesaj" : "Bekle");
            }
        }

        // ---------- teslim ----------
        /// Teslimde çağrılır: müşteri aracına döner, biner; sonra go() aracı yola çıkarır. Müşteri yoksa hemen çıkar.
        public static void Collect(CarAgent car, System.Action go)
        {
            var k = inst ? inst.list.Find(x => x.car == car) : null;
            if (k == null || !k.h) { go(); return; }
            k.leaving = true;
            inst.StartCoroutine(inst.Return(k, go));
        }

        IEnumerator Return(Kisi k, System.Action go)
        {
            var h = k.h;
            // yoldayken çağrıldıysa geçtiği son noktadan, yerine vardıysa sondan bir önceki noktadan geri döner
            int start = h.Moving ? h.Passed - 1 : k.route.Count - 2;
            h.Stop();
            if (k.seat >= 0 && (k.seated || h.State == "Otur"))
            {
                yield return new WaitForSeconds(Random.Range(0.2f, 0.6f));
                bool up = false;
                h.StandUp(Layout.Seats[k.seat] + Vector3.right * Layout.SeatStep, () => up = true);
                while (!up && h) yield return null;
                k.seated = false;
            }
            else if (h.State == "Mesaj") { h.SetIdle("Bekle"); yield return new WaitForSeconds(0.4f); }
            if (!h || !k.car) { Finish(k, go); yield break; }
            // geçtiği yolu tersten izle
            var back = new List<Vector3>();
            for (int i = Mathf.Min(start, k.route.Count - 1); i >= 0; i--) back.Add(k.route[i]);
            back.Add(Door(k.car));
            bool arrived = false;
            h.WalkTo(back, () => arrived = true, 1.45f);
            float t0 = Time.time;
            while (!arrived && h && k.car && Time.time - t0 < 60f) yield return null;
            if (h && k.car)
            {
                h.Face(k.car.transform.position - h.transform.position);
                yield return new WaitForSeconds(0.35f);
            }
            Finish(k, go);
        }

        void Finish(Kisi k, System.Action go)
        {
            list.Remove(k);
            if (k.h) Destroy(k.h.gameObject);
            if (k.car) StartCoroutine(Later(0.3f, go)); else go();
        }

        static IEnumerator Later(float s, System.Action a) { yield return new WaitForSeconds(s); a(); }

        void Update()
        {
            // aracı kaybolan (yeni oyun, kayıt yükleme) müşteriyi temizle
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var k = list[i];
                if (!k.car || !k.h) { if (k.h) Destroy(k.h.gameObject); list.RemoveAt(i); }
            }
        }

        /// Ortak oyun: aracı yola çıkan müşterinin insanı hemen kaldırılır (araca binmiş sayılır)
        public static void Remove(CarAgent car)
        {
            if (!inst) return;
            var k = inst.list.Find(x => x.car == car);
            if (k == null) return;
            inst.list.Remove(k);
            if (k.h) Destroy(k.h.gameObject);
        }

        /// Tüm müşterileri kaldırır (ana menüye dönüş, yeni oyun)
        public static void Clear()
        {
            if (!inst) return;
            inst.StopAllCoroutines();
            foreach (var k in inst.list) if (k.h) Destroy(k.h.gameObject);
            inst.list.Clear();
        }
    }
}
