using System.Collections;
using System.IO;
using UnityEngine;

namespace KopukGaraj
{
    /// Yalnızca "-insantest <klasör>" parametresiyle çalışır: iki müşteri getirir, araçtan inip bekleme bankına
    /// yürümelerini, çırağın yıkamasını ve teslimde müşterinin aracına dönüp binmesini fotoğraflar, kapanır.
    public class InsanTest : MonoBehaviour
    {
        string dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-insantest") { Application.runInBackground = true; PlayerController.Scripted = true; var go = new GameObject("InsanTest"); DontDestroyOnLoad(go); go.AddComponent<InsanTest>().dir = args[i + 1]; }
        }

        void Log(string s) { Debug.Log("[INSANTEST] " + s); File.AppendAllText(Path.Combine(dir, "log.txt"), s + "\n"); }

        IEnumerator Shot(string name)
        {
            UIManager.I.ClearToast();
            yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
        }

        /// Oyuncuyu from noktasına koyup target'a baktırır
        void Look(Vector3 from, Vector3 target)
        {
            var p = PlayerController.I;
            Vector3 eye = from + Vector3.up * 1.65f, d = target - eye;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            p.Teleport(new Vector3(from.x, 0.05f, from.z), yaw);
            typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(p, pitch);
        }

        /// Bir insanın karşısına geçip ona bakar
        void Watch(Transform t, Vector3 offset, float h = 1.0f) { if (t) Look(t.position + offset, t.position + Vector3.up * h); }

