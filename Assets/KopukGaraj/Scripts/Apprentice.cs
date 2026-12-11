using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    /// Çırak: oyuncunun uğraşmadığı bölmedeki aracı kendisi yıkar ve teslim eder.
    /// Hızlıdır ama özensizdir: alt kısımları zaman zaman atlar, eldiveni biraz kirli kalır.
    /// Görünüş: Mixamo insanı (Remy). Aracın çevresinde durak durak dolaşır, lansı iki eliyle tutar,
    /// eldivenle ve havluyla silerken eli araca uzanır; boşta ofiste telefonuna bakar.
    public class Apprentice : MonoBehaviour
    {
        public static Apprentice I;
        CarAgent car;
        int stage;
        float stageT, mittDirt;
        ParticleSystem spray;
        readonly Vector3 home = new Vector3(5.2f, 0, 6.2f);

        Insan body;                       // insan modeli (yoksa ilkel gövde)
        Transform lance, pad, sprayT, lanceTip, inlet;
        /// Çırağın elindeki tabancanın hortumunun bağlı olduğu bölme (tabanca askıdaysa null)
        public Bay HoseBay => lance && lance.gameObject.activeSelf && car ? car.bay : null;
        public Transform Inlet => inlet;
        Renderer padR;
        readonly List<Vector3> travel = new List<Vector3>();
        int wp;                            // aracın çevresindeki tur noktası
        bool working; float dwellT, scrubT;
        Vector3 aim;                       // püskürtülen / silinen nokta
        bool spraying, contact;

        static readonly (ToolType tool, float secs, string name)[] Stages =
        {
            (ToolType.Pressure, 35f, "ön yıkama"), (ToolType.Chem, 12f, "böcek temizleyici"), (ToolType.Foam, 14f, "köpük"), ((ToolType)(-1), 15f, "köpüğü bekletme"),
            (ToolType.Mitt, 45f, "eldivenle yıkama"), (ToolType.Clay, 25f, "kil bar"), (ToolType.Pressure, 28f, "durulama"), (ToolType.Towel, 42f, "kurulama"),
            (ToolType.Wax, 38f, "cila"), ((ToolType)(-2), 24f, "iç temizlik"),
        };

        public static void Ensure(bool hired)
        {
            if (hired && !I) Build();
            else if (!hired && I) { Destroy(I.gameObject); I = null; }
        }

        static GameObject P(Transform parent, PrimitiveType t, Vector3 pos, Vector3 sc, Material m, Vector3? rot = null)
        {
            var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = sc;
            if (rot.HasValue) g.transform.localRotation = Quaternion.Euler(rot.Value);
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; return g;
        }

        static void Build()
        {
            var A = GameAssets.I;
            var root = new GameObject("Cirak");
            var ap = root.AddComponent<Apprentice>(); I = ap;
            root.transform.position = ap.home;
            root.transform.rotation = Quaternion.LookRotation(Vector3.left);
            ap.body = Insan.Spawn("Remy", root.transform.position, root.transform.rotation, root.transform);
            if (ap.body)
            {
                ap.body.SetIdle("Mesaj");
                // lans ve ped kemiklere bağlı: görünmezken de kemikler güncel kalsın (yoksa lans eski el konumunda kalır)
                if (ap.body.anim) ap.body.anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            else BuildPrimitive(root.transform, A);

            // lans: tabanca kabzası, metal boru, meme
            var lt = new GameObject("Lans").transform; lt.SetParent(root.transform, false);
            // oyuncunun ve askıdaki ile aynı tabanca; kabza sağ elde, hortum bölmenin döner kolundan gelir
            var gun = new GameObject("Tabanca").transform; gun.SetParent(lt, false); gun.localPosition = new Vector3(0, 0.075f, 0.045f);
            Tabanca.Build(gun, A, false, 0.72f, true, out ap.lanceTip, out ap.inlet);
            ap.lance = lt;
            if (!ap.body) { lt.localPosition = new Vector3(0.15f, 1.05f, 0.1f); }

            // eldiven / havlu / cila pedi
            var pd = P(root.transform, PrimitiveType.Cube, Vector3.zero, new Vector3(0.13f, 0.05f, 0.2f), A.mitt);
            pd.name = "Ped"; ap.pad = pd.transform; ap.padR = pd.GetComponent<Renderer>(); pd.SetActive(false);

            // püskürtme
            var sgo = new GameObject("CirakSprey"); sgo.transform.SetParent(root.transform, false); sgo.transform.localPosition = new Vector3(0.15f, 1.0f, 0.88f);
            var ps = sgo.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startLifetime = 0.35f; main.startSpeed = 10f; main.startSize = 0.03f; main.gravityModifier = 0.3f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startColor = new Color(0.9f, 0.95f, 1f, 0.5f); main.playOnAwake = false;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 9; sh.radius = 0.01f;
            var em = ps.emission; em.rateOverTime = 0;
            var r = sgo.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = A.waterParticle; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f;
            ps.Play(); ap.spray = ps; ap.sprayT = sgo.transform;
            ap.lance.gameObject.SetActive(false);
        }

        /// İnsan modeli bulunamazsa eski ilkel gövde
        static void BuildPrimitive(Transform root, GameAssets A)
        {
            var overall = new Material(A.toolDark); overall.SetColor("_BaseColor", new Color(0.12f, 0.22f, 0.45f)); overall.SetFloat("_Smoothness", 0.15f);
            var skin = new Material(A.toolDark); skin.SetColor("_BaseColor", new Color(0.78f, 0.6f, 0.48f)); skin.SetFloat("_Smoothness", 0.3f);
            var boot = new Material(A.toolDark); boot.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f));
            P(root, PrimitiveType.Capsule, new Vector3(0, 1.05f, 0), new Vector3(0.48f, 0.42f, 0.32f), overall);
            P(root, PrimitiveType.Cube, new Vector3(0, 1.22f, 0.165f), new Vector3(0.4f, 0.06f, 0.01f), A.toolYellow);
            P(root, PrimitiveType.Capsule, new Vector3(-0.12f, 0.42f, 0), new Vector3(0.17f, 0.42f, 0.17f), overall);
            P(root, PrimitiveType.Capsule, new Vector3(0.12f, 0.42f, 0), new Vector3(0.17f, 0.42f, 0.17f), overall);
            P(root, PrimitiveType.Cube, new Vector3(-0.12f, 0.05f, 0.04f), new Vector3(0.14f, 0.1f, 0.26f), boot);
            P(root, PrimitiveType.Cube, new Vector3(0.12f, 0.05f, 0.04f), new Vector3(0.14f, 0.1f, 0.26f), boot);
            P(root, PrimitiveType.Sphere, new Vector3(0, 1.62f, 0), new Vector3(0.23f, 0.26f, 0.24f), skin);
            P(root, PrimitiveType.Cylinder, new Vector3(0, 1.74f, 0.02f), new Vector3(0.25f, 0.05f, 0.25f), overall);
            P(root, PrimitiveType.Capsule, new Vector3(-0.3f, 1.12f, 0.12f), new Vector3(0.12f, 0.3f, 0.12f), overall, new Vector3(60, 0, 10));
            P(root, PrimitiveType.Capsule, new Vector3(0.3f, 1.12f, 0.12f), new Vector3(0.12f, 0.3f, 0.12f), overall, new Vector3(60, 0, -10));
        }

        public string Status => Net.IsClient ? netStatus : car ? $"Çırak: {car.customer} · {(stage < Stages.Length ? Stages[stage].name : "teslim ediyor")}" : "Çırak boşta";
        public bool HasBody => body;
        public string AnimState => body ? body.State : "";
        // test için
        public bool HasCar => car;
        public bool IsSpraying => car && spraying && working && travel.Count == 0;
        public bool IsScrubbing => contact;
        public Vector3 Aim => aim;
        public float UpperWeight => body ? body.UpperWeight : 0f;
        public float HandWeight => body ? body.handWeight : 0f;
        public bool ToolsOut => (lance && lance.gameObject.activeSelf) || (pad && pad.gameObject.activeSelf);

        bool PlayerInBay(Bay b)
        {
            var p = PlayerController.I.transform.position;
            return (Mathf.Abs(p.x - b.transform.position.x) < 3.6f && p.z < 8.5f && p.z > -8.5f) || OrtakOyuncu.AnyInBay(b);
        }

        bool Skip(int s)
        {
            var o = Defs.Services[car.service];
            if (Stages[s].tool == ToolType.Wax && o.wax <= 0) return true;
            if ((int)Stages[s].tool == -2 && !o.interior) return true;
            if (Stages[s].tool == ToolType.Chem && (!car.wash.HasStain(2) || GameManager.I.save.stock[Defs.Chem] <= 0)) return true;
            if (Stages[s].tool == ToolType.Clay && (!car.wash.HasStain(3) || GameManager.I.save.upg[Defs.UpClay] == 0)) return true;
            return false;
        }

        // ---------- aracın çevresindeki tur ----------
        /// 10 noktalı tur: önde, sol önde, sol arkada, arkada, sağ arkada, sağ önde duraklar; köşeler yalnızca geçiş.
        Vector3 LoopPoint(int i, bool close, out bool station, out Vector3 surface)
        {
            // püskürtürken lans (~1 m) ucu boyadan 30 cm kadar uzakta kalsın; silerken kol boyu
            float off = close ? 0.45f : 1.35f, co = close ? 0.75f : 1.1f;
            float hw = car.width / 2f, hl = car.length / 2f;
            float W = hw + off, L = hl + off, Wc = hw + co, Lc = hl + co, zq = car.length * 0.22f;
            Vector2 p; station = true;
            switch (i)
            {
                case 0: p = new Vector2(0, L); break;
                case 1: p = new Vector2(Wc, Lc); station = false; break;
                case 2: p = new Vector2(W, zq); break;
                case 3: p = new Vector2(W, -zq); break;
                case 4: p = new Vector2(Wc, -Lc); station = false; break;
                case 5: p = new Vector2(0, -L); break;
                case 6: p = new Vector2(-Wc, -Lc); station = false; break;
                case 7: p = new Vector2(-W, -zq); break;
                case 8: p = new Vector2(-W, zq); break;
                default: p = new Vector2(-Wc, Lc); station = false; break;
            }
            var t = car.transform;
            surface = t.position + t.right * Mathf.Clamp(p.x, -hw, hw) + t.forward * Mathf.Clamp(p.y, -hl, hl);
            var w = t.position + t.right * p.x + t.forward * p.y; w.y = 0; return w;
        }

        int NearestLoop(Vector3 from)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < 10; i++) { float d = (LoopPoint(i, false, out _, out _) - from).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            return best;
        }

        /// Hedefe yürür; vardıysa true
        bool MoveTo(Vector3 target, float dt, float speed)
        {
            Vector3 p = transform.position;
            Vector3 d = new Vector3(target.x - p.x, 0, target.z - p.z);
            float dist = d.magnitude;
            if (dist < 0.04f) return true;
            float step = Mathf.Min(dist, dt * speed);
            transform.position = p + d / dist * step;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 300f * dt);
            return step >= dist - 1e-4f;
        }

        void FaceTo(Vector3 point, float dt)
        {
            Vector3 f = point - transform.position; f.y = 0;
            if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(f), 240f * dt);
        }

        /// Yol listesini izler; liste bittiyse true
        bool FollowTravel(float dt, float speed)
        {
            while (travel.Count > 0)
            {
                if (MoveTo(travel[0], dt, speed)) { travel.RemoveAt(0); continue; }
                return false;
            }
            return true;
        }

        void Update()
        {
            var gm = GameManager.I;
            float dt = Time.deltaTime;
            Vector3 before = transform.position;
            spraying = contact = false;
            if (Net.IsClient) { NetUpdate(dt); return; }
            if (!gm.started || (UIManager.I && UIManager.I.ModalOpen && !Net.Active)) { SetSpray(false); Animate(0); return; }
            if (!car)
            {
                Rest(dt);
                foreach (var b in gm.bays)
                {
                    var c = b.car;
                    if (c && c.state == CarAgent.State.InBay && Time.time - c.lastTouch > 15f && !PlayerInBay(b))
                    {
                        car = c; stage = 0; stageT = 0; mittDirt = 0.08f;
                        wp = NearestLoop(transform.position); working = false;
                        travel.Clear(); travel.AddRange(Musteriler.Route(transform.position, LoopPoint(wp, false, out _, out _)));
                        NetSync.Toast($"Çırak {c.customer} aracını yıkamaya başladı.", true);
                        break;
                    }
                }
                if (!car)
                {
                    // ofise dön, telefonuna bak
                    if (travel.Count == 0 && (transform.position - home).sqrMagnitude > 0.05f) travel.AddRange(Musteriler.Route(transform.position, home));
                    if (FollowTravel(dt, 1.35f)) FaceTo(transform.position + Vector3.left, dt);
                    if (body) body.SetIdle("Mesaj");
                    phone = true;
                    Animate(Vector3.Distance(before, transform.position) / Mathf.Max(dt, 1e-4f));
                    return;
                }
            }
            if (car.state != CarAgent.State.InBay) { car = null; travel.Clear(); Rest(dt); return; }
            if (Time.time - car.lastTouch < 1.5f)
            {
                NetSync.Toast("Çırak bu aracı sana bıraktı.", true);
                car = null; travel.Clear(); Rest(dt); return;
            }

            while (stage < Stages.Length && Skip(stage)) stage++;
            if (stage >= Stages.Length)
            {
                var bay = car.bay; car = null; SetSpray(false); travel.Clear();
                gm.Deliver(bay);
                return;
            }
            var st = Stages[stage];
            stageT += dt;
            Vector3 c0 = car.transform.position;
            bool isContact = st.tool == ToolType.Mitt || st.tool == ToolType.Towel || st.tool == ToolType.Wax || st.tool == ToolType.Clay;
            bool isSpray = st.tool == ToolType.Pressure || st.tool == ToolType.Foam || st.tool == ToolType.Chem;
            bool isDwell = (int)st.tool == -1, isInterior = (int)st.tool == -2;

            // ---------- hareket ----------
            aim = c0 + Vector3.up * 0.8f;
            if (travel.Count > 0) { FollowTravel(dt, 1.4f); working = false; }
            else if (isDwell)
            {
                // köpük bekletilirken olduğu yerde durur, telefonuna bakar
                FaceTo(c0, dt); working = true;
            }
            else if (isInterior)
            {
                Vector3 door = Musteriler.Door(car);
                if (MoveTo(door, dt, 1.2f)) { FaceTo(c0, dt); working = true; }
                aim = door + (c0 - door).normalized * 0.55f + Vector3.up * 0.95f;
            }
            else
            {
                var pt = LoopPoint(wp, isContact, out bool station, out Vector3 surf);
                aim = surf + Vector3.up * (isContact ? 0.95f : 0.75f);
                if (!working)
                {
                    if (MoveTo(pt, dt, 1.2f)) { if (station) { working = true; dwellT = 0; } else wp = (wp + 1) % 10; }
                }
                else
                {
                    FaceTo(surf, dt);
                    dwellT += dt;
                    if (dwellT >= (isContact ? 6f : 4.5f)) { working = false; wp = (wp + 1) % 10; }
                }
            }
            spraying = isSpray;
            contact = (isContact || isInterior) && working && travel.Count == 0;

            // ---------- görünüm ----------
            if (body)
            {
                body.SetIdle(isDwell ? "Mesaj" : "Bekle");
                phone = isDwell;
                // lansı yalnızca aracın başındayken kaldırır; araca yürürken aşağı doğru taşır
                body.Upper(isSpray && travel.Count == 0);
                if (contact)
                {
                    scrubT += dt;
                    Vector3 side = Vector3.Cross(Vector3.up, (aim - transform.position).normalized);
                    var target = aim + Vector3.up * Mathf.Sin(scrubT * 2.1f) * 0.14f + side * Mathf.Cos(scrubT * 2.6f) * 0.22f;
                    body.handTarget = Touch(target); body.handWeight = Mathf.MoveTowards(body.handWeight, 0.9f, dt * 2.5f);
                }
                else body.handWeight = Mathf.MoveTowards(body.handWeight, 0f, dt * 3f);
                body.lookAt = travel.Count == 0 ? aim : (Vector3?)null;
            }
            // tabanca hortumla bölmeye bağlı: bölmeye girince askıdan alır; oyuncu aldıysa çırakta tabanca olmaz
            bool gunHere = isSpray && car.bay && Hortum.Inside(car.bay, transform.position, 0.4f) && !(ToolController.I && ToolController.I.HoseBay == car.bay) && !OrtakOyuncu.Holder(car.bay);
            if (lance) lance.gameObject.SetActive(gunHere);
            if (pad)
            {
                pad.gameObject.SetActive(isContact && body);
                var A = GameAssets.I;
                padR.sharedMaterial = st.tool == ToolType.Towel ? A.towel : st.tool == ToolType.Wax ? A.waxPad : st.tool == ToolType.Clay ? A.toolYellow : A.mitt;
            }
            SetSpray(gunHere && travel.Count == 0);

            // ---------- yıkama ----------
            Vector3 eye = transform.position + Vector3.up * 2.1f;   // uzanarak tavana da ulaşır
            var ts = new ToolStats();
            // gerçek ustalar gibi: kurulamaya kadar aracı ıslak tutar (kireç lekesi olmasın)
            if (st.tool == ToolType.Mitt || st.tool == ToolType.Clay || isDwell)
            {
                for (int k = 0; k < 4; k++)
                {
                    if (!car.wash.RandomSurfacePoint(out var wp2, out var wn)) break;
                    car.wash.Apply(ToolType.Foam, wp2, -wn, 0.35f, dt * 0.25f, 0.4f, 0, 0, 1, ref ts);
                }
            }
            if (isInterior)
            {
                for (int i = 0; i < 3; i++) car.interiorProgress[i] = Mathf.Min(Defs.InteriorTasks[i].seconds, car.interiorProgress[i] + dt * 0.4f);
            }
            else if ((int)st.tool >= 0)
            {
                // püskürtme durakları araçtan 0,55 m daha uzakta (lans boyu): erişim de o kadar uzun
                float reach = isContact ? 3.4f : 3.95f;
                for (int k = 0; k < 12; k++)
                {
                    if (!car.wash.RandomSurfacePoint(out var p, out var n)) break;
                    if (p.y < 0.45f && Random.value < 0.3f) continue;                               // alt kısımları atlar
                    Vector3 toP = p - eye; Vector3 dir = toP.normalized;
                    if (toP.magnitude > reach || (!isContact && Vector3.Dot(n, -dir) < 0.05f)) continue;   // yalnızca uzanabildiği taraf
                    switch (st.tool)
                    {
                        case ToolType.Pressure: car.wash.Apply(ToolType.Pressure, p, dir, 0.3f, dt * (car.wash.StainAt(p, 2) ? 4f : 1.6f), 2.2f * gm.Upg(Defs.UpPump), 0, 0, 1, ref ts); break;
                        case ToolType.Foam: car.wash.Apply(ToolType.Foam, p, dir, 0.4f, dt, 1.8f * gm.Upg(Defs.UpFoam), 0, 0, 1, ref ts); break;
                        case ToolType.Chem: if (car.wash.StainAt(p, 2)) car.wash.Apply(ToolType.Chem, p, dir, 0.35f, dt * 4f, 1, 0, 0, 1, ref ts); break;
                        case ToolType.Mitt: if (k < 5) car.wash.Apply(ToolType.Mitt, p, -n, 0.2f, dt * 0.9f, 1, 1f, mittDirt, gm.Upg(Defs.UpMitt), ref ts); break;
                        case ToolType.Clay: if (car.wash.StainAt(p, 3)) { car.wash.Apply(ToolType.Foam, p, dir, 0.15f, dt, 1.5f, 0, 0, 1, ref ts); car.wash.Apply(ToolType.Clay, p, -n, 0.15f, dt * 3f, 1, 1f, 0, gm.Upg(Defs.UpMitt), ref ts); } break;
                        case ToolType.Towel: car.wash.Apply(ToolType.Towel, p, -n, 0.26f, dt * 1.2f, 1, 1f, 0, gm.Upg(Defs.UpMitt) * 0.6f, ref ts); break;
                        case ToolType.Wax: car.wash.Apply(ToolType.Wax, p, -n, 0.18f, dt * 1.5f, 1, 1f, 0, 1, ref ts); break;
                    }
                }
                if (st.tool == ToolType.Chem) gm.save.stock[Defs.Chem] = Mathf.Max(0, gm.save.stock[Defs.Chem] - dt * 0.02f);
                if (st.tool == ToolType.Foam) gm.save.stock[Defs.Shampoo] = Mathf.Max(0, gm.save.stock[Defs.Shampoo] - dt * 0.012f);
                if (st.tool == ToolType.Wax) gm.save.stock[Defs.Wax] = Mathf.Max(0, gm.save.stock[Defs.Wax] - dt * 0.003f);
                if (st.tool == ToolType.Pressure) gm.day.utility += dt * 0.15f;
            }
            if (stageT >= st.secs) { stage++; stageT = 0; }
            Animate(Vector3.Distance(before, transform.position) / Mathf.Max(dt, 1e-4f));
        }

        /// İş yokken ya da araç elinden alındığında lansı, pedi ve el IK'sını bırakır
        void Rest(float dt)
        {
            SetSpray(false);
            if (lance) lance.gameObject.SetActive(false);
            if (pad) pad.gameObject.SetActive(false);
            if (body)
            {
                body.Upper(false);
                body.handWeight = Mathf.MoveTowards(body.handWeight, 0f, dt * 3f);
                body.lookAt = null;
            }
        }

        static readonly RaycastHit[] hitBuf = new RaycastHit[12];
        /// Elin gideceği noktayı aracın gerçek boya yüzeyine oturtur (omuzdan hedefe ışın, aracın gövde çarpıştırıcısı)
        Vector3 Touch(Vector3 target)
        {
            Vector3 from = transform.position + Vector3.up * 1.25f, d = target - from;
            float len = d.magnitude;
            Vector3 away = transform.position - aim; away.y = 0;
            Vector3 fallback = target + (away.sqrMagnitude > 1e-4f ? away.normalized * 0.06f : Vector3.zero);
            if (len < 1e-3f || !car) return fallback;
            int n = Physics.RaycastNonAlloc(from, d / len, hitBuf, len + 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; Vector3 p = fallback;
            for (int i = 0; i < n; i++)
            {
                var h = hitBuf[i];
                if (h.distance < best && h.collider.GetComponentInParent<CarAgent>() == car) { best = h.distance; p = h.point + h.normal * 0.035f; }
            }
            return p;
        }

        float vSmooth;
        // ---------- ortak oyun ----------
        bool phone = true, sprayOn;
        Vector3 netPos, netHand; float netYaw, netV, netHandW; bool netUpper, netLance, netPad, netSpray, netLook; int netPadTool; string netStatus = "Çırak boşta";
        Vector3 netLookAt; bool netGot;

        /// Kurucu: çırağın görünüşünü katılanlara gönderir (yıkama darbeleri ayrıca gider)
        public void WriteNet(Pack p)
        {
            p.V(transform.position); p.W.Write(transform.eulerAngles.y); p.W.Write(vSmooth);
            byte f = 0;
            if (body && body.UpperWeight > 0.5f) f |= 1;
            if (lance && lance.gameObject.activeSelf) f |= 2;
            if (pad && pad.gameObject.activeSelf) f |= 4;
            if (sprayOn) f |= 8;
            if (phone) f |= 16;
            if (body && body.lookAt.HasValue) f |= 32;
            p.W.Write(f);
            p.W.Write((byte)(car && stage < Stages.Length ? Mathf.Max(0, (int)Stages[stage].tool) : 0));
            p.W.Write(body ? body.handWeight : 0f); p.V(body ? body.handTarget : Vector3.zero);
            p.V(body && body.lookAt.HasValue ? body.lookAt.Value : Vector3.zero);
            p.V(aim);
            p.S(Status);
        }

        public void ReadNet(System.IO.BinaryReader r)
        {
            netPos = r.V(); netYaw = r.ReadSingle(); netV = r.ReadSingle();
            byte f = r.ReadByte();
            netUpper = (f & 1) != 0; netLance = (f & 2) != 0; netPad = (f & 4) != 0; netSpray = (f & 8) != 0; phone = (f & 16) != 0; netLook = (f & 32) != 0;
            netPadTool = r.ReadByte();
            netHandW = r.ReadSingle(); netHand = r.V(); netLookAt = r.V();
            aim = r.V();
            netStatus = r.ReadString();
            if (!netGot) { netGot = true; transform.position = netPos; transform.rotation = Quaternion.Euler(0, netYaw, 0); }
        }

        /// Katılanda çırak kendi kararını vermez: kurucudaki çırağın görüntüsünü izler
        void NetUpdate(float dt)
        {
            transform.position = Vector3.Lerp(transform.position, netPos, 1f - Mathf.Exp(-dt * 12f));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, netYaw, 0), 1f - Mathf.Exp(-dt * 10f));
            if (body)
            {
                body.SetIdle(phone ? "Mesaj" : "Bekle");
                body.Upper(netUpper);
                body.handWeight = Mathf.MoveTowards(body.handWeight, netHandW, dt * 3f); body.handTarget = netHand;
                body.lookAt = netLook ? netLookAt : (Vector3?)null;
            }
            if (lance) lance.gameObject.SetActive(netLance);
            if (pad)
            {
                pad.gameObject.SetActive(netPad && body);
                var A = GameAssets.I; var t = (ToolType)netPadTool;
                padR.sharedMaterial = t == ToolType.Towel ? A.towel : t == ToolType.Wax ? A.waxPad : t == ToolType.Clay ? A.toolYellow : A.mitt;
            }
            SetSpray(netSpray);
            Animate(netV);
        }
        /// Yürüme hızını yumuşatarak animasyona verir (durak noktalarında bir karelik duraksama titremesin)
        void Animate(float v)
        {
            vSmooth = Mathf.Lerp(vSmooth, v, Mathf.Clamp01(Time.deltaTime * 10f));
            if (body) body.Drive(vSmooth);
        }

        /// Lansı sağ ele, pedi avuca yerleştirir (animasyon ve IK uygulandıktan sonra)
        void LateUpdate()
        {
            if (!body) { if (sprayT && spray) sprayT.rotation = Quaternion.LookRotation((aim - sprayT.position).normalized); return; }
            var rh = body.Bone(HumanBodyBones.RightHand); var lh = body.Bone(HumanBodyBones.LeftHand);
            if (!rh) return;
            if (lance && lance.gameObject.activeSelf)
            {
                // taşırken önüne ve aşağı doğru; nişan alırken iki elin arasından (sağ elden sol ele)
                Vector3 carry = (transform.forward * 0.55f + Vector3.down * 0.25f).normalized;
                Vector3 hands = lh ? (lh.position - rh.position) : carry;
                Vector3 dir = hands.sqrMagnitude > 1e-4f ? Vector3.Slerp(carry, hands.normalized, body.UpperWeight) : carry;
                if (dir.sqrMagnitude < 1e-4f) dir = transform.forward;
                lance.position = rh.position;
                lance.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                if (sprayT)
                {
                    sprayT.position = lanceTip ? lanceTip.position : lance.position + lance.forward * 0.95f;
                    Vector3 to = aim - sprayT.position;
                    // jet lansın baktığı yönden çok sapmasın
                    sprayT.rotation = Quaternion.LookRotation(Vector3.Slerp(lance.forward, to.normalized, 0.6f));
                }
            }
            if (pad && pad.gameObject.activeSelf)
            {
                var mid = body.Bone(HumanBodyBones.RightMiddleProximal);
                Vector3 f = mid ? mid.position - rh.position : transform.forward * 0.1f;
                pad.position = rh.position + f * 0.9f;
                Vector3 normal = (transform.position + Vector3.up * pad.position.y - aim); normal.y = 0;
                if (f.sqrMagnitude > 1e-6f) pad.rotation = Quaternion.LookRotation(f.normalized, normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.up);
            }
        }

        void SetSpray(bool on)
        {
            sprayOn = on;
            if (!spray) return;
            var em = spray.emission; em.rateOverTime = on ? 300 : 0;
        }
    }
}
