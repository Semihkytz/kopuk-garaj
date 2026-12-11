using UnityEngine;
using UnityEngine.InputSystem;

namespace KopukGaraj
{
    /// Birinci şahıs oyuncu: yürüme, koşma, çömelme, fareyle bakma, E ile etkileşim, koli taşıma.
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController I;
        public Camera cam;
        /// Otomatik test ve mağaza çekimlerinde gerçek fare ve klavye yok sayılır
        public static bool Scripted;
        public Transform holdPoint;
        public float sensitivity = 0.11f;
        public SupplyBox carried;
        public Interactable focus;
        public bool Crouching { get; private set; }
        /// Bakışın yukarı-aşağı açısı (ortak oyunda başkalarına gönderilir)
        public float Pitch => pitch;
        /// Otomatik test için: klavye yerine yürüme yönü (x: sağ, y: ileri)
        public Vector2 debugMove;

        CharacterController cc;
        float yaw, pitch, vy, eye = 1.65f, bobT;

        void Awake()
        {
            I = this;
            cc = GetComponent<CharacterController>();
            // aşağı bakınca bakış ışını oyuncunun kendi kapsülüne çarpmasın
            gameObject.layer = 2; // Ignore Raycast
            yaw = transform.eulerAngles.y;
        }

        bool Blocked => !GameManager.I.started || (UIManager.I && UIManager.I.ModalOpen);

        void Update()
        {
            var kb = Keyboard.current; var ms = Mouse.current;
            if (kb == null || ms == null) return;
            if (Blocked)
            {
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                focus = null;
                return;
            }
            if (Cursor.lockState != CursorLockMode.Locked && ms.leftButton.wasPressedThisFrame && !UIManager.I.PointerOverUI)
            {
                Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            }
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            if ((locked || ms.rightButton.isPressed) && !Scripted)
            {
                Vector2 d = ms.delta.ReadValue() * GameSettings.Sensitivity;
                if (GameSettings.InvertY) d.y = -d.y;
                yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -85f, 85f);
            }
            transform.rotation = Quaternion.Euler(0, yaw, 0);

