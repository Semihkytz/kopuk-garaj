using UnityEngine;
using UnityEngine.InputSystem;

namespace KopukGaraj
{
    /// Eldeki alet: seçme, görünüm, püskürtme parçacıkları, ses ve araca etki.
    public class ToolController : MonoBehaviour
    {
        public static ToolController I;
        public ToolType tool = ToolType.Pressure;
        public float mittDirt;
        public CarAgent focusCar;

        PlayerController pc;
        Camera cam;
        GameObject[] models;
        Transform[] tips;
        ParticleSystem waterPS, foamPS, chemPS, dripPS, mistPS, splashPS, flowPS;
        AudioSource sprayA, splatA, foamA, chemA, rubA, pumpA;
        AudioLowPassFilter splatLP;
        float rinsing, mvSmooth, dripT;
        float splashAcc, mistAcc, flowAcc, pumpSpin, recoil, recoilAng;
        bool wasShooting;
        Vector3[] basePos;
        Vector3 lastHitLocal; WashableCar lastCar;
        Transform ring;
        /// Otomatik test için: fare olmadan tetiği basılı tutar
        public bool debugFire;
        /// Eller boş: tabanca askıda, el aletleri cepte
        public bool holstered = true;
        /// Elindeki tabancanın hortumunun bağlı olduğu bölme (null: tabanca askıda)
        public Bay HoseBay { get; private set; }
        readonly Transform[] inlets = new Transform[2];
        /// Hortumun tabancaya girdiği nokta (elindeki tabanca ya da köpük lansı)
        public Transform Inlet => HoseBay && (int)tool < 2 ? inlets[(int)tool] : null;
        public static bool IsHose(ToolType t) => t == ToolType.Pressure || t == ToolType.Foam;
        /// Seçili alet şu an elde mi
        public bool InHand => !holstered && (!pc || !pc.carried) && (!IsHose(tool) || HoseBay);
        /// Ortak oyunda başkalarına gönderilen anlık durum: tetik, araca temas, nişan noktası ve yüzey yönü
        public bool Firing { get; private set; }
        public bool Contact { get; private set; }
        public Vector3 AimPoint { get; private set; }
        public Vector3 AimNormal { get; private set; } = Vector3.up;

        void Awake() { I = this; }

