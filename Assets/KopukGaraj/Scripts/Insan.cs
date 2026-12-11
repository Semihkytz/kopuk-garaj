using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    /// Mixamo insanı (Resources/Insanlar): ortak denetleyiciyle yürür, bekler, oturur, telefonuna bakar.
    /// Yol noktalarını kendisi izleyebilir ya da başka bir betik onu taşıyıp yalnızca animasyonunu sürebilir.
    public class Insan : MonoBehaviour
    {
        public Animator anim;
        public string State { get; private set; } = "";
        public bool Moving => path.Count > 0;
        public bool Sliding => slideT < 1f;
        /// Bu yürüyüşte geçilen yol noktası sayısı
        public int Passed { get; private set; }
        /// Yuru klibinin adım hızı (m/s): yürüme hızına göre animasyon hızlandırılır, ayak kaymaz
        public const float WalkClipSpeed = 1.25f;

        float speed = 1.35f;
        readonly List<Vector3> path = new List<Vector3>();
        System.Action onArrive;
        Vector3? face;
        string idle = "Bekle";
        Vector3 slideFrom, slideTo; float slideT = 1f, slideDur = 0.5f; System.Action onSlide;
        int upperLayer = -1; float upperW, upperTarget;

        // sağ el ve baş IK (çırak eldivenle silerken ve araca bakarken)
        [System.NonSerialized] public Vector3 handTarget;
        [System.NonSerialized] public float handWeight;
        [System.NonSerialized] public Vector3? lookAt;

        static GameObject[] prefabs;
        public static GameObject Prefab(string name)
        {
            if (prefabs == null) prefabs = Resources.LoadAll<GameObject>("Insanlar");
            return System.Array.Find(prefabs, p => p.name == name);
        }

        public static Insan Spawn(string name, Vector3 pos, Quaternion rot, Transform parent = null)
        {
            var pf = Prefab(name); if (!pf) return null;
            var go = Instantiate(pf, pos, rot, parent);
            go.name = "Insan_" + name;
            var h = go.AddComponent<Insan>();
            h.anim = go.GetComponent<Animator>();
            if (h.anim) { h.upperLayer = h.anim.GetLayerIndex("UstGovde"); h.anim.Update(0); }
            h.Play("Bekle", 0);
            return h;
        }

        public Transform Bone(HumanBodyBones b) => anim && anim.isHuman ? anim.GetBoneTransform(b) : null;

        public void Play(string s, float fade = 0.25f)
        {
            if (State == s || !anim) return;
            State = s;
            if (s != "Yuru") anim.speed = 1f;
            // bekleme döngüleri rastgele yerden başlasın: aynı anda bekleyenler senkron hareket etmesin
            float start = s == "Mesaj" ? Random.Range(0f, 18f) : s == "Bekle" || s == "Otur" ? Random.Range(0f, 3f) : 0f;
            if (fade <= 0) anim.PlayInFixedTime(s, 0, start);
            else anim.CrossFadeInFixedTime(s, fade, 0, start);
        }

        /// Yürümüyorken oynatılacak bekleme animasyonu
        public void SetIdle(string s)
        {
            if (idle == s) return;
            idle = s;
            if (!Moving && !Sliding && State != "Yuru") Play(s, 0.35f);
        }

        /// Üst gövde katmanı (lans tutma duruşu): 0 kapalı, 1 açık
        public void Upper(bool on) { upperTarget = on ? 1f : 0f; }
        /// Üst gövde (lans tutma) katmanının şu anki ağırlığı
        public float UpperWeight => upperW;

        public void WalkTo(IList<Vector3> pts, System.Action done = null, float spd = 1.35f)
        {
            path.Clear(); Passed = 0;
            foreach (var p in pts) path.Add(new Vector3(p.x, transform.position.y, p.z));
            onArrive = done; speed = spd; face = null;
            if (path.Count == 0) { var a = onArrive; onArrive = null; a?.Invoke(); }
        }

        public void Stop() { path.Clear(); onArrive = null; Play(idle, 0.3f); }

        public void Face(Vector3 dir) { dir.y = 0; face = dir.sqrMagnitude > 1e-4f ? dir.normalized : (Vector3?)null; }

        /// Başka bir betik taşırken animasyonu hıza göre seçer
        public void Drive(float v)
        {
            if (v > 0.12f) { Play("Yuru", 0.2f); anim.speed = Mathf.Clamp(v / WalkClipSpeed, 0.55f, 1.6f); }
            else Play(idle, 0.3f);
        }

        /// Banka oturur: arkasını dönüp oturma yerine kayarken oturma animasyonuna geçer
        public void SitAt(Vector3 seat, Vector3 faceDir, System.Action done = null)
        {
            Face(faceDir);
            idle = "Otur";
            Play("Otur", 0.55f);
            Slide(seat, 0.6f, done);
        }

        /// Kalkar ve verilen noktaya adım atar
        public void StandUp(Vector3 to, System.Action done = null)
        {
            idle = "Bekle";
            Play("Bekle", 0.45f);
            Slide(to, 0.55f, done);
        }

        void Slide(Vector3 to, float dur, System.Action done)
        {
            slideFrom = transform.position; slideTo = new Vector3(to.x, transform.position.y, to.z);
            slideT = 0; slideDur = dur; onSlide = done;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (anim && upperLayer >= 0)
            {
                upperW = Mathf.MoveTowards(upperW, upperTarget, dt * 3f);
                anim.SetLayerWeight(upperLayer, upperW);
            }
            if (slideT < 1f)
            {
                slideT = Mathf.Min(1f, slideT + dt / slideDur);
                transform.position = Vector3.Lerp(slideFrom, slideTo, Mathf.SmoothStep(0, 1, slideT));
                if (slideT >= 1f) { var a = onSlide; onSlide = null; a?.Invoke(); }
            }
            if (path.Count > 0)
            {
                Play("Yuru", 0.2f);
                anim.speed = speed / WalkClipSpeed;
                float step = speed * dt;
                Vector3 p = transform.position;
                while (path.Count > 0 && step > 0)
                {
                    Vector3 d = path[0] - p; d.y = 0;
                    float dist = d.magnitude;
                    if (dist <= step) { p = new Vector3(path[0].x, p.y, path[0].z); step -= dist; path.RemoveAt(0); Passed++; }
                    else { p += d / dist * step; step = 0; }
                }
                transform.position = p;
                if (path.Count > 0)
                {
                    Vector3 d = path[0] - p; d.y = 0;
                    if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 320f * dt);
                }
                else
                {
                    anim.speed = 1f; Play(idle, 0.3f);
                    var a = onArrive; onArrive = null; a?.Invoke();
                }
            }
            else if (face.HasValue)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face.Value), 260f * dt);
        }

        void OnAnimatorIK(int layer)
        {
            if (!anim || layer != 0) return;
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, handWeight);
            anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 0);
            if (handWeight > 0) anim.SetIKPosition(AvatarIKGoal.RightHand, handTarget);
            if (lookAt.HasValue) { anim.SetLookAtWeight(0.8f, 0.15f, 0.75f, 0f, 0.6f); anim.SetLookAtPosition(lookAt.Value); }
            else anim.SetLookAtWeight(0);
        }
    }
}
