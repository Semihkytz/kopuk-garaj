using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace KopukGaraj
{
    /// Ortak oyunda katılanın kendi seçtiği ad ve görünüş (bu bilgisayarda saklanır)
    public static class OrtakGiris
    {
        public static string Name { get => PlayerPrefs.GetString("ortak.ad", ""); set => PlayerPrefs.SetString("ortak.ad", value ?? ""); }
        public static string Address { get => PlayerPrefs.GetString("ortak.adres", ""); set => PlayerPrefs.SetString("ortak.adres", value ?? ""); }
        public static int Skin { get => PlayerPrefs.GetInt("ortak.ten", Kimlik.DefaultSkin); set => PlayerPrefs.SetInt("ortak.ten", value); }
        public static int Glove { get => PlayerPrefs.GetInt("ortak.eldiven", 0); set => PlayerPrefs.SetInt("ortak.eldiven", value); }
        public static int Outfit { get => PlayerPrefs.GetInt("ortak.kiyafet", 1); set => PlayerPrefs.SetInt("ortak.kiyafet", value); }
        public static NetPlayer Look()
        {
            string n = Kimlik.Clean(Name, Kimlik.PlayerMax);
            return new NetPlayer
            {
                name = n == "" ? Kimlik.DefaultPlayer : n,
                skin = Mathf.Clamp(Skin, 0, Kimlik.Skins.Length - 1),
                glove = Mathf.Clamp(Glove, 0, Kimlik.Gloves.Length - 1),
                outfit = Mathf.Clamp(Outfit, 0, Kimlik.Outfits.Length - 1),
            };
        }
    }

    /// Ortak oyunda başka bir oyuncunun gövdesi: yürür, elindeki aleti taşır, tabancanın hortumu bölmedeki
    /// döner koldan ona gelir, püskürttüğü su ve köpük görünür, kolisini taşır. Başının üstünde adı yazar.
    public class OrtakOyuncu : MonoBehaviour
    {
        public static readonly List<OrtakOyuncu> All = new List<OrtakOyuncu>();
        public NetPlayer player;

        // ağdan gelen durum
        Vector3 netPos, aim, aimN = Vector3.up;
        float netYaw, pitch;
        public ToolType tool;
        public bool inHand, firing, crouch, contact, holstered = true;
        int hoseBayI = -1;
        bool got;
        /// Taşıdığı koli
        public SupplyBox carried;

        Insan body;
        Transform gun, foamGun, bottle, pad, sprayT, tagT;
        readonly Transform[] tips = new Transform[2], inlets = new Transform[2];
        Renderer padR;
        ParticleSystem water, foam;
        AudioSource sprayA, foamA;
        float vSmooth, scrubT;

        GameManager GM => GameManager.I;
        /// Elindeki tabancanın hortumunun bağlı olduğu bölme
        public Bay HoseBay => inHand && ToolController.IsHose(tool) && hoseBayI >= 0 && GM && hoseBayI < GM.bays.Length ? GM.bays[hoseBayI] : null;
        /// Hortumun tabancaya girdiği nokta
        public Transform Inlet => tool == ToolType.Foam ? inlets[1] : inlets[0];
        public string Durum => $"{player.name}: ({transform.position.x:0.0}, {transform.position.z:0.0}) alet {tool} {(inHand ? "elde" : "cepte")}{(firing ? ", kullanıyor" : "")}{(HoseBay ? $", {HoseBay.index + 1}. bölmenin hortumu" : "")}, animasyon {(body ? body.State : "-")}, üst gövde {(body ? body.UpperWeight : 0):0.00}";

        public static OrtakOyuncu Holder(Bay b) { foreach (var o in All) if (o && o.HoseBay == b) return o; return null; }
        public static bool AnyInBay(Bay b)
        {
            foreach (var o in All)
            {
                if (!o) continue;
                var p = o.transform.position;
                if (Mathf.Abs(p.x - b.transform.position.x) < 3.6f && p.z < 8.5f && p.z > -8.5f) return true;
            }
            return false;
        }
        public static void ClearAll()
        {
            foreach (var o in All.ToArray()) if (o) Destroy(o.gameObject);
            All.Clear();
        }

        void OnDestroy() { All.Remove(this); }

        // ---------- kurulum ----------
        static GameObject P(Transform parent, PrimitiveType t, Vector3 pos, Vector3 sc, Material m, Vector3? rot = null)
        {
            var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = sc;
            if (rot.HasValue) g.transform.localRotation = Quaternion.Euler(rot.Value);
            g.GetComponent<Renderer>().sharedMaterial = m; return g;
        }

        public static OrtakOyuncu Create(NetPlayer p)
        {
            var A = GameAssets.I;
            var root = new GameObject("Ortak_" + p.name);
            root.layer = 2;
            var o = root.AddComponent<OrtakOyuncu>(); o.player = p;
            var spawn = PlayerController.I ? PlayerController.I.transform.position : new Vector3(6, 0, 4);
            root.transform.position = o.netPos = new Vector3(spawn.x, 0, spawn.z);
            All.Add(o);
            Color outfit = Kimlik.OutfitColor(p.outfit);
            o.body = Insan.Spawn("Remy", root.transform.position, root.transform.rotation, root.transform);
            if (o.body)
            {
                if (o.body.anim) o.body.anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                // iş kıyafeti: üst ve alt seçilen renkte
                foreach (var r in o.body.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.materials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        string n = mats[i].name.ToLowerInvariant();
                        if (n.Contains("top")) mats[i].SetColor("_BaseColor", Color.Lerp(Color.white, outfit, 0.9f) * 1.25f);
                        else if (n.Contains("bottom")) mats[i].SetColor("_BaseColor", Color.Lerp(Color.white, outfit * 0.55f, 0.85f));
                    }
                    r.materials = mats;
                }
            }
            else
            {
                var suit = new Material(A.toolDark); suit.SetColor("_BaseColor", outfit); suit.SetFloat("_Smoothness", 0.15f);
                var skin = new Material(A.toolDark); skin.SetColor("_BaseColor", Kimlik.SkinColor(p.skin));
                P(root.transform, PrimitiveType.Capsule, new Vector3(0, 1.05f, 0), new Vector3(0.48f, 0.42f, 0.32f), suit);
                P(root.transform, PrimitiveType.Capsule, new Vector3(-0.12f, 0.42f, 0), new Vector3(0.17f, 0.42f, 0.17f), suit);
                P(root.transform, PrimitiveType.Capsule, new Vector3(0.12f, 0.42f, 0), new Vector3(0.17f, 0.42f, 0.17f), suit);
                P(root.transform, PrimitiveType.Sphere, new Vector3(0, 1.62f, 0), new Vector3(0.23f, 0.26f, 0.24f), skin);
            }
            // yürünemeyen gövde (bakış ışınları ve aletler içinden geçer)
            var cap = root.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, 0.9f, 0); cap.height = 1.8f; cap.radius = 0.28f;

            // basınçlı yıkama tabancası ve köpük lansı: askıdaki ve çıraktaki ile aynı model
            o.gun = new GameObject("Tabanca").transform; o.gun.SetParent(root.transform, false);
            var g0 = new GameObject("Govde").transform; g0.SetParent(o.gun, false); g0.localPosition = new Vector3(0, 0.075f, 0.045f);
            Tabanca.Build(g0, A, false, 0.72f, true, out o.tips[0], out o.inlets[0]);
            o.foamGun = new GameObject("KopukLansi").transform; o.foamGun.SetParent(root.transform, false);
            var g1 = new GameObject("Govde").transform; g1.SetParent(o.foamGun, false); g1.localPosition = new Vector3(0, 0.075f, 0.045f);
            Tabanca.Build(g1, A, true, 0f, true, out o.tips[1], out o.inlets[1]);
            // jant spreyi şişesi
            o.bottle = new GameObject("Sise").transform; o.bottle.SetParent(root.transform, false);
            P(o.bottle, PrimitiveType.Cylinder, new Vector3(0, -0.07f, 0), new Vector3(0.08f, 0.09f, 0.08f), A.carTaillamp);
            P(o.bottle, PrimitiveType.Cube, new Vector3(0, 0.04f, 0.03f), new Vector3(0.045f, 0.045f, 0.11f), A.toolDark);
            // eldiven / havlu / ped
            var pd = P(root.transform, PrimitiveType.Cube, Vector3.zero, new Vector3(0.13f, 0.05f, 0.2f), A.mitt);
            pd.name = "Ped"; o.pad = pd.transform; o.padR = pd.GetComponent<Renderer>();

            // püskürtme
            o.sprayT = new GameObject("Puskurtme").transform; o.sprayT.SetParent(root.transform, false);
            o.water = MakePS(o.sprayT, A.waterParticle, 0.03f, 12f, 0.4f, 0.3f, 7f, new Color(0.9f, 0.95f, 1f, 0.5f), true);
            o.foam = MakePS(o.sprayT, A.foamParticle, 0.07f, 7f, 0.9f, 0.5f, 10f, new Color(1, 1, 1, 0.9f), false);
            o.sprayA = AudioFx.Loop3D(o.sprayT.gameObject, AudioFx.Spray, 1.5f, 22f); o.sprayA.volume = 0;
            o.foamA = AudioFx.Loop3D(o.sprayT.gameObject, AudioFx.Foam, 1.5f, 18f); o.foamA.volume = 0;

            // ad etiketi
            var tag = new GameObject("Ad"); tag.transform.SetParent(root.transform, false); tag.transform.localPosition = new Vector3(0, 2.05f, 0);
            var tm = tag.AddComponent<TextMesh>(); tm.font = A.font; tm.fontSize = 64; tm.characterSize = 0.018f; tm.anchor = TextAnchor.MiddleCenter;
            tm.text = p.name; tm.color = Color.Lerp(outfit, Color.white, 0.55f);
            tag.GetComponent<MeshRenderer>().sharedMaterial = Text3DMaterials.For(A.font);
            o.tagT = tag.transform;

            foreach (Transform t in new[] { o.gun, o.foamGun, o.bottle, o.pad }) t.gameObject.SetActive(false);
            foreach (var c in root.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = 2;
            return o;
        }

        static ParticleSystem MakePS(Transform parent, Material mat, float size, float speed, float life, float gravity, float angle, Color col, bool stretch)
        {
            var go = new GameObject("PS"); go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startLifetime = life; main.startSpeed = speed; main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
            main.gravityModifier = gravity; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startColor = col; main.playOnAwake = false; main.maxParticles = 2000;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = angle; sh.radius = 0.006f;
            var em = ps.emission; em.rateOverTime = 0;
            var c = ps.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.lifetimeLoss = 0.8f; c.bounce = 0.1f; c.quality = ParticleSystemCollisionQuality.Low;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat;
            r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard; if (stretch) r.velocityScale = 0.03f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        // ---------- ağ ----------
        /// Bu bilgisayardaki oyuncunun durumu
        public static void WriteLocal(Pack p)
        {
            var pc = PlayerController.I; var tc = ToolController.I;
            p.V(pc.transform.position); p.W.Write(pc.transform.eulerAngles.y); p.H(pc.Pitch);
            p.W.Write((byte)tc.tool);
            byte f = 0;
            if (tc.InHand) f |= 1; if (tc.Firing) f |= 2; if (pc.Crouching) f |= 4; if (tc.Contact) f |= 8; if (tc.holstered) f |= 16;
            p.W.Write(f);
            p.W.Write((sbyte)(tc.HoseBay ? tc.HoseBay.index : -1));
            p.V(tc.AimPoint);
            var n = tc.AimNormal;
            p.W.Write((sbyte)Mathf.RoundToInt(Mathf.Clamp(n.x, -1, 1) * 127)); p.W.Write((sbyte)Mathf.RoundToInt(Mathf.Clamp(n.y, -1, 1) * 127)); p.W.Write((sbyte)Mathf.RoundToInt(Mathf.Clamp(n.z, -1, 1) * 127));
        }

        public void Read(BinaryReader r)
        {
            netPos = r.V(); netYaw = r.ReadSingle(); pitch = r.H();
            tool = (ToolType)r.ReadByte();
            byte f = r.ReadByte();
            inHand = (f & 1) != 0; firing = (f & 2) != 0; crouch = (f & 4) != 0; contact = (f & 8) != 0; holstered = (f & 16) != 0;
            hoseBayI = r.ReadSByte();
            aim = r.V();
            aimN = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f;
            if (!got) { got = true; transform.position = netPos; transform.rotation = Quaternion.Euler(0, netYaw, 0); }
        }

        // ---------- görünüm ----------
        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 before = transform.position;
            float k = 1f - Mathf.Exp(-dt * 14f);
            transform.position = Vector3.Lerp(transform.position, netPos, k);
            if ((transform.position - netPos).sqrMagnitude > 25f) transform.position = netPos;   // ışınlandı
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, netYaw, 0), 1f - Mathf.Exp(-dt * 12f));
            float v = new Vector3(transform.position.x - before.x, 0, transform.position.z - before.z).magnitude / Mathf.Max(dt, 1e-4f);
            vSmooth = Mathf.Lerp(vSmooth, v, Mathf.Clamp01(dt * 8f));

            bool hose = inHand && ToolController.IsHose(tool);
            bool hand = inHand && (tool == ToolType.Mitt || tool == ToolType.Towel || tool == ToolType.Wax || tool == ToolType.Clay);
            gun.gameObject.SetActive(inHand && tool == ToolType.Pressure);
            foamGun.gameObject.SetActive(inHand && tool == ToolType.Foam);
            bottle.gameObject.SetActive(inHand && tool == ToolType.Chem);
            pad.gameObject.SetActive(hand);
            if (hand)
            {
                var A = GameAssets.I;
                padR.sharedMaterial = tool == ToolType.Towel ? A.towel : tool == ToolType.Wax ? A.waxPad : tool == ToolType.Clay ? A.toolYellow : A.mitt;
            }

            if (body)
            {
                body.Drive(vSmooth);
                body.Upper(hose);
                if (hand && contact && firing)
                {
                    scrubT += dt;
                    Vector3 side = Vector3.Cross(Vector3.up, (aim - transform.position).normalized);
                    var target = aim + aimN * 0.035f + Vector3.up * Mathf.Sin(scrubT * 6f) * 0.03f + side * Mathf.Cos(scrubT * 7f) * 0.05f;
                    body.handTarget = target; body.handWeight = Mathf.MoveTowards(body.handWeight, 0.9f, dt * 3f);
                }
                else body.handWeight = Mathf.MoveTowards(body.handWeight, 0f, dt * 3f);
                // baş bakışın yönüne döner: alet eldeyse nişan noktasına
                Vector3 look = transform.position + Vector3.up * 1.6f + Quaternion.Euler(pitch, netYaw, 0) * Vector3.forward * 3f;
                body.lookAt = inHand && (firing || contact) ? aim : look;
            }

            // püskürtme
            bool sprayOn = firing && inHand && (tool == ToolType.Pressure || tool == ToolType.Foam || tool == ToolType.Chem);
            var em = water.emission; em.rateOverTime = sprayOn && tool != ToolType.Foam ? (tool == ToolType.Chem ? 120 : 600) : 0;
            var em2 = foam.emission; em2.rateOverTime = sprayOn && tool == ToolType.Foam ? 380 : 0;
            sprayA.volume = Mathf.MoveTowards(sprayA.volume, sprayOn && tool == ToolType.Pressure ? 0.45f : sprayOn && tool == ToolType.Chem ? 0.15f : 0f, dt * 3f);
            foamA.volume = Mathf.MoveTowards(foamA.volume, sprayOn && tool == ToolType.Foam ? 0.4f : 0f, dt * 3f);

            // ad etiketi kameraya baksın
            var cam = PlayerController.I ? PlayerController.I.cam : Camera.main;
            if (cam && tagT) tagT.rotation = Quaternion.LookRotation(tagT.position - cam.transform.position);

            // taşıdığı koli
            if (carried)
            {
                var hp = transform.position + transform.forward * 0.55f + Vector3.up * 1.05f;
                carried.transform.position = Vector3.Lerp(carried.transform.position, hp, Mathf.Clamp01(dt * 15f));
                carried.transform.rotation = Quaternion.Slerp(carried.transform.rotation, transform.rotation, Mathf.Clamp01(dt * 15f));
            }
        }

        /// Aletleri sağ ele yerleştirir (animasyon ve IK uygulandıktan sonra)
        void LateUpdate()
        {
            Transform rh = body ? body.Bone(HumanBodyBones.RightHand) : null, lh = body ? body.Bone(HumanBodyBones.LeftHand) : null;
            Vector3 handPos = rh ? rh.position : transform.position + transform.right * 0.25f + Vector3.up * 1.05f + transform.forward * 0.25f;
            Vector3 carryDir = (transform.forward * 0.55f + Vector3.down * 0.25f).normalized;
            Transform active = gun.gameObject.activeSelf ? gun : foamGun.gameObject.activeSelf ? foamGun : bottle.gameObject.activeSelf ? bottle : null;
            if (active)
            {
                Vector3 toAim = aim - handPos;
                Vector3 hands = lh && rh ? lh.position - rh.position : carryDir;
                Vector3 dir = active == bottle ? toAim : Vector3.Slerp(carryDir, hands.sqrMagnitude > 1e-4f ? hands.normalized : carryDir, body ? body.UpperWeight : 1f);
                // nişan alırken lans hedefe doğru döner
                if (firing && toAim.sqrMagnitude > 0.01f) dir = Vector3.Slerp(dir.normalized, toAim.normalized, 0.6f);
                if (dir.sqrMagnitude < 1e-4f) dir = transform.forward;
                active.position = handPos;
                active.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                var tip = active == gun ? tips[0] : active == foamGun ? tips[1] : bottle;
                sprayT.position = tip.position + (active == bottle ? active.forward * 0.1f : Vector3.zero);
                Vector3 to = aim - sprayT.position;
                sprayT.rotation = Quaternion.LookRotation(to.sqrMagnitude > 1e-4f ? to.normalized : active.forward);
            }
            if (pad.gameObject.activeSelf)
            {
                var mid = body ? body.Bone(HumanBodyBones.RightMiddleProximal) : null;
                Vector3 f = mid && rh ? mid.position - rh.position : transform.forward * 0.1f;
                pad.position = handPos + f * 0.9f;
                Vector3 nrm = aimN.sqrMagnitude > 0.1f ? aimN : Vector3.up;
                if (f.sqrMagnitude > 1e-6f) pad.rotation = Quaternion.LookRotation(f.normalized, nrm);
            }
        }
    }
}