        void Start()
        {
            pc = GetComponent<PlayerController>();
            cam = pc.cam;
            BuildModels();
            waterPS = MakePS("SuPuskurtme", GameAssets.I.waterParticle, 0.018f, 22f, 0.55f, 0.25f, 5f, new Color(0.85f, 0.92f, 1f, 0.45f), 0.15f, 0.6f, true);
            foamPS = MakePS("KopukPuskurtme", GameAssets.I.foamParticle, 0.07f, 8f, 1.0f, 0.6f, 11f, new Color(1, 1, 1, 0.9f), 0f, 1f, false);
            chemPS = MakePS("KimyasalSprey", GameAssets.I.mistParticle, 0.012f, 4.5f, 0.45f, 0.3f, 14f, new Color(0.95f, 0.75f, 0.75f, 0.5f), 0f, 1f, false);
            dripPS = MakePS("Damlalar", GameAssets.I.waterParticle, 0.014f, 0.2f, 1.6f, 1f, 1f, new Color(0.8f, 0.88f, 0.95f, 0.6f), 0.05f, 0.9f, false);
            // çarpma sisi, geri sıçrayan damlalar, zeminde gidere akan su
            mistPS = MakePS("CarpmaSisi", GameAssets.I.mistParticle, 0.2f, 0.5f, 1f, -0.02f, 60f, new Color(1, 1, 1, 0.2f), 0f, 1f, false);
            { var c = mistPS.collision; c.enabled = false; var so = mistPS.sizeOverLifetime; so.enabled = true; so.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 2.2f)); }
            splashPS = MakePS("Sicrama", GameAssets.I.waterParticle, 0.012f, 3f, 0.45f, 1f, 45f, new Color(0.85f, 0.92f, 1f, 0.55f), 0.2f, 0.7f, true);
            flowPS = MakePS("ZeminAkisi", GameAssets.I.mistParticle, 0.2f, 0.3f, 2.6f, 0f, 0f, new Color(0.1f, 0.12f, 0.14f, 0.42f), 0f, 1f, false);
            {
                var c = flowPS.collision; c.enabled = false;
                var so = flowPS.sizeOverLifetime; so.enabled = true; so.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.5f));
                var colt = flowPS.colorOverLifetime; var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0, 1) });
                colt.color = g;
                var m = flowPS.main; m.maxParticles = 1500;
                flowPS.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            }
            sprayA = AudioFx.Loop(gameObject, AudioFx.Spray, 0, 0);
            foamA = AudioFx.Loop(gameObject, AudioFx.Foam, 0, 0);
            chemA = AudioFx.Loop(gameObject, AudioFx.Spray, 0, 3000); chemA.pitch = 1.35f;
            rubA = AudioFx.Loop(gameObject, AudioFx.Rub, 0, 0);
            pumpA = AudioFx.Loop3D(gameObject, AudioFx.Pump, 1f, 15f); pumpA.transform.localPosition = new Vector3(0.5f, 0.3f, -0.9f);
            splatA = AudioFx.Loop3D(gameObject, AudioFx.Splatter, 1.2f, 25f);
            splatLP = splatA.gameObject.AddComponent<AudioLowPassFilter>(); splatLP.cutoffFrequency = 9000;
            var r = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(r.GetComponent<Collider>());
            r.name = "HedefHalkasi"; ring = r.transform; r.GetComponent<Renderer>().sharedMaterial = GameAssets.I.mistParticle;
            r.SetActive(false);
            Hortum.BuildAll();
            Holster(true);
        }

        ParticleSystem MakePS(string name, Material mat, float size, float speed, float life, float gravity, float angle, Color col, float bounce, float lifeLoss, bool stretch)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life * 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.9f, speed * 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4000;
            main.startColor = col;
            main.playOnAwake = false;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = angle; sh.radius = 0.004f;
            var c = ps.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.mode = ParticleSystemCollisionMode.Collision3D;
            c.bounce = bounce; c.lifetimeLoss = lifeLoss; c.quality = ParticleSystemCollisionQuality.Medium; c.radiusScale = 0.5f; c.dampen = 0.5f;
            var colt = ps.colorOverLifetime; colt.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            colt.color = g;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretch) { rend.velocityScale = 0.025f; rend.lengthScale = 1f; }
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material m)
        {
            var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localEulerAngles = euler;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        void BuildModels()
        {
            var A = GameAssets.I;
            models = new GameObject[7]; tips = new Transform[7];
            for (int i = 0; i < 7; i++)
            {
                models[i] = new GameObject("Alet_" + (ToolType)i);
                models[i].transform.SetParent(cam.transform, false);
                models[i].transform.localPosition = new Vector3(0.2f, -0.2f, 0.42f);
                // tabanca ve lans biraz yukarıda ve sağda: kabzadaki el ve bilek alet çubuğunun sağında görünür
                if (i < 2) models[i].transform.localPosition = new Vector3(0.235f, -0.155f, 0.44f);
            }
            // basınçlı yıkama tabancası ve köpük lansı: askıdaki ve çıraktaki ile aynı model, hortum kabzanın altından girer
            Tabanca.Build(models[0].transform, A, false, 0.48f, false, out tips[0], out inlets[0]);
            Tabanca.Build(models[1].transform, A, true, 0f, false, out tips[1], out inlets[1]);
            // kimyasal sprey şişesi
            {
                var t = models[2].transform; t.localPosition = new Vector3(0.2f, -0.145f, 0.38f);
                Prim(PrimitiveType.Cylinder, t, new Vector3(0, -0.07f, 0), new Vector3(0.08f, 0.09f, 0.08f), Vector3.zero, A.carTaillamp);
                Prim(PrimitiveType.Cube, t, new Vector3(0, 0.04f, 0.03f), new Vector3(0.045f, 0.045f, 0.11f), Vector3.zero, A.toolDark);
                Prim(PrimitiveType.Cube, t, new Vector3(0, 0.0f, 0.06f), new Vector3(0.014f, 0.05f, 0.016f), new Vector3(-15, 0, 0), A.toolDark);
                tips[2] = new GameObject("Uc").transform; tips[2].SetParent(t, false); tips[2].localPosition = new Vector3(0, 0.04f, 0.09f);
            }
            // eldiven, havlu, cila pedi
            Prim(PrimitiveType.Sphere, models[3].transform, Vector3.zero, new Vector3(0.2f, 0.09f, 0.16f), Vector3.zero, A.mitt);
            Prim(PrimitiveType.Cube, models[4].transform, Vector3.zero, new Vector3(0.3f, 0.018f, 0.24f), Vector3.zero, A.towel);
            Prim(PrimitiveType.Cylinder, models[5].transform, Vector3.zero, new Vector3(0.15f, 0.018f, 0.15f), Vector3.zero, A.waxPad);
            // kil bar: mavi-gri yumuşak kil kalıbı
            var clay = new Material(A.toolDark); clay.SetColor("_BaseColor", new Color(0.35f, 0.45f, 0.55f)); clay.SetFloat("_Smoothness", 0.35f);
            Prim(PrimitiveType.Cube, models[6].transform, Vector3.zero, new Vector3(0.09f, 0.025f, 0.065f), Vector3.zero, clay);

            // eldivenli eller, bilekte ten, iş tulumu kolları (renkleri oyuncunun seçimi: ApplyLook)
            glove = new Material(A.toolDark); glove.name = "Eldiven";
            sleeve = new Material(A.toolDark); sleeve.name = "Kol"; sleeve.SetFloat("_Smoothness", 0.15f);
            skin = new Material(A.toolDark); skin.name = "Ten"; skin.SetFloat("_Smoothness", 0.3f); skin.SetFloat("_Metallic", 0f);
            cuff = new Material(A.toolDark); cuff.name = "Reflektor"; cuff.SetColor("_BaseColor", new Color(0.75f, 0.78f, 0.8f)); cuff.SetFloat("_Smoothness", 0.55f);
            for (int i = 0; i < 3; i++)
            {
                var t = models[i].transform;
                // sağ el kabzada, kol ekranın sağ altından gelir; eldivenle kol arasında bilek görünür
                Prim(PrimitiveType.Capsule, t, new Vector3(0.0f, -0.075f, -0.035f), new Vector3(0.055f, 0.05f, 0.06f), new Vector3(15, 0, 0), glove);
                Prim(PrimitiveType.Cylinder, t, new Vector3(0.011f, -0.071f, -0.088f), new Vector3(0.046f, 0.03f, 0.046f), new Vector3(52, -12, 0), skin);
                Prim(PrimitiveType.Capsule, t, new Vector3(0.035f, -0.16f, -0.2f), new Vector3(0.07f, 0.13f, 0.07f), new Vector3(52, -12, 0), sleeve);
                // kol ağzındaki reflektör şerit
                Prim(PrimitiveType.Cylinder, t, new Vector3(0.019f, -0.111f, -0.138f), new Vector3(0.073f, 0.009f, 0.073f), new Vector3(52, -12, 0), cuff);
            }
            // havlu ve cila pedini tutan el
            Prim(PrimitiveType.Sphere, models[4].transform, new Vector3(0, 0.04f, 0), new Vector3(0.09f, 0.05f, 0.12f), Vector3.zero, glove);
            Prim(PrimitiveType.Sphere, models[5].transform, new Vector3(0, 0.035f, 0), new Vector3(0.08f, 0.045f, 0.1f), Vector3.zero, glove);
            Prim(PrimitiveType.Sphere, models[6].transform, new Vector3(0, 0.03f, 0), new Vector3(0.08f, 0.04f, 0.1f), Vector3.zero, glove);
            basePos = new Vector3[7];
            for (int i = 0; i < 7; i++) basePos[i] = models[i].transform.localPosition;
            var s = GameManager.I ? GameManager.I.save : null;
            if (s != null) ApplyLook(s.skin, s.glove, s.outfit); else ApplyLook(Kimlik.DefaultSkin, 0, 0);
        }

        Material glove, sleeve, skin, cuff;
        /// Oyuncunun seçtiği ten, eldiven ve iş kıyafeti rengini birinci şahıs ellere uygular.
        public void ApplyLook(int skinI, int gloveI, int outfitI)
        {
            if (!glove) return;
            bool bare = Kimlik.Gloves[Mathf.Clamp(gloveI, 0, Kimlik.Gloves.Length - 1)].bare;
            skin.SetColor("_BaseColor", Kimlik.SkinColor(skinI));
            glove.SetColor("_BaseColor", Kimlik.GloveColor(gloveI, skinI));
            glove.SetFloat("_Smoothness", bare ? 0.3f : 0.6f);
            sleeve.SetColor("_BaseColor", Kimlik.OutfitColor(outfitI));
        }

        public bool Owned(ToolType t) => t != ToolType.Clay || GameManager.I.save.upg[Defs.UpClay] > 0;

        public void SetTool(ToolType t)
        {
            if (!Owned(t)) { UIManager.I.Toast("Kil bar setin yok. Yönetim panelinden alabilirsin (Geliştirme).", false); return; }
            tool = t; holstered = false;
            if (IsHose(t))
            {
                if (!HoseBay && !TryGrab())
                    UIManager.I?.Hint("gunhook", "Tabanca bölmedeki makinenin askısında. Bölmeye girince eline alırsın.", 6, true);
            }
            else ReleaseGun();
            UIManager.I?.RefreshHotbar();
        }

        /// Aletleri bırakır: tabanca askıya döner, el aletleri cebe girer.
        public void Holster(bool silent = false)
        {
            bool had = !holstered;
            holstered = true;
            ReleaseGun(silent);
            if (models != null) foreach (var m in models) if (m.activeSelf) m.SetActive(false);
            UIManager.I?.RefreshHotbar();
            if (had && !silent) AudioFx.Play("click", 0.3f);
        }

        void ReleaseGun(bool silent = false)
        {
            if (!HoseBay) return;
            HoseBay = null;
            if (!silent) AudioFx.Play("click", 0.35f);
        }

        /// Bulunduğun bölmenin askısındaki tabancayı alır
        bool TryGrab()
        {
            if (pc && pc.carried) return false;
            Vector3 pos = transform.position;
            foreach (var b in GameManager.I.bays)
            {
                if (!b.Unlocked || !Hortum.Inside(b, pos)) continue;
                // ortak oyun: bu bölmenin tabancası başka bir ustanın elindeyse alınamaz
                var other = OrtakOyuncu.Holder(b);
                if (other) { UIManager.I?.Hint("gunother" + b.index, $"{b.index + 1}. bölmenin tabancası {other.player.name} ustada. Eldivenle ya da havluyla yardım et, ya da diğer bölmeye geç.", 8, true); continue; }
                HoseBay = b;
                // çırak bu bölmede çalışıyorsa aracı sana bırakır
                if (Apprentice.I && Apprentice.I.HoseBay == b && b.car) b.car.lastTouch = Time.time;
                AudioFx.Play("click", 0.4f);
                UIManager.I?.Hint("gunleash", "Tabanca hortumla bölmeye bağlı. Bölmeden çıkmak için X ile bırak ya da başka alete geç.", 300, true);
                return true;
            }
            return false;
        }

        /// Ortak oyun: aynı anda başka biri aldıysa tabanca elinden askıya döner
        public void ForceRelease(string byName)
        {
            if (!HoseBay) return;
            var b = HoseBay; HoseBay = null;
            AudioFx.Play("click", 0.35f);
            UIManager.I?.Hint("gunlost" + b.index, string.IsNullOrEmpty(byName) ? "Tabancayı başka bir usta aldı." : $"{b.index + 1}. bölmenin tabancasını {byName} aldı.", 4, true);
        }

        static bool InOffice(Vector3 p) => p.x > 3.7f && p.x < Layout.HalfX && Mathf.Abs(p.z) < Layout.HalfZ;
        static bool Outside(Vector3 p) => Mathf.Abs(p.x) > Layout.HalfX + 0.2f || Mathf.Abs(p.z) > Layout.HalfZ + 0.3f;

        public void RinseMitt()
        {
            if (rinsing > 0) return;
            if (mittDirt < 0.02f) { UIManager.I.Toast("Eldiven temiz.", true); return; }
            rinsing = 1.3f;
            AudioFx.PlaySloshAt(cam.transform.position + cam.transform.forward * 0.6f + Vector3.down);
        }

        /// Jetin çarptığı yerde sis, geri sıçrayan damlalar, kameraya gelen su ve zeminde akış
        void Impact(Vector3 p, Vector3 n, Vector3 dir, float dist, bool onCar, bool foam, float dt)
        {
            float k = Mathf.Clamp01(1.25f - dist * 0.2f);
            Vector3 refl = Vector3.Reflect(dir, n);
            if (!foam)
            {
                splashAcc += dt * 420f * k;
                while (splashAcc >= 1f)
                {
                    splashAcc -= 1f;
                    Vector3 v = (refl * 0.6f + n * 0.5f + Random.insideUnitSphere * 0.55f).normalized * Random.Range(1.5f, 4.2f) * (0.6f + k * 0.5f);
                    splashPS.Emit(new ParticleSystem.EmitParams { position = p + n * 0.02f, velocity = v, startSize = Random.Range(0.006f, 0.016f), startLifetime = Random.Range(0.25f, 0.6f) }, 1);
                }
                mistAcc += dt * 26f * k;
                while (mistAcc >= 1f)
                {
                    mistAcc -= 1f;
                    Vector3 v = n * 0.35f + refl * 0.3f + Random.insideUnitSphere * 0.25f + Vector3.up * 0.1f;
                    mistPS.Emit(new ParticleSystem.EmitParams { position = p + n * 0.06f, velocity = v, startSize = Random.Range(0.12f, 0.3f) * (0.6f + dist * 0.15f), startLifetime = Random.Range(0.6f, 1.3f) }, 1);
                }
                // yakından, yüzeye dik sıkınca su yüze geri gelir
                float back = Mathf.Clamp01((1.0f - dist) / 0.7f) * Mathf.Clamp01(Vector3.Dot(n, -dir) + 0.2f);
                if (back > 0) ScreenDrops.Add(dt * 16f * back);
            }
            // su gövdeden aşağı süzülür, yere düştüğü yerden gidere akar
            flowAcc += dt * (foam ? 5f : onCar ? 16f : 26f);
            while (flowAcc >= 1f)
            {
                flowAcc -= 1f;
                Vector3 q = p;
                if (onCar) { var h = new Vector3(n.x, 0, n.z); q += h.normalized * 0.12f + new Vector3(Random.Range(-0.2f, 0.2f), 0, Random.Range(-0.2f, 0.2f)); }
                EmitFlow(q);
            }
        }

        void EmitFlow(Vector3 q)
        {
            float drainX = Layout.BayX[0];
            foreach (float bx in Layout.BayX) if (Mathf.Abs(q.x - bx) < Mathf.Abs(q.x - drainX)) drainX = bx;
            float dx = drainX - q.x;
            Vector3 v = new Vector3(Mathf.Abs(dx) > 0.15f ? Mathf.Sign(dx) : 0, 0, Random.Range(-0.35f, 0.35f)) * Random.Range(0.18f, 0.4f);
            flowPS.Emit(new ParticleSystem.EmitParams { position = new Vector3(q.x, 0.014f, q.z), velocity = v, startSize = Random.Range(0.18f, 0.4f), startLifetime = Random.Range(2.2f, 3.4f) }, 1);
        }

        /// Test ve hata ayıklama için anlık ses durumu
        string lastImpact = "-";
        public string AudioDebug() =>
            $"hedef {lastImpact}, jet {sprayA.volume:0.00}, çarpma {splatA.volume:0.00} (filtre {splatLP.cutoffFrequency:0} Hz, perde {splatA.pitch:0.00}), pompa {pumpA.volume:0.00}/{pumpA.pitch:0.00}, köpük {foamA.volume:0.00}, ovma {rubA.volume:0.00}, damla {ScreenDrops.Count}, akış {flowPS.particleCount}, sis {mistPS.particleCount}";

        void Update()
        {
            var gm = GameManager.I; var kb = Keyboard.current; var ms = Mouse.current;
            if (kb == null) return;
            // ana menüde elde alet görünmesin
            if (!gm.started) { if (models != null && models[(int)tool].activeSelf) models[(int)tool].SetActive(false); return; }
            bool modal = UIManager.I.ModalOpen;
            if (!modal && !PlayerController.Scripted)
            {
                if (kb.digit1Key.wasPressedThisFrame) SetTool(ToolType.Pressure);
                if (kb.digit2Key.wasPressedThisFrame) SetTool(ToolType.Foam);
                if (kb.digit3Key.wasPressedThisFrame) SetTool(ToolType.Chem);
                if (kb.digit4Key.wasPressedThisFrame) SetTool(ToolType.Mitt);
                if (kb.digit5Key.wasPressedThisFrame) SetTool(ToolType.Towel);
                if (kb.digit6Key.wasPressedThisFrame) SetTool(ToolType.Wax);
                if (kb.digit7Key.wasPressedThisFrame) SetTool(ToolType.Clay);
                if (kb.xKey.wasPressedThisFrame && !holstered) { Holster(); UIManager.I.Hint("holster", "Aletleri bıraktın. 1-7 ile yeniden alırsın.", 60, true); }
                float scroll = ms.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.1f)
                {
                    int n = (int)tool;
                    do n = (n + (scroll < 0 ? 1 : 6)) % 7; while (!Owned((ToolType)n));
                    SetTool((ToolType)n);
                }
            }
            bool carrying = pc.carried != null;
            Vector3 here = transform.position;
            // tabanca hortumla bölmeye bağlı: koli taşırken ya da bölmeden çıkınca askıya döner, bölmeye girince eline alırsın
            if (HoseBay && (carrying || !HoseBay.Unlocked || !Hortum.Inside(HoseBay, here, 0.6f))) ReleaseGun();
            if (!holstered && IsHose(tool) && !HoseBay && !carrying && !modal) TryGrab();
            // ofise girerken ya da dışarı çıkarken eldiven, havlu ve şişe cebe girer
            if (!holstered && !IsHose(tool) && (InOffice(here) || Outside(here))) { Holster(true); UIManager.I.Hint("officeh", "Bölmeden çıkarken aletleri bıraktın.", 120, true); }
            bool inHand = InHand;
            for (int i = 0; i < models.Length; i++) { bool on = inHand && i == (int)tool; if (models[i].activeSelf != on) models[i].SetActive(on); }

            float dt = Time.deltaTime;
            bool firing = !modal && inHand && rinsing <= 0 && (debugFire || (!PlayerController.Scripted && Cursor.lockState == CursorLockMode.Locked && ms.leftButton.isPressed));
            bool spray = tool == ToolType.Pressure || tool == ToolType.Foam || tool == ToolType.Chem;

            // hedef
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            WashableCar car = null; RaycastHit hit = default;
            focusCar = null;
            if (Physics.Raycast(ray, out hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var ag = hit.collider.GetComponentInParent<CarAgent>();
                if (ag && ag.state == CarAgent.State.InBay) { car = ag.wash; focusCar = ag; }
            }
            Vector3 aim = car ? hit.point : (hit.collider ? hit.point : ray.origin + ray.direction * 6f);
            Vector3 hn = car ? hit.normal : Vector3.up;
            AimPoint = aim; AimNormal = hn; Firing = firing; Contact = car && hit.distance < (spray ? 6f : 1.8f);

            // temas hızı (aracın kendi uzayında)
            float mvRaw = 0;
            if (car)
            {
                Vector3 local = car.transform.InverseTransformPoint(hit.point);
                if (car == lastCar) mvRaw = (local - lastHitLocal).magnitude / Mathf.Max(dt, 1e-3f);
                lastHitLocal = local;
            }
            lastCar = car;
            mvSmooth = Mathf.Lerp(mvSmooth, Mathf.Clamp(mvRaw / 0.9f, 0, 1.3f), Mathf.Min(1, dt * 10));

            float sprayV = 0, foamV = 0, rubV = 0, chemV = 0, splatV = 0;
            bool shooting = false;
            var st = new ToolStats();
            ring.gameObject.SetActive(false);
            var model = models[(int)tool].transform;

            if (spray && inHand)
            {
                Transform tip = tips[(int)tool];
                bool hasStock = tool == ToolType.Pressure || (tool == ToolType.Foam ? gm.save.stock[Defs.Shampoo] > 0 : gm.save.stock[Defs.Chem] > 0);
                bool pr = tool == ToolType.Pressure;

                // tepme: tetiğe basınca tabanca geri ve yukarı sıçrar, jet sürdükçe elde titrer
                shooting = firing && hasStock && tool != ToolType.Chem;
                if (shooting && !wasShooting)
                {
                    recoil += pr ? 0.03f : 0.015f; recoilAng += pr ? 5f : 2.5f;
                    pc.Impulse(pr ? 0.4f : 0.2f, pr ? 1.1f : 0.5f);
                }
                float hold = shooting ? (pr ? 1f : 0.5f) : 0f;
                recoil = Mathf.Lerp(recoil, hold * 0.01f, Mathf.Min(1f, dt * 10f));
                recoilAng = Mathf.Lerp(recoilAng, hold * 1.2f, Mathf.Min(1f, dt * 8f));
                float jit = hold * 0.0018f, tj = Time.time * 40f;
                // yüzeye çok yakınken lans gövdenin içine girmesin: tabanca göğse doğru çekilir
                float reachLen = tool == ToolType.Chem ? 0.5f : 1.05f;
                float pull = hit.collider ? Mathf.Clamp(reachLen - hit.distance, 0f, 0.75f) : 0f;
                model.localPosition = basePos[(int)tool] + new Vector3((Mathf.PerlinNoise(tj, 0.5f) - 0.5f) * 2f * jit, (Mathf.PerlinNoise(0.5f, tj) - 0.5f) * 2f * jit - pull * 0.15f, -recoil - pull);
                model.LookAt(aim);
                model.Rotate(-recoilAng, 0, 0, Space.Self);
                if (shooting) pc.Shake(pr ? 0.3f : 0.15f);

                Vector3 dir = (aim - tip.position).normalized;
                float dist = Vector3.Distance(tip.position, aim);
                float reach = tool == ToolType.Chem ? 1.6f : 6f;
                var ps = pr ? waterPS : tool == ToolType.Foam ? foamPS : chemPS;
                foreach (var p in new[] { waterPS, foamPS, chemPS }) { var em = p.emission; em.rateOverTime = 0; }
                if (firing && hasStock)
                {
                    ps.transform.position = tip.position; ps.transform.rotation = Quaternion.LookRotation(dir);
                    var em = ps.emission; em.rateOverTime = tool == ToolType.Pressure ? 1400 : tool == ToolType.Foam ? 500 : 160;
                }
                if (firing && !hasStock) UIManager.I.Hint("nostock" + tool, tool == ToolType.Foam ? "Köpük şampuanı bitti. Bilgisayardan sipariş ver." : "Jant temizleyici bitti. Bilgisayardan sipariş ver.", 6);
                if (car && dist < reach)
                {
                    float rad = tool == ToolType.Pressure ? 0.07f + dist * 0.14f : tool == ToolType.Foam ? 0.18f + dist * 0.28f : 0.12f + dist * 0.15f;
                    ring.gameObject.SetActive(true);
                    ring.position = hit.point + hn * 0.01f; ring.rotation = Quaternion.LookRotation(-hn); ring.localScale = Vector3.one * rad * 2f;
                    if (firing && hasStock)
                    {
                        focusCar.lastTouch = Time.time;
                        if (tool == ToolType.Pressure)
                        {
                            float pow = 2.6f * Mathf.Clamp(1.3f - dist * 0.25f, 0.25f, 1f) * gm.Upg(Defs.UpPump);
                            car.Apply(ToolType.Pressure, hit.point, dir, rad, dt, pow, 0, 0, 1, ref st);
                            if (dist < 0.18f) UIManager.I.Hint("close", "Lansı boyaya bu kadar yaklaştırma. 30-50 cm ideal.", 15);
                            if (st.stainTouched == 3) UIManager.I.Hint("sapwater", "Reçine suyla çıkmaz. Kil bar gerekiyor.", 20);
                        }
                        else if (tool == ToolType.Foam)
                        {
                            float pow = 1.8f * Mathf.Clamp(1.3f - dist * 0.3f, 0.2f, 1f) * gm.Upg(Defs.UpFoam);
                            car.Apply(ToolType.Foam, hit.point, dir, rad, dt, pow, 0, 0, 1, ref st);
                            focusCar.bay.foamTime += dt;
                            if (focusCar.bay.foamTime > 3) UIManager.I.Hint("foam", "Köpüğü 15-20 saniye beklet, yol kirini çözsün.", 60, true);
                        }
                        else
                        {
                            car.Apply(ToolType.Chem, hit.point, dir, rad, dt, 1, 0, 0, 1, ref st);
                            UIManager.I.Hint("chem", "Temizleyici fren tozuyla tepkimeye girip morarır. Biraz bekletip basınçlı suyla durula.", 80, true);
                        }
                    }
                }
                // çarpma: ses çarpılan noktadan gelir, yüzeye ve mesafeye göre değişir
                if (shooting && hit.collider && dist < reach)
                {
                    Impact(hit.point, hit.normal, dir, dist, car != null, !pr, dt);
                    lastImpact = $"{hit.collider.name} @ {hit.distance:0.00} m";
                    float k = Mathf.Clamp01(1.25f - dist * 0.2f);
                    splatA.transform.position = hit.point;
                    splatV = pr ? 0.55f * (0.4f + 0.6f * k) : 0.14f;
                    splatA.pitch = pr ? 0.85f + k * 0.3f : 0.7f;
                    // boyalı sac parlak, beton ve duvar daha boğuk çınlar
                    splatLP.cutoffFrequency = !pr ? 1500f : car ? 9000f : 3200f;
                }
                if (firing && hasStock)
                {
                    if (pr) { sprayV = 0.22f; NetSync.AddUtility(dt * 0.15f); gm.floorWet = Mathf.Min(1f, gm.floorWet + dt * 0.03f); }
                    else if (tool == ToolType.Foam) { foamV = 0.35f; NetSync.UseStock(Defs.Shampoo, dt * 0.012f * gm.Upg(Defs.UpFoam)); NetSync.AddUtility(dt * 0.05f); }
                    else { chemV = 0.16f * (0.45f + 0.55f * Mathf.Max(0, Mathf.Sin(Time.time * 9f))); NetSync.UseStock(Defs.Chem, dt * 0.02f); }
                }
            }
            else
            {
                foreach (var p in new[] { waterPS, foamPS, chemPS }) { var em = p.emission; em.rateOverTime = 0; }
                bool inReach = car && hit.distance < 1.8f;
                if (inReach && inHand)
                {
                    float lift = tool == ToolType.Mitt ? 0.03f : tool == ToolType.Towel ? 0.012f : 0.012f;
                    float wob = tool == ToolType.Mitt && firing ? Mathf.Sin(Time.time * 20f) * 0.01f * mvSmooth - 0.012f : 0;
                    model.position = hit.point + hn * (lift + wob);
                    model.rotation = Quaternion.FromToRotation(Vector3.up, hn) * Quaternion.Euler(0, cam.transform.eulerAngles.y, 0);
                }
                else
                {
                    model.localPosition = new Vector3(0.24f, -0.24f, 0.45f);
                    model.localRotation = Quaternion.Euler(-50, 0, 0);
                }
                if (tool == ToolType.Mitt) models[3].GetComponentInChildren<Renderer>().material.SetColor("_BaseColor", Color.Lerp(new Color(0.18f, 0.43f, 0.84f), new Color(0.36f, 0.3f, 0.22f), mittDirt));
                if (firing && inReach)
                {
                    float scrMult = gm.Upg(Defs.UpMitt);
                    if (tool == ToolType.Mitt)
                    {
                        car.Apply(ToolType.Mitt, hit.point, -hn, 0.17f, dt, 1, mvSmooth, mittDirt, scrMult, ref st);
                        mittDirt = Mathf.Clamp01(mittDirt + st.removed / (car.SurfaceCount * 0.06f));
                        if (st.wetDry > 4f) UIManager.I.Hint("dry", "Kuru yüzeyde eldiven sürtme, boya çiziliyor. Önce ıslat ya da köpükle.", 8);
                        else if (st.scratch > 3f && mittDirt < 0.5f) UIManager.I.Hint("grit", "Eldiven kumu boyaya sürtüyor. Önce basınçlı suyla ön yıkama yap.", 10);
                        if (mittDirt > 0.65f) UIManager.I.Hint("mittd", "Eldiven kirlendi. Bölmedeki kovaya gidip E ile çalkala.", 10);
                        rubV = mvSmooth * 0.3f; rubA.pitch = 0.75f + mvSmooth * 0.25f;
                    }
                    else if (tool == ToolType.Towel)
                    {
                        float t = gm.Upg(Defs.UpTowel);
                        car.Apply(ToolType.Towel, hit.point, -hn, 0.2f * t, dt, 1, mvSmooth * t, 0, scrMult, ref st);
                        if (st.scratch > 3f) UIManager.I.Hint("towelg", "Kirli yüzeyi havluyla silme. Kir havluda kalıp boyayı çizer.", 10);
                        rubV = mvSmooth * 0.22f; rubA.pitch = 1.1f + mvSmooth * 0.3f;
                    }
                    else if (tool == ToolType.Wax)
                    {
                        if (gm.save.stock[Defs.Wax] > 0)
                        {
                            car.Apply(ToolType.Wax, hit.point, -hn, 0.15f, dt, 1, mvSmooth, 0, 1, ref st);
                            NetSync.UseStock(Defs.Wax, dt * 0.004f * mvSmooth);
                            if (st.wetDry > 4f) UIManager.I.Hint("waxw", "Cila sadece temiz ve kuru boyaya tutar.", 10);
                        }
                        else UIManager.I.Hint("nowax", "Cila bitti. Bilgisayardan sipariş ver.", 6);
                        rubV = mvSmooth * 0.15f; rubA.pitch = 0.9f + mvSmooth * 0.2f;
                    }
                    else if (tool == ToolType.Clay)
                    {
                        car.Apply(ToolType.Clay, hit.point, -hn, 0.12f, dt, 1, mvSmooth, 0, scrMult, ref st);
                        if (st.wetDry > 2f) UIManager.I.Hint("clayd", "Kil bar kuru yüzeyde boyayı çizer. Önce ıslat ya da köpükle kayganlaştır.", 8);
                        else if (st.stainTouched == 3 && st.stainRemoved > 0) UIManager.I.Hint("clays", "Reçine kil barla sökülüyor.", 30, true);
                        rubV = mvSmooth * 0.25f; rubA.pitch = 1.3f + mvSmooth * 0.3f;
                    }
                    if (tool == ToolType.Mitt && st.stainTouched == 3) UIManager.I.Hint("sapmitt", "Reçine eldivenle çıkmaz, sadece yayılır. Kil bar kullan.", 15);
                    if (tool == ToolType.Mitt && st.stainTouched == 1 && st.wetDry > 0.5f) UIManager.I.Hint("birddry", "Kuş pisliği kuruyken kumlu gibidir, boyayı çizer. Önce ıslatıp birkaç saniye beklet.", 10);
                    focusCar.lastTouch = Time.time;
                }
                else if (firing && car && !inReach) UIManager.I.Hint("reach", "Elle yapılan işler için araca yaklaş.", 8, true);
            }

            if (rinsing > 0) { rinsing -= dt; mittDirt = Mathf.Max(0, mittDirt - dt * 1.2f); }

            // damlalar
            dripT -= dt;
            if (dripT <= 0)
            {
                dripT = 0.05f;
                foreach (var b in gm.bays)
                {
                    if (!b.car || b.car.state != CarAgent.State.InBay) continue;
                    if (b.car.wash.RandomWetPoint(out var wp, out bool foamy))
                    {
                        var ep = new ParticleSystem.EmitParams { position = wp, velocity = Vector3.down * 0.3f, startSize = foamy ? 0.045f : 0.014f, startLifetime = 1.5f, startColor = foamy ? new Color(1, 1, 1, 0.9f) : new Color(0.8f, 0.88f, 0.95f, 0.6f) };
                        dripPS.Emit(ep, 1);
                        // damla yere düşünce: tıp sesi ve gidere doğru ince akış
                        if (!foamy && Random.value < 0.05f) AudioFx.PlayAt(AudioFx.Plink(Random.Range(0, 4)), new Vector3(wp.x, 0.02f, wp.z), 0.12f, Random.Range(0.9f, 1.15f), 0.5f, 8f);
                        if (Random.value < 0.08f) EmitFlow(wp);
                    }
                }
            }

            // pompa: tetiğe basınca motor devirlenir, bırakınca söner
            pumpSpin = Mathf.MoveTowards(pumpSpin, shooting ? 1f : 0f, dt * (shooting ? 4f : 2.5f));
            pumpA.volume = pumpSpin * 0.3f; pumpA.pitch = 0.5f + 0.5f * pumpSpin;
            wasShooting = shooting;

            Fade(sprayA, sprayV, dt); Fade(foamA, foamV, dt); Fade(rubA, rubV, dt); Fade(chemA, chemV, dt, 6f); Fade(splatA, splatV, dt, 5f);
        }

        static void Fade(AudioSource a, float v, float dt, float speed = 3f) { if (a) a.volume = Mathf.MoveTowards(a.volume, v, dt * speed); }
    }
}
