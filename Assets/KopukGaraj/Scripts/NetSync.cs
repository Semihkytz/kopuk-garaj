using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace KopukGaraj
{
    /// Ortak dükkânın eşitlenmesi.
    /// Kurucu: müşterileri, araçları, parayı, saati ve kaydı yönetir; değişiklikleri katılanlara yollar.
    /// Katılan: dükkânın kopyasını gösterir, kendi yaptığı işi (yıkama darbeleri, iç temizlik, malzeme kullanımı)
    /// hemen kendi ekranına uygular ve kurucuya gönderir; para harcayan her işlem kurucuya istek olarak gider.
    /// Yıkama: her araçtaki kir ızgarası aynı tohumla kurulduğundan, aynı darbeler ve aynı zaman adımları
    /// uygulanınca her bilgisayarda aynı sonucu verir; ızgaranın kendisi yalnızca sonradan katılana bir kez gönderilir.
    public class NetSync : MonoBehaviour
    {
        public static NetSync I;
        public enum M : byte
        {
            Welcome = 1, PlayerJoin, PlayerLeave, State, Live, CarSpawn, CarPath, CarState, CarGone, Wash, WashUp, Avatar, Req,
            Toast, Hint, Result, LevelUp, DayEnd, NextDay, BoxSpawn, BoxCarry, BoxDrop, BoxGone, Interior, Use, GunRelease, Appr,
        }
        public enum R : byte { ToggleOpen = 1, Order, Upgrade, Price, Apprentice, EndDay, NextDay, Contract, Deliver, BoxPick, BoxShelf }

        /// Katılan: dükkânın durumu geldi, oyun başladı
        public static bool Welcomed;
        /// Kurucu: dükkânın durumu gönderilmiş katılanlar
        public static readonly List<ulong> Ready = new List<ulong>();
        readonly List<ulong> pendingWelcome = new List<ulong>();

        GameManager GM => GameManager.I;
        void Awake() { I = this; }
        void OnDestroy() { if (I == this) { Clear(); I = null; } }

        /// Bağlantı kapanınca her şeyi sıfırlar
        public void Clear()
        {
            Welcomed = false; Ready.Clear(); pendingWelcome.Clear();
            outbox.Clear(); opStream.SetLength(0); opIndex.Clear();
            cars.Clear(); boxes.Clear();
            OrtakOyuncu.ClearAll();
            for (int k = 0; k < 3; k++) pendingStock[k] = 0;
            pendingUtility = 0;
            lastStateJson = null; nextId = 0;
        }

        // ---------- varlık numaraları ----------
        ushort nextId;
        readonly Dictionary<ushort, CarAgent> cars = new Dictionary<ushort, CarAgent>();
        readonly Dictionary<ushort, SupplyBox> boxes = new Dictionary<ushort, SupplyBox>();
        ushort NewId() { do nextId++; while (nextId == 0 || cars.ContainsKey(nextId) || boxes.ContainsKey(nextId)); return nextId; }
        public static CarAgent Car(ushort id) => I && I.cars.TryGetValue(id, out var c) && c ? c : null;
        public static SupplyBox Box(ushort id) => I && I.boxes.TryGetValue(id, out var b) && b ? b : null;

        /// Kurucu: araca numara verir (yol iletisi araç duyurulmadan önce de gönderilebilsin diye hemen)
        static ushort CarId(CarAgent c)
        {
            if (c.netId == 0) { c.netId = I.NewId(); I.cars[c.netId] = c; }
            return c.netId;
        }

        // ---------- giden olaylar (sırayla) ----------
        struct Ev { public Pack p; public ulong to, except; }
        readonly List<Ev> outbox = new List<Ev>();
        static void Post(Pack p, ulong to = ulong.MaxValue, ulong except = ulong.MaxValue)
        {
            if (!I || !Net.IsHost) return;
            I.outbox.Add(new Ev { p = p, to = to, except = except });
        }
        static bool HostWithGuests => I && Net.IsHost && (Ready.Count > 0 || I.pendingWelcome.Count > 0);

        // ---------- bildirimler ----------
        /// Dükkânla ilgili bildirim: kurucuda gösterilir ve herkese gider
        public static void Toast(string text, bool info = false)
        {
            UIManager.I?.Toast(text, info);
            if (HostWithGuests) { var p = new Pack(M.Toast); p.S(text); p.W.Write(info); Post(p); }
        }
        public static void Hint(string key, string text, float cooldown = 10, bool info = false)
        {
            bool shown = UIManager.I && UIManager.I.Hint(key, text, cooldown, info);
            if (shown && HostWithGuests) { var p = new Pack(M.Hint); p.S(key).S(text); p.W.Write(cooldown); p.W.Write(info); Post(p); }
        }
        /// Teslim sonucu: herkes sonuç kartını görür, müşteri aracına döner
        public static void Delivered(CarAgent car, GameManager.Result r)
        {
            if (!HostWithGuests) return;
            var p = new Pack(M.Result); p.W.Write(CarId(car)); p.W.Write((byte)r.stars); p.W.Write(r.pay); p.W.Write(r.tip); p.S(r.comment); p.W.Write(r.late);
            p.W.Write(r.m.clean); p.W.Write(r.m.scratch); p.W.Write(r.m.spots); p.W.Write(r.m.stains);
            Post(p);
        }
        public static void LevelUp(int level, List<string> opened)
        {
            if (!HostWithGuests) return;
            var p = new Pack(M.LevelUp); p.W.Write(level); p.W.Write(opened.Count); foreach (var s in opened) p.S(s);
            Post(p);
        }
        public static void DayEnded()
        {
            if (!HostWithGuests) return;
            var p = new Pack(M.DayEnd); I.WriteState(p); Post(p);
        }
        public static void DayStarted()
        {
            if (!HostWithGuests) return;
            var p = new Pack(M.NextDay); I.WriteState(p); Post(p);
        }

        // ---------- araç olayları (kurucu) ----------
        public static void CarPath(CarAgent car, IList<Vector3> pts, float speed)
        {
            if (!I || !Net.IsHost || car.state == CarAgent.State.Traffic) return;
            var p = new Pack(M.CarPath); p.W.Write(CarId(car)); p.W.Write((byte)pts.Count); foreach (var v in pts) p.V(v); p.W.Write(speed);
            Post(p);
        }

        // ---------- koliler (kurucu) ----------
        public static void BoxSpawned(SupplyBox b)
        {
            if (!I || !Net.IsHost) return;
            b.netId = I.NewId(); I.boxes[b.netId] = b;
            var p = new Pack(M.BoxSpawn); p.W.Write(b.netId); p.W.Write((byte)b.type); p.V(b.transform.position); p.W.Write(b.transform.eulerAngles.y);
            Post(p);
        }
        public static void BoxCarried(SupplyBox b, ulong who)
        {
            if (!I || !Net.IsHost || b.netId == 0) return;
            var p = new Pack(M.BoxCarry); p.W.Write(b.netId); p.W.Write(who); Post(p);
        }
        public static void BoxDropped(SupplyBox b, ulong except = ulong.MaxValue)
        {
            if (!I || b.netId == 0) return;
            var p = new Pack(M.BoxDrop); p.W.Write(b.netId); p.V(b.transform.position); p.W.Write(b.transform.eulerAngles.y);
            if (Net.IsHost) Post(p, ulong.MaxValue, except);
            else if (Net.Joined) Net.SendHost(p);
        }
        public static void BoxGone(SupplyBox b)
        {
            if (!I || !Net.IsHost || b.netId == 0) return;
            I.boxes.Remove(b.netId);
            var p = new Pack(M.BoxGone); p.W.Write(b.netId); Post(p);
        }

        // ---------- istekler (katılan → kurucu) ----------
        public static void Req(R r, int a = 0, int b = 0)
        {
            if (!Net.Joined) return;
            var p = new Pack(M.Req); p.W.Write((byte)r); p.W.Write(a); p.W.Write(b);
            Net.SendHost(p);
        }

        // ---------- yıkama darbeleri ----------
        readonly MemoryStream opStream = new MemoryStream(8192);
        BinaryWriter opW;
        readonly List<(ulong src, int off, int len)> opIndex = new List<(ulong, int, int)>();
        static bool replaying;
        static ulong source = Net.HostId;
        /// Yıkama işlemleri kaydedilsin mi (kurucu: katılan varsa; katılan: kendi yaptıkları)
        public static bool Recording => I && !replaying && (HostWithGuests || Net.Joined);

        BinaryWriter OpBegin(out int off) { if (opW == null) opW = new BinaryWriter(opStream); opStream.Seek(0, SeekOrigin.End); off = (int)opStream.Length; return opW; }
        void OpEnd(int off) { opIndex.Add((Net.IsHost ? source : Net.LocalId, off, (int)opStream.Length - off)); }

        public static void RecordStroke(WashableCar wc, ToolType tool, Vector3 wp, Vector3 wd, float radius, float dt, float power, float mv, float mitt, float scr)
        {
            var car = wc.GetComponent<CarAgent>();
            if (!car || (car.netId == 0 && !Net.IsHost)) return;
            ushort id = Net.IsHost ? CarId(car) : car.netId;
            var w = I.OpBegin(out int off);
            var lp = wc.transform.InverseTransformPoint(wp); var ld = wc.transform.InverseTransformDirection(wd);
            w.Write((byte)1); w.Write(id); w.Write((byte)tool);
            w.Write(lp.x); w.Write(lp.y); w.Write(lp.z);
            w.Write(Mathf.FloatToHalf(ld.x)); w.Write(Mathf.FloatToHalf(ld.y)); w.Write(Mathf.FloatToHalf(ld.z));
            w.Write(Mathf.FloatToHalf(radius)); w.Write(dt); w.Write(Mathf.FloatToHalf(power));
            w.Write(Mathf.FloatToHalf(mv)); w.Write(Mathf.FloatToHalf(mitt)); w.Write(Mathf.FloatToHalf(scr));
            I.OpEnd(off);
        }

        public static void RecordSim(WashableCar wc, float dt, float spotK, float evap)
        {
            if (!Net.IsHost) return;
            var car = wc.GetComponent<CarAgent>(); if (!car) return;
            var w = I.OpBegin(out int off);
            w.Write((byte)2); w.Write(CarId(car)); w.Write(dt); w.Write(spotK); w.Write(evap);
            I.OpEnd(off);
        }

        /// Gelen işlemleri sırayla uygular
        void ApplyOps(BinaryReader r, ulong from)
        {
            int n = r.ReadInt32();
            var st = new ToolStats();
            for (int i = 0; i < n; i++)
            {
                byte op = r.ReadByte();
                ushort id = r.ReadUInt16();
                var car = Car(id);
                if (op == 1)
                {
                    var tool = (ToolType)r.ReadByte();
                    var lp = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    var ld = new Vector3(r.H(), r.H(), r.H());
                    float rad = r.H(), dt = r.ReadSingle(), pow = r.H(), mv = r.H(), mitt = r.H(), scr = r.H();
                    if (!car || !car.wash) continue;
                    var t = car.wash.transform;
                    if (Net.IsHost) { source = from; car.lastTouch = Time.time; }
                    else replaying = true;
                    car.wash.Apply(tool, t.TransformPoint(lp), t.TransformDirection(ld), rad, dt, pow, mv, mitt, scr, ref st);
                    replaying = false; source = Net.HostId;
                }
                else if (op == 2)
                {
                    float dt = r.ReadSingle(), k = r.ReadSingle(), ev = r.ReadSingle();
                    if (!car || !car.wash || Net.IsHost) continue;
                    replaying = true; car.wash.Simulate(dt, k, ev); replaying = false;
                }
            }
        }

        // ---------- katılanın kendi kullanımı (kurucuya toplu gider) ----------
        readonly Dictionary<int, float> pendingStock = new Dictionary<int, float> { { 0, 0 }, { 1, 0 }, { 2, 0 } };
        float pendingUtility, useT;
        /// Malzeme harcar: kurucuda doğrudan, katılanda önce kendi ekranında, sonra kurucuya bildirerek
        public static void UseStock(int k, float amount)
        {
            var s = GameManager.I.save;
            s.stock[k] = Mathf.Max(0, s.stock[k] - amount);
            if (I && Net.Joined) I.pendingStock[k] += amount;
        }
        public static void AddUtility(float amount)
        {
            GameManager.I.day.utility += amount;
            if (I && Net.Joined) I.pendingUtility += amount;
        }

        float interiorT;
        /// Katılan: iç temizlik ilerlemesini kurucuya bildirir
        public static void Interior(CarAgent car, int task)
        {
            if (!I || !Net.Joined || car.netId == 0 || Time.time < I.interiorT) return;
            I.interiorT = Time.time + 0.1f;
            var p = new Pack(M.Interior); p.W.Write(car.netId); p.W.Write((byte)task); p.W.Write(car.interiorProgress[task]);
            Net.SendHost(p);
        }

        // ---------- kurucu: katılan geldi / gitti ----------
        public void HostJoined(NetPlayer p)
        {
            pendingWelcome.Add(p.id);
            p.avatar = OrtakOyuncu.Create(p);
            var j = new Pack(M.PlayerJoin); WritePlayer(j, p); Post(j);
            Toast($"{p.name} dükkâna katıldı. Birlikte çalışıyorsunuz.", true);
            Debug.Log($"[AG] {p.name} katıldı (numara {p.id})");
        }

        public void HostLeft(NetPlayer p)
        {
            Ready.Remove(p.id); pendingWelcome.Remove(p.id);
            if (p.avatar)
            {
                // taşıdığı koli yere düşer
                var b = p.avatar.carried;
                if (b) { p.avatar.carried = null; PlaceBox(b, p.avatar.transform.position + p.avatar.transform.forward * 0.7f, p.avatar.transform.eulerAngles.y); BoxDropped(b); }
                Destroy(p.avatar.gameObject);
            }
            var l = new Pack(M.PlayerLeave); l.W.Write(p.id); Post(l);
            Toast($"{p.name} oyundan ayrıldı.", true);
            Debug.Log($"[AG] {p.name} ayrıldı");
        }

        static void WritePlayer(Pack p, NetPlayer q) { p.W.Write(q.id); p.S(q.name); p.W.Write((byte)q.skin); p.W.Write((byte)q.glove); p.W.Write((byte)q.outfit); }
        static NetPlayer ReadPlayer(BinaryReader r) => new NetPlayer { id = r.ReadUInt64(), name = r.ReadString(), skin = r.ReadByte(), glove = r.ReadByte(), outfit = r.ReadByte() };

        // ---------- dükkân durumu ----------
        string lastStateJson; float stateT, liveT, avatarT, apprT;

        string SaveJson()
        {
            // stok sürekli azalır: sık değişmesin diye yuvarlanmış hâli gönderilir (tam değeri canlı iletide)
            var s = GM.save; var keep = (float[])s.stock.Clone();
            for (int i = 0; i < s.stock.Length; i++) s.stock[i] = Mathf.Round(s.stock[i] * 10f) / 10f;
            string j = JsonUtility.ToJson(s);
            s.stock = keep;
            return j;
        }

        void WriteState(Pack p)
        {
            p.S(SaveJson()); p.S(JsonUtility.ToJson(GM.day)); p.S(GM.endNote ?? ""); p.W.Write(GM.dayEnded);
            p.W.Write(GM.clock); p.W.Write(GM.open);
        }

        void ReadState(BinaryReader r)
        {
            var gm = GM; var s = gm.save;
            string json = r.ReadString(), dayJson = r.ReadString(), note = r.ReadString();
            bool ended = r.ReadBoolean(); float clock = r.ReadSingle(); bool open = r.ReadBoolean();
            var upg0 = (int[])s.upg.Clone(); bool ap0 = s.apprentice; string shop0 = s.shopName;
            float stockSum0 = s.stock[0] + s.stock[1] + s.stock[2];
            JsonUtility.FromJsonOverwrite(json, s);
            gm.NormalizeGuest();
            for (int k = 0; k < 3; k++) s.stock[k] = Mathf.Max(0, s.stock[k] - pendingStock[k]);
            gm.day = JsonUtility.FromJson<DayStats>(dayJson) ?? new DayStats();
            gm.endNote = note == "" ? null : note; gm.dayEnded = ended;
            gm.clock = clock;
            if (gm.open != open) { gm.open = open; if (gm.sign) gm.sign.Refresh(); }
            bool upgChanged = false; for (int i = 0; i < upg0.Length && i < s.upg.Length; i++) if (upg0[i] != s.upg[i]) upgChanged = true;
            if (upgChanged) { gm.ApplyUpgrades(); UIManager.I?.RefreshHotbar(); }
            if (ap0 != s.apprentice) Apprentice.Ensure(s.apprentice);
            if (shop0 != s.shopName) { Kimlik.ApplyWorld(s.shopName); UIManager.I?.SetBrand(s.shopName); }
            if (Mathf.Abs(s.stock[0] + s.stock[1] + s.stock[2] - stockSum0) > 0.4f && gm.shelf) gm.shelf.Refresh();
            UIManager.I?.RefreshPC();
        }

        void SendLive()
        {
            var gm = GM; var s = gm.save;
            var p = new Pack(M.Live);
            p.W.Write(gm.clock); p.W.Write(gm.open); p.W.Write(s.money); p.W.Write(s.rep);
            for (int k = 0; k < 3; k++) p.W.Write(s.stock[k]);
            int n = 0; foreach (var c in gm.cars) if (c && c.netId != 0) n++;
            p.W.Write((byte)Mathf.Min(n, 255));
            int written = 0;
            foreach (var c in gm.cars)
            {
                if (!c || c.netId == 0 || written >= 255) continue;
                written++;
                p.W.Write(c.netId); p.W.Write(c.timeLeft); p.W.Write(c.patience);
                for (int i = 0; i < 3; i++) p.H(c.interiorProgress[i]);
                p.H(c.wash ? c.wash.metrics.clean : 0);
            }
            Net.SendAll(p, false);
        }

        void ReadLive(BinaryReader r)
        {
            var gm = GM; var s = gm.save;
            float clock = r.ReadSingle(); bool open = r.ReadBoolean(); int money = r.ReadInt32(); float rep = r.ReadSingle();
            var st = new float[3]; for (int k = 0; k < 3; k++) st[k] = r.ReadSingle();
            if (Mathf.Abs(gm.clock - clock) > 0.5f) gm.clock = clock; else gm.clock = Mathf.Lerp(gm.clock, clock, 0.5f);
            if (gm.open != open) { gm.open = open; if (gm.sign) gm.sign.Refresh(); }
            s.money = money; s.rep = rep;
            for (int k = 0; k < 3; k++) s.stock[k] = Mathf.Max(0, st[k] - pendingStock[k]);
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                ushort id = r.ReadUInt16(); float tl = r.ReadSingle(), pat = r.ReadSingle();
                float i0 = r.H(), i1 = r.H(), i2 = r.H(), clean = r.H();
                var c = Car(id); if (!c) continue;
                c.timeLeft = tl; c.patience = pat;
                c.interiorProgress[0] = Mathf.Max(c.interiorProgress[0], i0);
                c.interiorProgress[1] = Mathf.Max(c.interiorProgress[1], i1);
                c.interiorProgress[2] = Mathf.Max(c.interiorProgress[2], i2);
                c.hostClean = clean;
            }
        }

        // ---------- araçların yazılması ----------
        readonly Dictionary<ushort, (CarAgent.State st, int bay, int spot, int exit)> sent = new Dictionary<ushort, (CarAgent.State, int, int, int)>();
        readonly HashSet<ushort> announced = new HashSet<ushort>();

        int ExitBay(CarAgent c) { foreach (var b in GM.bays) if (b.exiting == c) return b.index; return -1; }

        void WriteSpec(Pack p, CarAgent c)
        {
            p.W.Write(c.netId); p.S(c.modelId); p.W.Write((byte)Mathf.Max(0, c.presetIndex)); p.W.Write(c.seed);
            p.C(c.paintColor); p.S(c.colorName); p.S(c.plate); p.S(c.customer); p.S(c.quote);
            p.W.Write((byte)c.service); p.W.Write(c.price); p.W.Write((sbyte)c.contract); p.W.Write(c.regular);
            WriteDyn(p, c);
        }

        void WriteDyn(Pack p, CarAgent c)
        {
            p.W.Write((byte)c.state); p.W.Write((sbyte)(c.bay ? c.bay.index : -1)); p.W.Write((sbyte)c.spot); p.W.Write((sbyte)ExitBay(c));
            p.V(c.transform.position); p.W.Write(c.transform.eulerAngles.y);
            p.W.Write(c.timeLeft); p.W.Write(c.time0); p.W.Write(c.patience); p.W.Write(c.patience0);
        }

        CarAgent ReadSpawn(BinaryReader r)
        {
            ushort id = r.ReadUInt16(); string model = r.ReadString(); int pi = r.ReadByte(); int seed = r.ReadInt32();
            var col = r.C(); string colName = r.ReadString(), plate = r.ReadString(), cust = r.ReadString(), quote = r.ReadString();
            int svc = r.ReadByte(), price = r.ReadInt32(), contract = r.ReadSByte(); bool regular = r.ReadBoolean();
            var old = Car(id);
            if (old) { ReadDyn(r, old, true); return old; }
            var preset = Defs.Presets[Mathf.Clamp(pi, 0, Defs.Presets.Length - 1)];
            var car = CarFactory.Create(preset, false, col, colName, model, seed);
            Kariyer.ApplySize(car);
            car.netId = id; car.presetIndex = pi; car.customer = cust; car.quote = quote; car.plate = plate;
            car.service = svc; car.price = price; car.contract = contract; car.regular = regular;
            if (contract >= 0 && contract < Kariyer.Contracts.Length && Kariyer.Contracts[contract].roofSign) Kariyer.AddTaxiSign(car);
            cars[id] = car;
            GM.cars.Add(car);
            ReadDyn(r, car, true);
            return car;
        }

        void ReadDyn(BinaryReader r, CarAgent car, bool snap)
        {
            var st = (CarAgent.State)r.ReadByte(); int bayI = r.ReadSByte(), spot = r.ReadSByte(), exit = r.ReadSByte();
            var pos = r.V(); float yaw = r.ReadSingle();
            car.timeLeft = r.ReadSingle(); car.time0 = r.ReadSingle(); car.patience = r.ReadSingle(); car.patience0 = r.ReadSingle();
            var gm = GM; var prev = car.state;
            car.state = st; car.spot = spot;
            var bay = bayI >= 0 && bayI < gm.bays.Length ? gm.bays[bayI] : null;
            if (st == CarAgent.State.ToBay || st == CarAgent.State.InBay) { car.bay = bay; if (bay) bay.car = car; }
            else foreach (var b in gm.bays) if (b.car == car) b.car = null;
            foreach (var b in gm.bays) if (b.exiting == car && b.index != exit) b.exiting = null;
            if (exit >= 0 && exit < gm.bays.Length) gm.bays[exit].exiting = car;
            bool queued = st == CarAgent.State.Arriving || st == CarAgent.State.Queued || st == CarAgent.State.Advancing;
            if (queued && !gm.queue.Contains(car)) gm.queue.Add(car);
            if (!queued) gm.queue.Remove(car);
            gm.queue.Sort((a, b) => a.spot.CompareTo(b.spot));
            // yolda giden araç kendi yolunu bitirsin; duran ya da çok geride kalan araç yerine konur
            if (!car.Moving || (car.transform.position - pos).sqrMagnitude > 9f) { car.StopPath(); car.transform.position = pos; car.transform.rotation = Quaternion.Euler(0, yaw, 0); }
            if (st == CarAgent.State.InBay && prev != CarAgent.State.InBay)
            {
                car.wash.Measure();
                Musteriler.Arrive(car);
                if (Defs.Services[car.service].interior && !car.GetComponentInChildren<InteriorSpot>()) InteriorSpot.CreateFor(car);
            }
        }

        void RemoveCarLocal(CarAgent car)
        {
            var gm = GM;
            gm.cars.Remove(car); gm.queue.Remove(car);
            foreach (var b in gm.bays) { if (b.car == car) b.car = null; if (b.exiting == car) b.exiting = null; }
            Musteriler.Remove(car);
            Destroy(car.gameObject);
        }

        // ---------- kurucu: kare sonu ----------
        void HostFlush()
        {
            var gm = GM;
            // yeni araçlar
            foreach (var c in gm.cars)
            {
                if (!c) continue;
                ushort id = CarId(c);
                if (announced.Contains(id)) continue;
                announced.Add(id);
                var p = new Pack(M.CarSpawn); WriteSpec(p, c);
                SendEv(p, ulong.MaxValue, ulong.MaxValue);
                sent[id] = (c.state, c.bay ? c.bay.index : -1, c.spot, ExitBay(c));
            }
            // sıradaki olaylar
            foreach (var e in outbox) SendEv(e.p, e.to, e.except);
            outbox.Clear();
            // araç durumları
            foreach (var c in gm.cars)
            {
                if (!c || c.netId == 0) continue;
                var now = (c.state, c.bay ? c.bay.index : -1, c.spot, ExitBay(c));
                if (sent.TryGetValue(c.netId, out var was) && was.Equals(now)) continue;
                sent[c.netId] = now;
                var p = new Pack(M.CarState); p.W.Write(c.netId); WriteDyn(p, c);
                SendEv(p, ulong.MaxValue, ulong.MaxValue);
            }
            // giden araçlar
            List<ushort> gone = null;
            foreach (var kv in cars) if (!kv.Value || !gm.cars.Contains(kv.Value)) (gone ??= new List<ushort>()).Add(kv.Key);
            if (gone != null) foreach (var id in gone)
            {
                cars.Remove(id); sent.Remove(id); announced.Remove(id);
                var p = new Pack(M.CarGone); p.W.Write(id); SendEv(p, ulong.MaxValue, ulong.MaxValue);
            }
            // yıkama işlemleri: herkese, işlemi yapan hariç
            if (opIndex.Count > 0)
            {
                var buf = opStream.GetBuffer();
                foreach (var id in Ready)
                {
                    int n = 0; foreach (var o in opIndex) if (o.src != id) n++;
                    if (n == 0) continue;
                    var p = new Pack(M.Wash); p.W.Write(n);
                    foreach (var o in opIndex) if (o.src != id) p.W.Write(buf, o.off, o.len);
                    Net.SendTo(id, p);
                }
                opIndex.Clear(); opStream.SetLength(0);
            }
            // yeni katılanlara dükkânın tamamı
            if (pendingWelcome.Count > 0)
            {
                foreach (var id in pendingWelcome)
                {
                    var p = new Pack(M.Welcome); WriteWelcome(p, id);
                    Net.SendTo(id, p);
                    Ready.Add(id);
                    Debug.Log($"[AG] Dükkân durumu gönderildi: {p.Length / 1024} KB");
                }
                pendingWelcome.Clear();
            }
        }

        static void SendEv(Pack p, ulong to, ulong except)
        {
            if (to != ulong.MaxValue) { if (Ready.Contains(to)) Net.SendTo(to, p); }
            else Net.SendAll(p, true, except);
        }

        void WriteWelcome(Pack p, ulong id)
        {
            var gm = GM;
            p.W.Write(id);
            p.W.Write(Net.Players.Count);
            foreach (var q in Net.Players.Values) WritePlayer(p, q);
            WriteState(p);
            // araçlar ve kir ızgaraları
            int n = 0; foreach (var c in gm.cars) if (c) n++;
            p.W.Write(n);
            foreach (var c in gm.cars)
            {
                if (!c) continue;
                CarId(c);
                WriteSpec(p, c);
                var rest = c.RemainingPath(out float spd);
                p.W.Write((byte)rest.Count); foreach (var v in rest) p.V(v); p.W.Write(spd);
                for (int i = 0; i < 3; i++) p.W.Write(c.interiorProgress[i]);
                bool snap = c.wash && c.wash.Touched;
                p.W.Write(snap);
                if (snap) p.Bytes(c.wash.Snapshot());
            }
            // koliler
            var list = new List<SupplyBox>();
            foreach (var b in gm.boxes) if (b) list.Add(b);
            foreach (var q in Net.Players.Values) if (q.avatar && q.avatar.carried) list.Add(q.avatar.carried);
            var pc = PlayerController.I; if (pc && pc.carried) list.Add(pc.carried);
            p.W.Write(list.Count);
            foreach (var b in list)
            {
                if (b.netId == 0) { b.netId = NewId(); boxes[b.netId] = b; }
                ulong who = pc && pc.carried == b ? Net.LocalId : ulong.MaxValue;
                foreach (var q in Net.Players.Values) if (q.avatar && q.avatar.carried == b) who = q.id;
                p.W.Write(b.netId); p.W.Write((byte)b.type); p.V(b.transform.position); p.W.Write(b.transform.eulerAngles.y); p.W.Write(who);
            }
        }

        void ReadWelcome(BinaryReader r)
        {
            var gm = GM;
            ulong me = r.ReadUInt64();
            int np = r.ReadInt32();
            Net.Players.Clear();
            for (int i = 0; i < np; i++) { var q = ReadPlayer(r); Net.Players[q.id] = q; }
            var local = OrtakGiris.Look();
            Net.Players[me] = new NetPlayer { id = me, name = local.name, skin = local.skin, glove = local.glove, outfit = local.outfit };
            gm.EnterGuest();
            ReadState(r);
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++)
            {
                var car = ReadSpawn(r);
                int k = r.ReadByte(); var pts = new List<Vector3>(); for (int j = 0; j < k; j++) pts.Add(r.V()); float spd = r.ReadSingle();
                for (int j = 0; j < 3; j++) car.interiorProgress[j] = r.ReadSingle();
                if (r.ReadBoolean()) car.wash.Restore(r.Bytes());
                if (pts.Count > 0 && spd > 0) car.SetPath(pts, spd, null);
            }
            int nb = r.ReadInt32();
            for (int i = 0; i < nb; i++)
            {
                ushort id = r.ReadUInt16(); int type = r.ReadByte(); var pos = r.V(); float yaw = r.ReadSingle(); ulong who = r.ReadUInt64();
                var b = gm.MakeBox(type, pos, yaw); b.netId = id; boxes[id] = b;
                if (who != ulong.MaxValue) CarryLocal(b, who); else gm.boxes.Add(b);
            }
            foreach (var q in Net.Players.Values) if (q.id != me) q.avatar = OrtakOyuncu.Create(q);
            Welcomed = true;
            UIManager.I?.StartGuest();
            string host = Net.Players.TryGetValue(Net.HostId, out var h) ? h.name : "Kurucu";
            UIManager.I?.Toast($"{host} ustanın dükkânı {gm.save.shopName}: hoş geldin {local.name}! Kasa, araçlar ve malzeme ortak. Boş bölmedeki araca geç ya da {host} ile aynı araçta çalış.", true);
            Debug.Log($"[AG] Dükkâna katıldım: {gm.save.shopName}, {n} araç, {nb} koli, {Net.Players.Count} kişi");
        }

        void CarryLocal(SupplyBox b, ulong who)
        {
            var gm = GM;
            gm.boxes.Remove(b);
            foreach (var c in b.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (var q in Net.Players.Values) if (q.avatar && q.avatar.carried == b) q.avatar.carried = null;
            if (who == Net.LocalId) { var pc = PlayerController.I; if (pc.carried && pc.carried != b) pc.Drop(); pc.Carry(b); }
            else if (Net.Players.TryGetValue(who, out var q) && q.avatar) q.avatar.carried = b;
        }

        static void PlaceBox(SupplyBox b, Vector3 pos, float yaw)
        {
            b.transform.position = new Vector3(pos.x, 0.2f, pos.z);
            b.transform.rotation = Quaternion.Euler(0, yaw, 0);
            foreach (var c in b.GetComponentsInChildren<Collider>()) c.enabled = true;
            if (!GameManager.I.boxes.Contains(b)) GameManager.I.boxes.Add(b);
        }

        // ---------- katılan: bağlantı koptu ----------
        bool lost;
        public void ClientLost() { lost = true; }

        // ---------- döngü ----------
        void Update()
        {
            if (lost)
            {
                lost = false;
                bool wasIn = Welcomed;
                Net.Leave();
                if (wasIn) UIManager.I?.ToMenu();
                else UIManager.I?.CoopFailed();
            }
        }

        void LateUpdate()
        {
            if (!Net.Active) return;
            var gm = GM; if (!gm) return;
            float t = Time.unscaledTime;
            if (Net.IsHost)
            {
                if (t >= stateT)
                {
                    stateT = t + 0.5f;
                    if (Ready.Count > 0)
                    {
                        string j = SaveJson() + JsonUtility.ToJson(gm.day) + gm.dayEnded + (gm.endNote ?? "");
                        if (j != lastStateJson) { lastStateJson = j; var p = new Pack(M.State); WriteState(p); Post(p); }
                    }
                }
                Arbitrate();
                HostFlush();
                if (Ready.Count > 0)
                {
                    if (t >= liveT) { liveT = t + 0.2f; SendLive(); }
                    if (t >= avatarT) { avatarT = t + 0.05f; var p = new Pack(M.Avatar); p.W.Write(Net.LocalId); OrtakOyuncu.WriteLocal(p); Net.SendAll(p, false); }
                    if (t >= apprT && Apprentice.I) { apprT = t + 0.066f; var p = new Pack(M.Appr); Apprentice.I.WriteNet(p); Net.SendAll(p, false); }
                }
            }
            else if (Welcomed)
            {
                if (opIndex.Count > 0)
                {
                    var buf = opStream.GetBuffer();
                    var p = new Pack(M.WashUp); p.W.Write(opIndex.Count);
                    foreach (var o in opIndex) p.W.Write(buf, o.off, o.len);
                    Net.SendHost(p);
                    opIndex.Clear(); opStream.SetLength(0);
                }
                if (t >= avatarT) { avatarT = t + 0.05f; var p = new Pack(M.Avatar); p.W.Write(Net.LocalId); OrtakOyuncu.WriteLocal(p); Net.SendHost(p, false); }
                if (t >= useT)
                {
                    useT = t + 0.25f;
                    if (pendingStock[0] + pendingStock[1] + pendingStock[2] + pendingUtility > 0)
                    {
                        var p = new Pack(M.Use); for (int k = 0; k < 3; k++) p.W.Write(pendingStock[k]); p.W.Write(pendingUtility);
                        Net.SendHost(p);
                        for (int k = 0; k < 3; k++) pendingStock[k] = 0; pendingUtility = 0;
                    }
                }
            }
        }

        // ---------- tabanca kimde: kurucu karar verir ----------
        readonly ulong[] holder = { ulong.MaxValue, ulong.MaxValue, ulong.MaxValue, ulong.MaxValue };
        readonly Dictionary<ulong, float> releaseT = new Dictionary<ulong, float>();
        void Arbitrate()
        {
            var gm = GM; var tc = ToolController.I;
            for (int b = 0; b < gm.bays.Length && b < holder.Length; b++)
            {
                var bay = gm.bays[b];
                bool Claims(ulong id) => id == Net.LocalId ? tc && tc.HoseBay == bay : Net.Players.TryGetValue(id, out var q) && q.avatar && q.avatar.HoseBay == bay;
                if (holder[b] != ulong.MaxValue && !Claims(holder[b])) holder[b] = ulong.MaxValue;
                if (holder[b] == ulong.MaxValue)
                {
                    if (Claims(Net.LocalId)) holder[b] = Net.LocalId;
                    else foreach (var q in Net.Players.Values) if (q.id != Net.LocalId && Claims(q.id)) { holder[b] = q.id; break; }
                }
                foreach (var q in Net.Players.Values)
                {
                    if (q.id == holder[b] || !Claims(q.id)) continue;
                    if (q.id == Net.LocalId) { tc.ForceRelease(Net.Players.TryGetValue(holder[b], out var h) ? h.name : null); continue; }
                    if (releaseT.TryGetValue(q.id, out float rt) && Time.time < rt) continue;
                    releaseT[q.id] = Time.time + 0.6f;
                    var p = new Pack(M.GunRelease); p.W.Write((byte)b); p.S(Net.Players.TryGetValue(holder[b], out var hh) ? hh.name : "");
                    Post(p, q.id);
                }
            }
        }

        // ---------- gelen iletiler ----------
        byte[] current;
        public void Receive(ulong from, byte[] data)
        {
            current = data;
            var r = new BinaryReader(new MemoryStream(data));
            var m = (M)r.ReadByte();
            try
            {
                if (Net.IsHost) HostReceive(from, m, r);
                else ClientReceive(m, r);
            }
            catch (System.Exception e) { Debug.LogError($"[AG] {m} iletisi işlenemedi: {e}"); }
        }

        void HostReceive(ulong from, M m, BinaryReader r)
        {
            var gm = GM;
            if (!Net.Players.TryGetValue(from, out var who)) return;
            switch (m)
            {
                case M.WashUp: ApplyOps(r, from); break;
                case M.Avatar:
                {
                    r.ReadUInt64();
                    if (who.avatar) who.avatar.Read(r);
                    // diğer katılanlara aynen aktar
                    var p = new Pack(M.Avatar); p.W.Write(from); p.W.Write(current, 9, current.Length - 9); Net.SendAll(p, false, from);
                    break;
                }
                case M.Req: HostRequest(who, (R)r.ReadByte(), r.ReadInt32(), r.ReadInt32()); break;
                case M.Interior:
                {
                    var c = Car(r.ReadUInt16()); int task = r.ReadByte(); float v = r.ReadSingle();
                    if (c && task < 3 && c.state == CarAgent.State.InBay) { c.interiorProgress[task] = Mathf.Min(Defs.InteriorTasks[task].seconds, Mathf.Max(c.interiorProgress[task], v)); c.lastTouch = Time.time; }
                    break;
                }
                case M.Use:
                {
                    for (int k = 0; k < 3; k++) gm.save.stock[k] = Mathf.Max(0, gm.save.stock[k] - Mathf.Clamp(r.ReadSingle(), 0, 5));
                    gm.day.utility += Mathf.Clamp(r.ReadSingle(), 0, 50);
                    break;
                }
                case M.BoxDrop:
                {
                    var b = Box(r.ReadUInt16()); var pos = r.V(); float yaw = r.ReadSingle();
                    if (!b || !who.avatar || who.avatar.carried != b) break;
                    who.avatar.carried = null;
                    PlaceBox(b, pos, yaw);
                    BoxDropped(b, from);
                    break;
                }
            }
        }

        void HostRequest(NetPlayer who, R req, int a, int b)
        {
            var gm = GM;
            Debug.Log($"[AG] {who.name} isteği: {req} {a} {b}");
            switch (req)
            {
                case R.ToggleOpen: gm.ToggleOpen(); break;
                case R.Order: if (a >= 0 && a < Defs.Supplies.Length && !gm.Order(a)) Toast("Kasada yeterli para yok.", false); break;
                case R.Upgrade: if (a >= 0 && a < Defs.Upgrades.Length) gm.BuyUpgrade(a); break;
                case R.Price: if (a >= 0 && a < Defs.Services.Length) gm.ChangePrice(a, Mathf.Clamp(b, -100, 100)); break;
                case R.Apprentice: gm.SetApprentice(a != 0); break;
                case R.EndDay: if (gm.CanEndDay && !gm.dayEnded) gm.EndDay(); break;
                case R.NextDay: gm.NextDay(); break;
                case R.Contract: if (a >= 0 && a < Kariyer.Contracts.Length) Kariyer.Accept(a); break;
                case R.Deliver: if (a >= 0 && a < gm.bays.Length) gm.Deliver(gm.bays[a]); break;
                case R.BoxPick:
                {
                    var box = Box((ushort)a);
                    if (!box || !gm.boxes.Contains(box) || !who.avatar || who.avatar.carried) break;
                    gm.boxes.Remove(box);
                    foreach (var c in box.GetComponentsInChildren<Collider>()) c.enabled = false;
                    who.avatar.carried = box;
                    BoxCarried(box, who.id);
                    break;
                }
                case R.BoxShelf:
                {
                    var box = Box((ushort)a);
                    if (!box || !who.avatar || who.avatar.carried != box) break;
                    who.avatar.carried = null;
                    gm.shelf.Stock(box);
                    break;
                }
            }
        }

        void ClientReceive(M m, BinaryReader r)
        {
            var gm = GM;
            if (m == M.Welcome) { ReadWelcome(r); return; }
            if (!Welcomed) return;
            switch (m)
            {
                case M.PlayerJoin:
                {
                    var q = ReadPlayer(r);
                    if (q.id == Net.LocalId) break;
                    if (Net.Players.TryGetValue(q.id, out var old) && old.avatar) Destroy(old.avatar.gameObject);
                    q.avatar = OrtakOyuncu.Create(q); Net.Players[q.id] = q;
                    break;
                }
                case M.PlayerLeave:
                {
                    ulong id = r.ReadUInt64();
                    if (Net.Players.TryGetValue(id, out var q)) { if (q.avatar) { if (q.avatar.carried) PlaceBox(q.avatar.carried, q.avatar.transform.position, 0); Destroy(q.avatar.gameObject); } Net.Players.Remove(id); }
                    break;
                }
                case M.State: ReadState(r); break;
                case M.Live: ReadLive(r); break;
                case M.CarSpawn: ReadSpawn(r); break;
                case M.CarPath:
                {
                    var c = Car(r.ReadUInt16()); int k = r.ReadByte(); var pts = new List<Vector3>(); for (int i = 0; i < k; i++) pts.Add(r.V()); float spd = r.ReadSingle();
                    if (!c) break;
                    // araç bölmeden çıkıyorsa sürücü bindi
                    if (c.state == CarAgent.State.Leaving) Musteriler.Remove(c);
                    c.SetPath(pts, spd, null);
                    break;
                }
                case M.CarState: { var c = Car(r.ReadUInt16()); if (c) ReadDyn(r, c, false); break; }
                case M.CarGone: { ushort id = r.ReadUInt16(); var c = Car(id); cars.Remove(id); if (c) RemoveCarLocal(c); break; }
                case M.Wash: ApplyOps(r, Net.HostId); break;
                case M.Avatar:
                {
                    ulong id = r.ReadUInt64();
                    if (id != Net.LocalId && Net.Players.TryGetValue(id, out var q) && q.avatar) q.avatar.Read(r);
                    break;
                }
                case M.Toast: UIManager.I?.Toast(r.ReadString(), r.ReadBoolean()); break;
                case M.Hint: { string k = r.ReadString(), t = r.ReadString(); float cd = r.ReadSingle(); bool info = r.ReadBoolean(); UIManager.I?.Hint(k, t, cd, info); break; }
                case M.Result:
                {
                    var c = Car(r.ReadUInt16());
                    var res = new GameManager.Result { stars = r.ReadByte(), pay = r.ReadInt32(), tip = r.ReadInt32(), comment = r.ReadString(), late = r.ReadBoolean() };
                    res.m.clean = r.ReadSingle(); res.m.scratch = r.ReadSingle(); res.m.spots = r.ReadSingle(); res.m.stains = r.ReadSingle();
                    if (c) { AudioFx.Play("chime"); UIManager.I?.ShowResult(c, res); Musteriler.Collect(c, () => { }); }
                    break;
                }
                case M.LevelUp:
                {
                    int lv = r.ReadInt32(), n = r.ReadInt32(); var list = new List<string>(); for (int i = 0; i < n; i++) list.Add(r.ReadString());
                    UIManager.I?.ShowLevelUp(lv, list);
                    break;
                }
                case M.DayEnd: ReadState(r); UIManager.I?.ShowDaySummary(); break;
                case M.NextDay: ReadState(r); UIManager.I?.HideDaySummary(); ToolController.I?.Holster(true); break;
                case M.BoxSpawn:
                {
                    ushort id = r.ReadUInt16(); int type = r.ReadByte(); var pos = r.V(); float yaw = r.ReadSingle();
                    if (Box(id)) break;
                    var b = gm.MakeBox(type, pos, yaw); b.netId = id; boxes[id] = b; gm.boxes.Add(b);
                    AudioFx.Play("thud");
                    break;
                }
                case M.BoxCarry: { var b = Box(r.ReadUInt16()); ulong who = r.ReadUInt64(); if (b) CarryLocal(b, who); break; }
                case M.BoxDrop:
                {
                    var b = Box(r.ReadUInt16()); var pos = r.V(); float yaw = r.ReadSingle();
                    if (!b) break;
                    foreach (var q in Net.Players.Values) if (q.avatar && q.avatar.carried == b) q.avatar.carried = null;
                    if (PlayerController.I.carried == b) PlayerController.I.carried = null;
                    PlaceBox(b, pos, yaw);
                    break;
                }
                case M.BoxGone:
                {
                    ushort id = r.ReadUInt16(); var b = Box(id); boxes.Remove(id);
                    if (!b) break;
                    foreach (var q in Net.Players.Values) if (q.avatar && q.avatar.carried == b) q.avatar.carried = null;
                    if (PlayerController.I.carried == b) PlayerController.I.carried = null;
                    gm.boxes.Remove(b);
                    Destroy(b.gameObject);
                    if (gm.shelf) gm.shelf.Refresh();
                    break;
                }
                case M.GunRelease: { r.ReadByte(); string by = r.ReadString(); ToolController.I?.ForceRelease(by); break; }
                case M.Appr: if (Apprentice.I) Apprentice.I.ReadNet(r); break;
            }
        }
    }

}