        IEnumerator Until(System.Func<bool> cond, float realTimeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!cond() && Time.realtimeSinceStartup - t0 < realTimeout) yield return null;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "log.txt"), "");
            yield return new WaitForSeconds(1.5f);
            var gm = GameManager.I;
            gm.NewGame();
            gm.save.upg[Defs.UpBay2] = 1; gm.ApplyUpgrades();
            UIManager.I.StartGame();
            gm.clock = 11 * 60;
            Log($"İnsan modelleri: {Resources.LoadAll<GameObject>("Insanlar").Length}");
            Look(new Vector3(-7.5f, 0, -6f), new Vector3(-7.5f, 1, 0));   // 1. bölmede dur: çırak 2. bölmeyi alsın

            // 1) iki müşteri gelir, araçlarını bırakıp bekleme alanına yürür
            gm.DebugSpawn(0); gm.DebugSpawn(3);
            Time.timeScale = 4f;
            yield return Until(() => gm.bays[0].car && gm.bays[0].car.state == CarAgent.State.InBay, 60f);
            Time.timeScale = 1f;
            var car1 = gm.bays[0].car;
            if (!car1) { Log("HATA: 1. bölmeye araç gelmedi"); Application.Quit(1); yield break; }
            car1.patience = 1e6f;
            yield return new WaitForSeconds(1.1f);
            Log("İniş: " + Musteriler.Describe());
            var people = Musteriler.All;
            if (people.Count == 0) Log("HATA: müşteri araçtan inmedi");
            Vector3 door = Musteriler.Door(car1);
            Look(door + new Vector3(2.4f, 0, -2.6f), door + Vector3.up * 1.0f);
            yield return Shot("01_aractan_inis");
            yield return new WaitForSeconds(2.6f);
            people = Musteriler.All;
            if (people.Count > 0) { Watch(people[0].transform, people[0].transform.forward * 3.2f + Vector3.right * 0.8f, 1.1f); yield return Shot("02_yuruyor"); }
            Log("Yolda: " + Musteriler.Describe());

            // ikinci araç bölmeye girsin, herkes yerine otursun
            Time.timeScale = 3f;
            yield return Until(() => gm.bays[1].car && gm.bays[1].car.state == CarAgent.State.InBay, 40f);
            yield return Until(() => Musteriler.Count >= 2 && Musteriler.All.TrueForAll(h => !h.Moving && !h.Sliding), 30f);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(1.2f);
            Log("Bekleme alanı: " + Musteriler.Describe());
            Look(new Vector3(7.4f, 0, -3.9f), new Vector3(4.2f, 0.95f, -3.6f));
            yield return Shot("03_bekleme_alani");
            Look(new Vector3(5.9f, 0, 0.8f), new Vector3(4.3f, 0.8f, -3.8f));
            yield return Shot("04_bekleme_yakin");

            // 2) çırak 2. bölmedeki aracı yıkar (oyuncu 1. bölmede durur: çırak onun aracına dokunmaz)
            Look(new Vector3(-7.5f, 0, -6f), new Vector3(-7.5f, 1, 0));
            gm.SetApprentice(true);
            var ap = Apprentice.I;
            Log($"Çırak modeli: {(ap && ap.HasBody ? "Remy" : "YOK (ilkel gövde)")}");
            Time.timeScale = 2f;
            yield return Until(() => ap.HasCar, 30f);
            var car2 = gm.bays[1].car;
            Log("Çırağın aldığı araç: " + ap.Status);
            if (!car2 || !ap.Status.Contains(car2.customer)) Log("HATA: çırak 2. bölmedeki aracı almadı");
            yield return new WaitForSeconds(2f);
            Time.timeScale = 1f;
            Watch(ap.transform, ap.transform.forward * 2.6f + ap.transform.right * 1.4f, 1.1f);
            Log($"Çırak yolda: {ap.Status}, animasyon {ap.AnimState}, üst gövde {ap.UpperWeight:0.00}");
            yield return Shot("05_cirak_yolda");
            Time.timeScale = 2f;
            yield return Until(() => ap.IsSpraying, 40f);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.6f);
            {
                var t = ap.transform; Vector3 mid = (t.position + Vector3.up * 1.2f + ap.Aim) * 0.5f;
                Look(t.position + t.right * 2.3f - t.forward * 0.9f, mid);
            }
            yield return new WaitForSeconds(0.1f);
            Log($"Çırak püskürtüyor: {ap.Status}, animasyon {ap.AnimState}, üst gövde {ap.UpperWeight:0.00}, püskürtme {ap.IsSpraying}");
            if (!ap.IsSpraying) Log("HATA: çırak püskürtme anında yakalanamadı");
            yield return Shot("06_cirak_puskurtme");
            Time.timeScale = 5f;
            yield return Until(() => ap.IsScrubbing, 90f);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(1.2f);
            {
                var t = ap.transform;
                Look(t.position + t.right * 1.7f - t.forward * 0.7f, ap.Aim);
            }
            yield return new WaitForSeconds(0.1f);
            Log($"Çırak eldivenle: {ap.Status}, animasyon {ap.AnimState}, el IK {ap.HandWeight:0.00}, siliyor {ap.IsScrubbing}");
            if (!ap.IsScrubbing) Log("HATA: çırak eldivenle silerken yakalanamadı");
            yield return Shot("07_cirak_eldiven");

            // 3) 1. bölmedeki aracı teslim et: müşteri kalkar, aracına yürür, biner, araç çıkar
            int served0 = gm.day.served;
            float t0 = Time.time;
            gm.Deliver(gm.bays[0]);
            yield return new WaitForSeconds(0.9f);
            Log("Teslim sonrası: " + Musteriler.Describe());
            Look(new Vector3(7.0f, 0, -2.2f), new Vector3(4.4f, 1.0f, -3.8f));
            yield return Shot("08_kalkiyor");
            yield return new WaitForSeconds(5.5f);
            people = Musteriler.All;
            foreach (var h in people) if (h.Moving) { Watch(h.transform, h.transform.forward * 3.4f + Vector3.up * 0.0f, 1.1f); break; }
            yield return Shot("09_aracina_donuyor");
            Time.timeScale = 2f;
            yield return Until(() => !car1 || car1.Moving, 40f);
            Time.timeScale = 1f;
            Log(car1 && car1.Moving ? $"Müşteri aracına bindi, araç {Time.time - t0:0.0} sn sonra çıktı" : "HATA: araç çıkmadı");
            if (car1) { Look(car1.transform.position + new Vector3(3.2f, 0, -5.5f), car1.transform.position + Vector3.up * 0.8f); yield return Shot("10_arac_cikiyor"); }

            // 4) çırak teslim eder, ikinci müşteri de gider
            Time.timeScale = 6f;
            yield return Until(() => gm.day.served > served0 + 1 || gm.bays[1].car == null, 120f);
            yield return Until(() => Musteriler.Count == 0 && gm.cars.Count == 0, 60f);
            Time.timeScale = 1f;
            Log($"Çırak teslim etti: yıkanan {gm.day.served}, kalan müşteri {Musteriler.Count}, kalan araç {gm.cars.Count}");
            if (Musteriler.Count != 0) Log("HATA: müşteri kaldı: " + Musteriler.Describe());
            Watch(ap.transform, ap.transform.forward * 2.5f, 1.1f);
            yield return new WaitForSeconds(0.3f);
            Log($"Çırak boşta: {ap.Status}, animasyon {ap.AnimState}, üst gövde {ap.UpperWeight:0.00}, el IK {ap.HandWeight:0.00}, alet elinde {ap.ToolsOut}");
            if (ap.UpperWeight > 0.05f || ap.HandWeight > 0.05f || ap.ToolsOut) Log("HATA: çırak boşta ama aleti/pozu bırakmadı");
            yield return Shot("11_cirak_bosta");
            Log("TAMAM");
            yield return new WaitForSeconds(0.5f);
            Application.Quit(0);
        }
    }
}