            // hareket
            Vector2 mv = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) mv.y += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) mv.y -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mv.x += 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mv.x -= 1;
            if (kb.cKey.wasPressedThisFrame && !Scripted) Crouching = !Crouching;
            if (Scripted) mv = debugMove;
            bool run = kb.leftShiftKey.isPressed && !Crouching;
            float speed = Crouching ? 1.6f : (run ? 5.2f : 3.0f);
            Vector3 move = (transform.forward * mv.y + transform.right * mv.x);
            if (move.sqrMagnitude > 1) move.Normalize();
            vy = cc.isGrounded ? -1f : vy - 9.8f * Time.deltaTime;
            cc.Move((move * speed + Vector3.up * vy) * Time.deltaTime);
            // elindeki tabanca hortumla bölmeye bağlı: hortum bölmenin dışına yetmez
            var tcl = ToolController.I;
            if (tcl && tcl.HoseBay)
            {
                Vector3 now = transform.position, lim = Hortum.Clamp(tcl.HoseBay, now);
                if ((lim - now).sqrMagnitude > 1e-6f)
                {
                    cc.Move(lim - now);
                    UIManager.I.Hint("leash", "Hortum buraya kadar yetiyor. Bölmeden çıkmak için X ile tabancayı bırak ya da askıya as.", 8, true);
                }
            }

            // çömelme: kapsül ve göz yüksekliği
            float targetH = Crouching ? 1.15f : 1.8f;
            cc.height = Mathf.MoveTowards(cc.height, targetH, Time.deltaTime * 3f);
            cc.center = new Vector3(0, cc.height / 2f, 0);
            eye = Mathf.MoveTowards(eye, Crouching ? 1.0f : 1.65f, Time.deltaTime * 3f);
            if (move.sqrMagnitude > 0.01f && cc.isGrounded)
            {
                float prev = bobT;
                bobT += Time.deltaTime * (run ? 13f : Crouching ? 6f : 9f);
                if (Mathf.Floor(bobT / Mathf.PI) != Mathf.Floor(prev / Mathf.PI)) Step(run);
            }
            else bobT = 0;
            bool sway = GameSettings.CameraSway;
            cam.transform.localPosition = new Vector3(0, eye + (sway ? Mathf.Sin(bobT) * 0.018f : 0), 0);

            // sarsıntı: basınçlı yıkamanın titreşimi ve tetik tepmesi (ayarlardan kapatılabilir)
            float tr = sway ? Mathf.Max(trauma, sustain) : 0; sustain = 0;
            trauma = Mathf.MoveTowards(trauma, 0, Time.deltaTime * 1.8f);
            kick = Mathf.Lerp(kick, 0, Time.deltaTime * 10f);
            float s = tr * tr, tt = Time.time * 28f;
            cam.transform.localRotation = Quaternion.Euler(
                pitch - kick + (Mathf.PerlinNoise(tt, 1.3f) - 0.5f) * 5f * s,
                (Mathf.PerlinNoise(4.7f, tt) - 0.5f) * 5f * s,
                (Mathf.PerlinNoise(tt, 9.1f) - 0.5f) * 3f * s);

            // etkileşim
            focus = null;
            if (Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, 2.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                var it = hit.collider.GetComponentInParent<Interactable>();
                if (it && it != carried) focus = it;
            }
            if (kb.eKey.wasPressedThisFrame && focus && !focus.Holdable) { AudioFx.Play("click", 0.5f); focus.Interact(this); }
            if (focus && focus.Holdable && kb.eKey.isPressed) focus.Hold(this, Time.deltaTime);
            if (kb.qKey.wasPressedThisFrame) Drop();

            if (carried)
            {
                carried.transform.position = Vector3.Lerp(carried.transform.position, holdPoint.position, Time.deltaTime * 20f);
                carried.transform.rotation = Quaternion.Slerp(carried.transform.rotation, Quaternion.Euler(0, yaw, 0), Time.deltaTime * 20f);
            }
        }

        float trauma, sustain, kick;
        /// Tek seferlik sarsıntı (0-1)
        public void Impulse(float amount, float kickDeg = 0) { trauma = Mathf.Min(1f, trauma + amount); kick += kickDeg; }
        /// Bu kare boyunca süren titreşim (0-1)
        public void Shake(float amount) { sustain = Mathf.Max(sustain, amount); }

        /// Ayak sesi: kuru betonda tok, ıslak zeminde şapırtılı
        void Step(bool run)
        {
            var gm = GameManager.I; Vector3 p = transform.position;
            bool inside = Mathf.Abs(p.x) < Layout.HalfX && Mathf.Abs(p.z) < Layout.HalfZ;
            bool nearBay = false;
            foreach (float bx in Layout.BayX) if (Mathf.Abs(p.x - bx) < 3.6f && Mathf.Abs(p.z) < 7.5f) nearBay = true;
            bool wet = inside ? nearBay && gm.floorWet > 0.3f : gm.Weather.rain;
            float vol = Crouching ? 0.14f : run ? 0.5f : 0.3f;
            AudioFx.PlayAt(AudioFx.Footstep(wet, Random.Range(0, 4)), p + Vector3.up * 0.05f, vol, Random.Range(0.92f, 1.08f), 1f, 18f);
        }

        public void Carry(SupplyBox box)
        {
            carried = box;
            foreach (var c in box.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        public void Drop()
        {
            if (!carried) return;
            var b = carried; carried = null;
            Vector3 p = transform.position + transform.forward * 0.9f;
            b.transform.position = new Vector3(p.x, 0.2f, p.z);
            b.transform.rotation = Quaternion.Euler(0, yaw, 0);
            foreach (var c in b.GetComponentsInChildren<Collider>()) c.enabled = true;
            GameManager.I.boxes.Add(b);
            AudioFx.Play("thud", 0.6f);
            NetSync.BoxDropped(b);
        }

        public void Teleport(Vector3 pos, float yawDeg)
        {
            cc.enabled = false; transform.position = pos; cc.enabled = true;
            yaw = yawDeg; pitch = 0;
        }
    }
}
