using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    [DefaultExecutionOrder(-200)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager I;

        [Header("Sahne")]
        public Bay[] bays;
        public SupplyShelf shelf;
        public OpenSign sign;
        public Transform deliveryArea;
        public Light sun;
        public GameObject billboard;
        public Material skybox;

        [Header("Durum")]
        public SaveData save = new SaveData();
        public float clock = 7.5f * 60f;
        public bool open, started;
        /// Gün sonu raporu çıktı, yeni gün bekleniyor (ortak oyunda iki kişi aynı anda bitirmesin)
        public bool dayEnded;
        public DayStats day = new DayStats();

        public readonly List<CarAgent> cars = new List<CarAgent>();
        public readonly List<CarAgent> queue = new List<CarAgent>();
        public readonly List<CarAgent> traffic = new List<CarAgent>();
        public readonly List<SupplyBox> boxes = new List<SupplyBox>();
        public readonly List<(int type, float t)> pending = new List<(int, float)>();

        float spawnT = 6f, trafficT = 2f, screenT, simT;
        public const float MinutesPerSecond = 1f / 0.6f;

        void Awake()
        {
            I = this;
            Normalize();
        }

        void Start()
        {
            if (skybox) { skybox = new Material(skybox); RenderSettings.skybox = skybox; }
            DynamicGI.UpdateEnvironment();
            var fl = GameObject.Find("IcZemin");
            if (fl) { floorRend = fl.GetComponent<Renderer>(); floorBase = floorRend.sharedMaterial.GetColor("_BaseColor"); floorMpb = new MaterialPropertyBlock(); }
            ApplyUpgrades();
            if (shelf) shelf.Refresh();
            if (sign) sign.Refresh();
            AudioFx.Warm();
            Text3DMaterials.FixScene();
            BuildRain();
            gameObject.AddComponent<Ambience>();
            UpdateSun();
            Apprentice.Ensure(save.apprentice);
        }

        // ---------- yağmur ----------
        ParticleSystem rain; AudioSource rainA;
        void BuildRain()
        {
            var go = new GameObject("Yagmur");
            rain = go.AddComponent<ParticleSystem>();
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = rain.main; main.startLifetime = 1.6f; main.startSpeed = 0; main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.02f);
            main.gravityModifier = 1.4f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 6000; main.startColor = new Color(0.8f, 0.85f, 0.9f, 0.45f); main.playOnAwake = false;
            var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(36, 0.1f, 36);
            var vel = rain.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = 0.6f; vel.y = -9f; vel.z = 0.3f;
            var col = rain.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.lifetimeLoss = 1f; col.quality = ParticleSystemCollisionQuality.Low;
            var em = rain.emission; em.rateOverTime = 0;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = GameAssets.I.waterParticle; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 2f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rain.Play();
            rainA = AudioFx.Loop(go, AudioFx.Rain, 0, 0);
            rainLP = rainA.gameObject.AddComponent<AudioLowPassFilter>(); rainLP.cutoffFrequency = 22000;
        }
        void UpdateRain()
        {
            if (!rain) return;
            bool on = Weather.rain && started;
            var em = rain.emission; em.rateOverTime = on ? 3500 : 0;
            var p = PlayerController.I ? PlayerController.I.transform.position : Vector3.zero;
            rain.transform.position = new Vector3(p.x, 14f, p.z);
            bool inside = Mathf.Abs(p.x) < 12 && Mathf.Abs(p.z) < 8;
            // içerideyken yağmur çatıya vurur: boğuk ve kalın
            if (rainA) rainA.volume = Mathf.MoveTowards(rainA.volume, on ? (inside ? 0.22f : 0.32f) * GameSettings.Ambient : 0, Time.deltaTime);
            if (rainLP) rainLP.cutoffFrequency = Mathf.MoveTowards(rainLP.cutoffFrequency, inside ? 1100f : 22000f, Time.deltaTime * 30000f);
        }
        AudioLowPassFilter rainLP;

        public float Upg(int id) => Defs.Upgrades[id].values[save.upg[id]];
        /// Sözleşmeli araçların gelme aralığı
        public float contractT;

        /// Açık olan kayıt yuvası (0-2). Menüden yuva seçilene kadar -1.
        public int slot = -1;

        /// Seçilen yuvayı yükler ve sahneyi ona göre kurar.
        public void LoadSlot(int s)
        {
            slot = s;
            save = SaveSlots.Read(s);
            Normalize();
            ApplyUpgrades();
            if (shelf) shelf.Refresh();
            Apprentice.Ensure(save.apprentice);
            UpdateSun();
        }

        /// Ortak oyunda katılan: kurucudan gelen kaydı tamamlar
        public void NormalizeGuest() => Normalize();

        void Normalize()
        {
            if (save == null) save = new SaveData();
            if (save.stock == null || save.stock.Length < 3) save.stock = new[] { 5f, 2.5f, 0.6f };
            if (save.upg == null) save.upg = new int[Defs.Upgrades.Length];
            if (save.upg.Length < Defs.Upgrades.Length) { var u = new int[Defs.Upgrades.Length]; save.upg.CopyTo(u, 0); save.upg = u; }
            if (save.prices == null) save.prices = new int[0];
            if (save.prices.Length < Defs.Services.Length)
            {
                var p = new int[Defs.Services.Length];
                for (int i = 0; i < p.Length; i++) p[i] = i < save.prices.Length ? save.prices[i] : Defs.Services[i].basePrice;
                save.prices = p;
            }
            if (save.reviews == null) save.reviews = new List<Review>();
            if (save.regulars == null) save.regulars = new List<Regular>();
            save.weather = Mathf.Clamp(save.weather, 0, Defs.Weathers.Length - 1);
            save.weatherTomorrow = Mathf.Clamp(save.weatherTomorrow, 0, Defs.Weathers.Length - 1);
            // eski kayıtlarda dükkân adı yok: varsayılan kimlik
            if (string.IsNullOrWhiteSpace(save.shopName)) { save.shopName = Kimlik.DefaultShop; save.skin = Kimlik.DefaultSkin; save.glove = 0; save.outfit = 0; }
            if (string.IsNullOrWhiteSpace(save.playerName)) save.playerName = Kimlik.DefaultPlayer;
            save.skin = Mathf.Clamp(save.skin, 0, Kimlik.Skins.Length - 1);
            save.glove = Mathf.Clamp(save.glove, 0, Kimlik.Gloves.Length - 1);
            save.outfit = Mathf.Clamp(save.outfit, 0, Kimlik.Outfits.Length - 1);
            // ilerleme: eski kayıtlarda seviye yok, yıkanan araç sayısından hesaplanır
            if (save.goals == null) save.goals = new List<Goal>();
            if (save.level < 1) save.level = 1;
            if (!save.kariyerInit)
            {
                save.kariyerInit = true;
                int total = save.served * 30; save.level = 1;
                while (total >= Kariyer.Need(save.level)) { total -= Kariyer.Need(save.level); save.level++; }
                save.xp = total;
            }
            if (save.contract >= Kariyer.Contracts.Length) save.contract = -1;
        }

        public WeatherDef Weather => Defs.Weathers[save.weather];
        static int RollWeather() { float r = Random.value; return r < 0.45f ? 0 : r < 0.8f ? 1 : 2; }
        public void Save() { if (slot >= 0) SaveSlots.Write(slot, save); }
        public void NewGame(int s = -1)
        {
            if (s >= 0) slot = s; else if (slot < 0) slot = 0;
            save = new SaveData(); Normalize(); Save(); ApplyUpgrades(); shelf.Refresh(); Apprentice.Ensure(false); UpdateSun();
        }
        void OnApplicationQuit() { if (started) Save(); }

        public void Begin()
        {
            started = true; dayEnded = false;
            clock = 7.5f * 60f; open = false;
            ToolController.I?.Holster(true);
            sign.Refresh();
            Kimlik.Apply(save);
            if (save.goalDay != save.day || save.goals.Count == 0) Kariyer.NewGoals();
            UIManager.I.Toast(save.day == 1 && save.served == 0
                ? $"Hoş geldin {save.playerName}! {save.shopName} bugün ilk kez açılıyor. Ön kapının yanındaki tabelaya gidip E ile dükkânı aç."
                : $"Günaydın {save.playerName}. {save.shopName}, gün {save.day}. Hazır olunca tabeladan dükkânı aç.", true);
        }

        // ---------- ortak oyun: katılan ----------
        /// Kurucunun dükkânına girmeden önce: kendi kaydı kapanır, sahnedeki araçlar temizlenir
        public void EnterGuest()
        {
            slot = -1; started = false; dayEnded = false;
            foreach (var c in cars) if (c) Destroy(c.gameObject);
            cars.Clear(); queue.Clear(); pending.Clear();
            foreach (var b in boxes) if (b) Destroy(b.gameObject);
            boxes.Clear();
            foreach (var b in bays) { b.car = null; b.exiting = null; }
            Musteriler.Clear();
        }

        /// Kurucunun dükkânında oyun başlar (gün, saat ve kasa kurucudan gelir)
        public void BeginGuest()
        {
            started = true;
            ToolController.I?.Holster(true);
            if (sign) sign.Refresh();
            Kimlik.ApplyWorld(save.shopName);
            UIManager.I?.SetBrand(save.shopName);
            var me = OrtakGiris.Look();
            ToolController.I?.ApplyLook(me.skin, me.glove, me.outfit);
            ApplyUpgrades();
            if (shelf) shelf.Refresh();
            Apprentice.Ensure(save.apprentice);
            UpdateSun();
            // aynı yerde doğmasınlar
            var pc = PlayerController.I;
            if (pc) pc.Teleport(pc.transform.position + new Vector3(0, 0, -0.9f * (1 + (int)(Net.LocalId % 3))), pc.transform.eulerAngles.y);
        }

        /// Katılanın karesi: saat ve süreler kurucunun iletileri arasında akar, yıkama ve müşteriler kurucudan gelir
        void GuestUpdate(float dt)
        {
            bool flows = open || cars.Count > 0;
            if (flows && clock < 22 * 60) clock += dt * MinutesPerSecond;
            foreach (var c in cars)
            {
                if (!c) continue;
                if (c.state == CarAgent.State.InBay) c.timeLeft -= dt;
                else if (queue.Contains(c)) c.patience -= dt;
            }
            trafficT -= dt;
            if (trafficT <= 0) { SpawnTraffic(); trafficT = Random.Range(7f, 16f); }
            screenT -= dt;
            if (screenT <= 0)
            {
                screenT = 0.4f;
                foreach (var b in bays) { if (b.car && b.car.state == CarAgent.State.InBay) b.car.wash.Measure(); b.terminal.Refresh(); }
                UpdateSun();
            }
        }

        /// Bölme zemininin ıslaklığı: yıkama yaptıkça artar, zamanla kurur.
        public float floorWet = 0.25f;
        Renderer floorRend; MaterialPropertyBlock floorMpb; Color floorBase;
        int envT;

        void Update()
        {
            if (floorRend)
            {
                floorWet = Mathf.Max(0.15f, floorWet - Time.deltaTime * 0.002f);
                floorRend.GetPropertyBlock(floorMpb);
                floorMpb.SetFloat("_Smoothness", Mathf.Lerp(0.82f, 1.0f, floorWet));
                floorMpb.SetColor("_BaseColor", floorBase * Mathf.Lerp(1f, 0.72f, floorWet));
                floorRend.SetPropertyBlock(floorMpb);
            }
            UpdateRain();
            if (!started) return;
            float dt = Time.deltaTime;
            if (Net.IsClient) { GuestUpdate(dt); return; }
            // ortak oyunda biri panel açınca dükkân durmaz
            bool modal = UIManager.I && UIManager.I.ModalOpen && !Net.Active;

            if (!modal)
            {
                bool flows = open || cars.Count > 0;
                if (flows && clock < 22 * 60) clock += dt * MinutesPerSecond;
                if (open && clock >= 20 * 60)
                {
                    open = false; sign.Refresh();
                    NetSync.Toast("Saat 20:00, dükkân kapandı. İçerideki araçları bitir, sonra günü bilgisayardan kapat.", true);
                }
                if (open)
                {
                    spawnT -= dt;
                    if (spawnT <= 0)
                    {
                        if (queue.Count < 3 && clock < 19.5f * 60) SpawnCustomer();
                        spawnT = Mathf.Clamp(-Mathf.Log(1 - Random.value * 0.999f) / SpawnRate(), 18f, 150f);
                    }
                    // sözleşmeli araçlar gün içinde aralıklarla gelir
                    if (save.contract >= 0 && save.contractLeft > 0)
                    {
                        contractT -= dt;
                        if (contractT <= 0 && queue.Count < 3 && clock < 19.5f * 60)
                        {
                            SpawnCustomer(save.contract); save.contractLeft--;
                            contractT = Random.Range(40f, 75f);
                        }
                    }
                }
                UpdateQueue(dt);
            }

            trafficT -= dt;
            if (trafficT <= 0) { SpawnTraffic(); trafficT = Random.Range(7f, 16f); }

            // siparişler
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var (type, t) = pending[i];
                t -= dt;
                if (t <= 0) { pending.RemoveAt(i); DeliverBox(type); }
                else pending[i] = (type, t);
            }

            // bölmedeki araçların simülasyonu
            simT += dt;
            if (simT >= 0.1f)
            {
                foreach (var b in bays)
                {
                    var c = b.car;
                    if (!c || c.state != CarAgent.State.InBay) continue;
                    if (!modal) c.timeLeft -= simT;
                    float gain = c.wash.Simulate(simT, 0.45f * Upg(Defs.UpFilter), Weather.evap);
                    if (gain > 4f) NetSync.Hint("spots", "Su kendi kendine kuruyor ve kireç lekesi bırakıyor. Havluyla kurula.", 14);
                    if (c.wash.AverageLoosenUnderFoam() > 0.8f) NetSync.Hint("dwell", "Köpük kiri çözdü. Şimdi eldivenle ov ya da durula.", 40, true);
                    if (c.timeLeft < 0) NetSync.Hint("late" + b.index, $"{c.customer} bekliyor. Süre doldu, ücretten kesinti olacak.", 60);
                }
                simT = 0;
            }

            screenT -= dt;
            if (screenT <= 0)
            {
                screenT = 0.4f;
                foreach (var b in bays) { if (b.car && b.car.state == CarAgent.State.InBay) b.car.wash.Measure(); b.terminal.Refresh(); }
                UpdateSun();
            }
        }

        // ---------- müşteriler ----------
        float SpawnRate()
        {
            float pf = 0;
            int ns = Defs.Services.Length;
            int nOpen = 0;
            for (int k = 0; k < ns; k++) if (Kariyer.ServiceOpen(k)) { pf += Mathf.Clamp(1.7f - 0.7f * save.prices[k] / Defs.Services[k].basePrice, 0.25f, 1.35f); nOpen++; }
            pf /= Mathf.Max(1, nOpen);
            return (1f / 62f) * (0.45f + save.rep / 5f * 0.75f) * pf * Upg(Defs.UpAd) * (save.upg[Defs.UpBay2] > 0 ? 1.55f : 1f) * Weather.spawn;
        }

        public void DebugSpawn(int forceService = -1, int forcePreset = -1) { forcedService = forceService; forcedPreset = forcePreset; SpawnCustomer(); forcedService = forcedPreset = -1; }
        int forcedService = -1, forcedPreset = -1;

        void SpawnCustomer(int contractId = -1)
        {
            // yağmurlu günde ve sonrasında araçlar çamurlu gelir
            var preset = save.weather == 2 && Random.value < 0.6f ? Defs.Presets[0] : Defs.Pick(Defs.Presets);
            if (forcedPreset >= 0) preset = Defs.Presets[forcedPreset];
            var con = contractId >= 0 ? Kariyer.Contracts[contractId] : null;
            if (con != null) preset = Defs.Presets[Random.value < 0.5f ? 1 : 3];
            // sadık müşteri: daha önce memnun kalmış biri geri gelir
            Regular reg = null;
            if (con == null && save.regulars.Count > 0 && Random.value < 0.3f)
            {
                var happy = save.regulars.FindAll(x => x.lastStars >= 4);
                if (happy.Count > 0) reg = Defs.Pick(happy);
            }
            var car = con != null ? CarFactory.Create(preset, false, con.colorName != null ? con.color : (Color?)null, con.colorName, con.model)
                : reg != null ? CarFactory.Create(preset, false, new Color(reg.r, reg.g, reg.b), reg.colorName, reg.model) : CarFactory.Create(preset, false);
            Kariyer.ApplySize(car);
            int ns = Defs.Services.Length;
            float total = 0; var w = new float[ns];
            for (int k = 0; k < ns; k++) { w[k] = Kariyer.ServiceOpen(k) ? Defs.Services[k].weight * Mathf.Clamp(1.8f - (float)save.prices[k] / Defs.Services[k].basePrice, 0.15f, 1.5f) : 0f; total += w[k]; }
            float r = Random.value * total; int svc = 0;
            for (int k = 0; k < ns; k++) { if ((r -= w[k]) <= 0) { svc = k; break; } }
            if (forcedService >= 0) svc = forcedService;
            if (con != null) svc = con.service;
            car.customer = con != null ? $"{con.customer} {Defs.Pick(Defs.Names)}" : reg != null ? reg.name : Defs.Pick(Defs.Names);
            if (reg != null) { car.plate = reg.plate; car.regular = true; }
            car.service = svc; car.price = con != null ? con.price : Kariyer.PriceFor(svc, car);
            car.contract = contractId;
            if (con != null && con.roofSign) Kariyer.AddTaxiSign(car);
            car.quote = con != null ? con.quote : reg != null ? "Geçen sefer çok memnun kaldım, yine geldim." : Defs.Pick(preset.quotes);
            if (car.wash.HasStain(1) && Random.value < 0.6f) car.quote += " Kuşlar da üstüne bir güzel bırakmış.";
            else if (car.wash.HasStain(3) && Random.value < 0.6f) car.quote += " Ağacın altına park etmiştim, reçine damladı.";
            car.patience = car.patience0 = Random.Range(110f, 170f) * (reg != null ? 1.3f : 1f) * (con != null ? 1.6f : 1f);
            car.state = CarAgent.State.Arriving;
            cars.Add(car); queue.Add(car);
            car.spot = queue.Count - 1;
            var spot = Layout.QueueSpot(car.spot);
            car.transform.position = new Vector3(-60, 0, 30.6f);
            car.transform.rotation = Quaternion.LookRotation(Vector3.right);
            car.SetPath(new[] { new Vector3(-16, 0, 30.6f), new Vector3(-6.5f, 0, 29.8f), new Vector3(spot.x, 0, 26.2f), spot }, 7f, () =>
            {
                car.state = CarAgent.State.Queued;
                AudioFx.Play("bell");
                NetSync.Hint("arrive", con != null ? $"{con.name}: {car.customer} geldi ({Defs.Services[svc].name})." : $"{car.customer} geldi: {Defs.Services[svc].name} istiyor ({car.sizeName}, {Defs.TL(car.price)}).", 4, true);
            });
        }

        void SpawnTraffic()
        {
            var car = CarFactory.Create(null, true);
            car.state = CarAgent.State.Traffic;
            int dir = Random.value < 0.5f ? 1 : -1;
            float z = dir > 0 ? 32.4f : 29.6f;
            car.transform.position = new Vector3(-70 * dir, 0, z);
            car.transform.rotation = Quaternion.LookRotation(new Vector3(dir, 0, 0));
            traffic.Add(car);
            car.SetPath(new[] { new Vector3(0, 0, z), new Vector3(70 * dir, 0, z) }, Random.Range(9f, 13f), () => { traffic.Remove(car); Destroy(car.gameObject); });
        }

        void UpdateQueue(float dt)
        {
            foreach (var bay in bays)
            {
                if (!bay.Unlocked || bay.car) continue;
                if (bay.exiting && bay.exiting.transform.position.z > -9f) continue;
                if (queue.Count > 0 && queue[0].state == CarAgent.State.Queued && !queue[0].Moving) SendToBay(queue[0], bay);
            }
            for (int i = 0; i < queue.Count; i++)
            {
                var car = queue[i];
                if (car.state == CarAgent.State.Queued && !car.Moving && car.spot != i)
                {
                    car.spot = i; car.state = CarAgent.State.Advancing;
                    var p = car.transform.position; var s = Layout.QueueSpot(i);
                    car.SetPath(new[] { new Vector3(s.x, 0, (p.z + s.z) / 2), s }, 3f, () => car.state = CarAgent.State.Queued);
                }
            }
            for (int i = queue.Count - 1; i >= 0; i--)
            {
                var car = queue[i];
                car.patience -= dt;
                if (car.patience <= 0) LeaveQueue(car, true);
            }
        }

        void LeaveQueue(CarAgent car, bool angry)
        {
            queue.Remove(car);
            car.state = CarAgent.State.Leaving;
            if (angry)
            {
                day.lost++; save.rep = Mathf.Clamp(save.rep - 0.15f, 0, 5);
                Kariyer.OnLost();
                if (car.contract >= 0) Kariyer.ContractLost(car);
                AudioFx.Play("bad");
                NetSync.Hint("angry", $"{car.customer} beklemekten sıkıldı ve gitti. İtibar düştü.", 2);
            }
            var p = car.transform.position;
            car.SetPath(new[] { new Vector3(p.x + 2.5f, 0, p.z - 2.2f), new Vector3(p.x + 5.5f, 0, p.z + 0.5f), new Vector3(p.x + 6f, 0, Mathf.Min(26, p.z + 6)), new Vector3(12, 0, 29.2f), new Vector3(60, 0, 29.2f) }, 6f, () => RemoveCar(car));
        }

        void SendToBay(CarAgent car, Bay bay)
        {
            queue.Remove(car);
            car.state = CarAgent.State.ToBay; bay.car = car; car.bay = bay; bay.foamTime = 0;
            var p = car.transform.position;
            car.SetPath(new[] { new Vector3(p.x + (bay.transform.position.x - p.x) * 0.35f, 0, p.z - 2.2f), new Vector3(bay.transform.position.x, 0, 7.5f), new Vector3(bay.transform.position.x, 0, 3f), new Vector3(bay.transform.position.x, 0, 0) }, 3.2f, () =>
            {
                car.state = CarAgent.State.InBay;
                car.timeLeft = car.time0 = Kariyer.TimeFor(car.service, car);
                car.wash.Measure();
                Musteriler.Arrive(car);   // sürücü iner, bekleme bankına yürür
                if (Defs.Services[car.service].interior) InteriorSpot.CreateFor(car);
                string extra = "";
                if (car.wash.HasStain(1)) extra += " Kuş pisliğini önce ıslatıp yumuşat, kuruyken sürtme.";
                if (car.wash.HasStain(3)) extra += save.upg[Defs.UpClay] > 0 ? " Reçine için ıslak yüzeyde kil bar kullan." : " Reçine var: kil bar seti olmadan çıkmaz.";
                if (Defs.Services[car.service].interior) extra += " İç temizlik için kapıların yanında E'ye basılı tut.";
                NetSync.Hint("inbay", $"{car.customer} aracını {bay.index + 1}. bölmeye bıraktı.{extra}", 3, true);
            });
        }

        void RemoveCar(CarAgent car)
        {
            cars.Remove(car);
            foreach (var b in bays) if (b.exiting == car) b.exiting = null;
            Destroy(car.gameObject);
        }

        public struct Result { public int stars, pay, tip; public string comment; public bool late; public WashMetrics m; }

        public Result Evaluate(CarAgent car)
        {
            var m = car.wash.Measure(); var o = Defs.Services[car.service];
            float cleanScore = Mathf.Clamp01((m.clean - 0.5f) / (o.clean - 0.5f));
            float q = cleanScore;
            float waxScore = o.wax > 0 ? Mathf.Clamp01(m.wax / o.wax) : 1;
            if (o.wax > 0) q = q * 0.6f + waxScore * 0.4f;
            float pFoam = m.foam > 0.02f ? Mathf.Min(0.4f, m.foam * 2) : 0;
            float pWet = m.wet > 0.08f ? Mathf.Min(0.35f, (m.wet - 0.08f) * 1.2f) : 0;
            float pSpot = m.spots > 0.02f ? Mathf.Min(0.4f, m.spots * 2.5f) : 0;
            float pScr = m.scratch > 0.01f ? Mathf.Min(0.6f, m.scratch * 4) : 0;
            float pStain = m.stains > 0.15f ? Mathf.Min(0.35f, (m.stains - 0.15f) * 0.6f) : 0;
            float interior = o.interior ? car.InteriorDone : 1f;
            if (o.interior) q = q * 0.65f + interior * 0.35f;
            q = Mathf.Clamp01(q - pFoam - pWet - pSpot - pScr - pStain);
            int stars = q >= 0.93f ? 5 : q >= 0.78f ? 4 : q >= 0.6f ? 3 : q >= 0.4f ? 2 : q > 0.15f ? 1 : 0;
            bool late = car.timeLeft < 0;
            int pay = stars >= 2 ? car.price : Mathf.RoundToInt(car.price * (stars > 0 ? 0.6f : 0.3f));
            if (late) pay = Mathf.RoundToInt(pay * 0.85f);
            float ratio = (float)car.price / (o.basePrice * car.sizeMul);
            int tip = (stars >= 4 && !late) ? Mathf.RoundToInt(o.basePrice * (stars == 5 ? 0.18f : 0.08f) * Mathf.Clamp(1.6f - ratio, 0.2f, 1.2f) * (car.regular ? 1.5f : 1f)) : 0;
            string stainText = m.sap >= Mathf.Max(m.bird, m.bug) ? "Ağaç reçinesi hâlâ duruyor." : m.bird >= m.bug ? "Kuş pisliği hâlâ yerinde." : "Ön tarafta böcek kalıntıları kalmış.";
            var issues = new List<(float, string)>
            {
                (pScr, "Boyada çizikler var. Bunu beklemiyordum."),
                (pSpot, "Her yerde kireç lekesi kalmış."),
                (pFoam, "Hâlâ köpük var, durulamayı unutmuşsunuz."),
                (pWet, "Araç sırılsıklam, kurulamadınız mı?"),
                (1 - cleanScore, "Kirli yerler kalmış, özellikle alt taraf ve jantlar."),
                (o.wax > 0 ? 1 - waxScore : 0, "Cila istemiştim, boya mat duruyor."),
                (pStain, stainText),
                (o.interior ? (1 - interior) * 0.8f : 0, "İçerisi temizlenmemiş, paspaslar hâlâ çamurlu."),
            };
            issues.Sort((a, b) => b.Item1.CompareTo(a.Item1));
            string shop = save.shopName;
            string comment = stars >= 5 ? (Random.value < 0.5f ? "Harika olmuş, ilk günkü gibi parlıyor!" : $"{shop} gerçekten işini biliyor, yine gelirim.")
                : stars >= 4 ? (Random.value < 0.6f ? "Gayet güzel, eline sağlık." : $"{shop} temiz iş çıkarıyor, memnun kaldım.") : issues[0].Item2;
            if (late && stars >= 3) comment += " Ama biraz bekledim.";
            return new Result { stars = stars, pay = pay, tip = tip, comment = comment, late = late, m = m };
        }

        public void Deliver(Bay bay)
        {
            if (Net.IsClient) { NetSync.Req(NetSync.R.Deliver, bay.index); return; }
            var car = bay.car;
            if (!car || car.state != CarAgent.State.InBay) return;
            var r = Evaluate(car);
            save.money += r.pay + r.tip; save.served++;
            save.rep = Mathf.Clamp(save.rep * 0.82f + r.stars * 0.18f, 0, 5);
            day.revenue += r.pay; day.tips += r.tip; day.served++; day.ratingSum += r.stars;
            // yorum ve sadık müşteri kaydı
            save.reviews.Insert(0, new Review { day = save.day, stars = r.stars, service = car.service, name = car.customer, text = r.comment });
            if (save.reviews.Count > 30) save.reviews.RemoveRange(30, save.reviews.Count - 30);
            var reg = save.regulars.Find(x => x.name == car.customer && x.plate == car.plate);
            bool newRegular = false;
            if (reg != null) { reg.visits++; reg.lastStars = r.stars; if (r.stars <= 2) save.regulars.Remove(reg); }
            else if (r.stars >= 4 && car.contract < 0)
            {
                newRegular = true;
                var c = car.paintColor;
                save.regulars.Add(new Regular { name = car.customer, plate = car.plate, colorName = car.colorName, model = car.typeName, r = c.r, g = c.g, b = c.b, visits = 1, lastStars = r.stars });
                if (save.regulars.Count > 15) save.regulars.RemoveAt(0);
            }
            AudioFx.Play("chime");
            UIManager.I.ShowResult(car, r);
            NetSync.Delivered(car, r);
            Kariyer.OnDeliver(car, r, newRegular);
            car.state = CarAgent.State.Leaving; bay.car = null; bay.exiting = car;
            float x = bay.transform.position.x;
            // müşteri bekleme alanından gelip aracına binince araç çıkar
            Musteriler.Collect(car, () => { if (car) car.SetPath(new[] { new Vector3(x, 0, -6), new Vector3(x, 0, -11), new Vector3(x + 4, 0, -15), new Vector3(20, 0, -15.5f), new Vector3(60, 0, -15.5f) }, 4f, () => RemoveCar(car)); });
            Save();
        }

        // ---------- dükkân, malzeme, geliştirme ----------
        public void ToggleOpen()
        {
            if (Net.IsClient) { NetSync.Req(NetSync.R.ToggleOpen); AudioFx.Play("click"); return; }
            if (clock >= 20 * 60) { NetSync.Toast("Mesai bitti. Günü bilgisayardan kapatabilirsin."); return; }
            open = !open; AudioFx.Play("click"); sign.Refresh();
            if (open) { spawnT = Mathf.Min(spawnT, 6f); NetSync.Toast("Dükkân açıldı. Müşteriler gelmeye başlayacak.", true); }
            else NetSync.Toast("Dükkân kapandı. Yeni müşteri gelmez.", true);
        }

        public bool Order(int type)
        {
            var s = Defs.Supplies[type];
            if (Net.IsClient) { if (save.money < s.price) return false; NetSync.Req(NetSync.R.Order, type); AudioFx.Play("click"); return true; }
            if (save.money < s.price) return false;
            save.money -= s.price; day.supplies += s.price;
            pending.Add((type, Random.Range(16f, 24f)));
            AudioFx.Play("click"); Save();
            NetSync.Toast($"{s.name} siparişi verildi. Yaklaşık 20 saniyede kapıya gelir.", true);
            return true;
        }

        void DeliverBox(int type)
        {
            int n = boxes.Count;
            var basePos = deliveryArea ? deliveryArea.position : Layout.Delivery;
            var box = MakeBox(type, basePos + new Vector3(-0.8f + (n % 3) * 0.6f, 0.2f + (n / 9) * 0.4f, -0.6f + ((n / 3) % 3) * 0.6f), Random.Range(-15f, 15f));
            boxes.Add(box);
            NetSync.BoxSpawned(box);
            AudioFx.Play("thud");
            NetSync.Toast("Koliler teslimat alanına bırakıldı. Rafa taşımayı unutma.", true);
        }

        /// Malzeme kolisi (etiketli karton kutu)
        public SupplyBox MakeBox(int type, Vector3 pos, float yaw)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Koli_" + Defs.Supplies[type].name;
            go.transform.localScale = new Vector3(0.5f, 0.4f, 0.4f);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.GetComponent<Renderer>().sharedMaterial = GameAssets.I.cardboard;
            var label = new GameObject("Etiket"); label.transform.SetParent(go.transform, false);
            label.transform.localPosition = new Vector3(0, 0.51f, 0); label.transform.localRotation = Quaternion.Euler(90, 0, 0);
            label.transform.localScale = new Vector3(0.02f / 0.5f, 0.02f / 0.4f, 1);
            var tm = label.AddComponent<TextMesh>(); tm.font = GameAssets.I.font; tm.fontSize = 48; tm.characterSize = 0.5f;
            tm.anchor = TextAnchor.MiddleCenter; tm.text = Defs.Supplies[type].name.ToUpperInvariant() + $"\n{Defs.Supplies[type].pack} {Defs.Supplies[type].unit}";
            tm.color = Defs.Supplies[type].color * 0.6f;
            label.GetComponent<MeshRenderer>().sharedMaterial = Text3DMaterials.For(GameAssets.I.font);
            var box = go.AddComponent<SupplyBox>(); box.type = type;
            return box;
        }

        public bool BuyUpgrade(int id)
        {
            if (Net.IsClient) { NetSync.Req(NetSync.R.Upgrade, id); return true; }
            var u = Defs.Upgrades[id]; int lv = save.upg[id];
            if (lv >= u.levels.Length - 1) return false;
            int cost = u.costs[lv];
            if (save.money < cost) return false;
            save.money -= cost; save.upg[id] = lv + 1;
            AudioFx.Play("chime"); ApplyUpgrades(); Save();
            NetSync.Toast($"{u.name}: {u.levels[lv + 1]}", true);
            return true;
        }

        public void ChangePrice(int svc, int delta)
        {
            if (Net.IsClient) { NetSync.Req(NetSync.R.Price, svc, delta); save.prices[svc] = Mathf.Clamp(save.prices[svc] + delta, 50, 3000); AudioFx.Play("click"); return; }
            save.prices[svc] = Mathf.Clamp(save.prices[svc] + delta, 50, 3000);
            AudioFx.Play("click"); Save();
        }

        public void ApplyUpgrades()
        {
            foreach (var b in bays) b.ApplyLock();
            if (billboard) billboard.SetActive(save.upg[Defs.UpAd] > 0);
        }

        public bool CanEndDay => !open && cars.Count == 0;

        public string endNote;
        public void EndDay()
        {
            if (Net.IsClient) { NetSync.Req(NetSync.R.EndDay); return; }
            if (dayEnded) return;
            dayEnded = true;
            endNote = Kariyer.EndDay();
            save.money -= Defs.Rent;
            if (save.apprentice) { save.money -= Defs.ApprenticeWage; day.wages = Defs.ApprenticeWage; }
            Save();
            UIManager.I.ShowDaySummary();
            NetSync.DayEnded();
        }

        public void NextDay()
        {
            if (Net.IsClient) { NetSync.Req(NetSync.R.NextDay); return; }
            // ortak oyunda iki kişi aynı anda "yeni gün" derse gün iki kez ilerlemesin
            if (Net.Active && !dayEnded) return;
            dayEnded = false;
            UIManager.I?.HideDaySummary();
            save.day++;
            save.weather = save.weatherTomorrow;
            save.weatherTomorrow = RollWeather();
            day = new DayStats();
            Kariyer.NewGoals();
            clock = 7.5f * 60f; open = false;
            ToolController.I?.Holster(true);
            sign.Refresh(); Save();
            string w = Weather.rain ? " Bugün yağmurlu: müşteri az olur, ama yarın araçlar çamurlu gelir." : save.weather == 0 ? " Bugün güneşli: su çabuk kurur, kireç lekesine dikkat." : "";
            NetSync.Toast($"Yeni gün, hava {Weather.name.ToLowerInvariant()}.{w} Hazır olunca tabeladan dükkânı aç.", true);
            NetSync.DayStarted();
        }

        public void SetApprentice(bool hired)
        {
            if (Net.IsClient) { NetSync.Req(NetSync.R.Apprentice, hired ? 1 : 0); return; }
            save.apprentice = hired; Save();
            Apprentice.Ensure(hired);
            NetSync.Toast(hired ? "Çırak işe başladı. Sen başka işlerdeyken boş bölmedeki aracı yıkar." : "Çırak işten ayrıldı.", true);
        }

        // ---------- gün ışığı ----------
        void UpdateSun()
        {
            if (!sun) return;
            float h = clock / 60f;
            float dayK = Mathf.Clamp01(Mathf.Sin(Mathf.PI * (h - 5.5f) / 15f));
            float elev = Mathf.Lerp(4f, 58f, Mathf.Sin(Mathf.Clamp01((h - 6f) / 14f) * Mathf.PI));
            float az = Mathf.Lerp(-110f, 110f, Mathf.Clamp01((h - 6f) / 14f));
            sun.transform.rotation = Quaternion.Euler(elev, az + 180f, 0);
            float warm = Mathf.Clamp01((h - 16f) / 4f);
            sun.color = new Color(1f, 1f - warm * 0.25f, 1f - warm * 0.45f);
            sun.intensity = (0.2f + dayK * 2.2f) * Weather.sun;
            sun.shadowStrength = Mathf.Lerp(0.4f, 1f, Weather.sun);
            RenderSettings.ambientIntensity = 0.35f + dayK * 0.65f;
            if (skybox && skybox.HasProperty("_Exposure")) skybox.SetFloat("_Exposure", (0.35f + dayK * 0.95f) * Weather.exposure);
            RenderSettings.fogEndDistance = Weather.rain ? 110f : 260f;
            if (++envT % 25 == 0) DynamicGI.UpdateEnvironment();
        }
    }
}
