using System.Collections;
using System.IO;
using UnityEngine;

namespace KopukGaraj
{
    /// Yalnızca "-autotest <klasör>" parametresiyle çalışır: oyunu kendi kendine oynar, ekran görüntüsü alır ve kapanır.
    /// Normal oyunda hiçbir etkisi yoktur.
    public class AutoTest : MonoBehaviour
    {
        string dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-autotest") { Application.runInBackground = true; PlayerController.Scripted = true; var go = new GameObject("AutoTest"); DontDestroyOnLoad(go); go.AddComponent<AutoTest>().dir = args[i + 1]; }
        }

        void Log(string s) { Debug.Log("[AUTOTEST] " + s); File.AppendAllText(Path.Combine(dir, "log.txt"), s + "\n"); }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
        }

        void Place(Vector3 pos, float yaw, float pitch)
        {
            var p = PlayerController.I;
            p.Teleport(pos, yaw);
            typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(p, pitch);
        }

        IEnumerator WaitInBay(Bay bay, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < timeout && !(bay.car && bay.car.state == CarAgent.State.InBay)) yield return null;
        }

        IEnumerator Pass(CarAgent car, ToolType tool, float seconds, float power, bool contact)
        {
            Vector3 c = car.transform.position;
            var st = new ToolStats();
            int steps = Mathf.RoundToInt(seconds / 0.05f);
            for (int i = 0; i < steps; i++)
            {
                if (!car.wash.RandomSurfacePoint(out var p, out var n)) break;
                Vector3 from = p + n * 1.2f + Vector3.up * 0.2f;
                Vector3 d = (p - from).normalized;
                if (Physics.Raycast(from, d, out var hit, 3f) && hit.collider.GetComponentInParent<CarAgent>() == car)
                    car.wash.Apply(tool, hit.point, contact ? -hit.normal : d, contact ? 0.2f : 0.35f, 0.05f, power, contact ? 1f : 0f, 0f, 0.35f, ref st);
                if (i % 25 == 0) yield return null;
            }
        }

        string M(CarAgent car)
        {
            var m = car.wash.Measure();
            return $"temizlik {m.clean:0.00}, köpük {m.foam:0.00}, ıslak {m.wet:0.00}, kireç {m.spots:0.000}, çizik {m.scratch:0.000}, cila {m.wax:0.00}, leke {m.stains:0.00} (kuş {m.bird:0.00} böcek {m.bug:0.00} reçine {m.sap:0.00})";
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "log.txt"), "");
            yield return new WaitForSeconds(1.5f);
            var gm = GameManager.I;
            gm.NewGame();
            gm.save.upg[Defs.UpClay] = 1;
            UIManager.I.StartGame();
            gm.clock = 11 * 60;
            yield return new WaitForSeconds(1f);
            Place(new Vector3(4f, 0, 22f), 200, 2); yield return new WaitForSeconds(0.5f);
            yield return Shot("01_avlu");

            // 1) iç ve dış yıkama: lekeler, kil bar, iç temizlik
            gm.ToggleOpen();
            gm.DebugSpawn(3);
            Time.timeScale = 4f;
            yield return WaitInBay(gm.bays[0], 60f);
            Time.timeScale = 1f;
            var car = gm.bays[0].car;
            if (!car || car.state != CarAgent.State.InBay) { Log("HATA: araç bölmeye girmedi"); Application.Quit(1); yield break; }
            Log($"Araç: {car.typeName} {car.colorName}, hizmet {Defs.Services[car.service].name}, lekeler: kuş {car.wash.HasStain(1)} böcek {car.wash.HasStain(2)} reçine {car.wash.HasStain(3)}");
            Log("Başlangıç: " + M(car));
            Vector3 c = car.transform.position;
            Place(c + new Vector3(1.0f, 0, -3.4f), -16, 26); yield return new WaitForSeconds(0.6f);
            yield return Shot("02_lekeler_on");
            Place(c + new Vector3(2.6f, 0, 0.6f), -95, 30); yield return new WaitForSeconds(0.4f);
            yield return Shot("03_lekeler_yan");

            // his testi: yakından ve uzaktan basınçlı su, sonra köpük
            var tc = ToolController.I;
            tc.SetTool(ToolType.Pressure);
            Place(c + new Vector3(1.9f, 0, 0.3f), -90, 30); yield return new WaitForSeconds(0.3f);
            tc.debugFire = true; yield return new WaitForSeconds(1.2f);
            Log("Yakından jet: " + tc.AudioDebug());
            yield return Shot("04a_jet_yakin");
            Place(c + new Vector3(3.4f, 0, -1.2f), -70, 16); yield return new WaitForSeconds(1.4f);
            Log("Uzaktan jet: " + tc.AudioDebug());
            yield return Shot("04b_jet_uzak");
            Place(c + new Vector3(2.9f, 0, 2.2f), -120, 48); yield return new WaitForSeconds(2.5f);
            Log("Zemine jet: " + tc.AudioDebug());
            yield return Shot("04c_zemin_akis");
            tc.SetTool(ToolType.Foam); yield return new WaitForSeconds(1.2f);
            Log("Köpük lansı: " + tc.AudioDebug());
            tc.debugFire = false; tc.SetTool(ToolType.Pressure); yield return new WaitForSeconds(1.5f);
            Log("Tetik bırakıldı: " + tc.AudioDebug());
            Place(c + new Vector3(3.2f, 0, 2.6f), 230, 12);

            yield return Pass(car, ToolType.Pressure, 120, 2.6f, false);
            yield return Pass(car, ToolType.Chem, 30, 1, false);
            yield return Pass(car, ToolType.Foam, 50, 1.8f, false);
            gm.floorWet = 0.85f;
            for (int k = 0; k < 20; k++) car.wash.Simulate(1f, 0.45f);
            Log("Köpük bekletme sonrası: " + M(car));
            yield return Shot("04_kopuk");
            yield return Pass(car, ToolType.Mitt, 160, 1f, true);
            yield return Pass(car, ToolType.Clay, 160, 1f, true);
            Log("Eldiven + kil bar sonrası: " + M(car));
            yield return Pass(car, ToolType.Pressure, 140, 2.6f, false);
            yield return Pass(car, ToolType.Towel, 200, 1f, true);
            Log("Durulama + kurulama sonrası: " + M(car));
            foreach (var spot in car.GetComponentsInChildren<InteriorSpot>()) spot.Hold(PlayerController.I, 12f);
            Log($"İç temizlik: %{Mathf.RoundToInt(car.InteriorDone * 100)}");
            Place(c + new Vector3(3.4f, 0, -2.4f), 305, 12); yield return new WaitForSeconds(0.6f);
            yield return Shot("05_temiz");
            var r = gm.Evaluate(car);
            Log($"Değerlendirme: {r.stars} yıldız, ücret {r.pay}, bahşiş {r.tip}, yorum: {r.comment}");
            gm.Deliver(gm.bays[0]);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("06_sonuc");

            // 2) yağmurlu gün
            gm.save.weather = 2; gm.clock = 15 * 60;
            Place(new Vector3(-12f, 0, 24f), 165, 4); yield return new WaitForSeconds(3f);
            yield return Shot("07_yagmur");
            gm.save.weather = 0;

            // 3) çırak kendi başına yıkar
            gm.SetApprentice(true);
            Place(new Vector3(-7.5f, 0, 12.5f), 180, 8);
            gm.DebugSpawn(0);
            int servedBefore = gm.day.served;
            Time.timeScale = 4f;
            yield return WaitInBay(gm.bays[0], 60f);
            var acar = gm.bays[0].car; string lastM = "";
            float t0 = Time.realtimeSinceStartup; bool shot = false;
            while (Time.realtimeSinceStartup - t0 < 120f && gm.day.served == servedBefore)
            {
                if (acar && acar.state == CarAgent.State.InBay) lastM = M(acar);
                if (!shot && Time.realtimeSinceStartup - t0 > 8f) { Time.timeScale = 1f; Place(new Vector3(-7.5f, 0, 10.5f), 180, 10); yield return new WaitForSeconds(0.5f); yield return Shot("08_cirak"); Time.timeScale = 4f; shot = true; }
                yield return null;
            }
            Time.timeScale = 1f;
            if (gm.day.served > servedBefore) { var rv = gm.save.reviews[0]; Log($"Çırak teslim etti: {rv.stars} yıldız, yorum: {rv.text}"); Log("Çırağın son ölçümü: " + lastM); }
            else Log("HATA: çırak aracı teslim etmedi");

            UIManager.I.OpenPCTab(4);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("09_yorumlar");
            UIManager.I.OpenPCTab(3);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("10_personel");
            UIManager.I.ClosePC();

            // 4) duraklatma, ayarlar, kayıt yuvası ve ana menüye dönüş
            yield return new WaitForSeconds(0.3f);
            UIManager.I.Pause();
            yield return new WaitForSecondsRealtime(0.4f);
            Log($"Duraklatma: zaman ölçeği {Time.timeScale}, ses duraklatıldı {AudioListener.pause}");
            yield return Shot("11_duraklat");
            UIManager.I.OpenSettings();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("12_ayarlar");
            int q0 = GameSettings.Quality;
            GameSettings.Quality = 0; GameSettings.Apply(false);
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Log($"Düşük kalite: çözünürlük ölçeği {urp.renderScale}, gölge {urp.shadowDistance} m, {urp.shadowCascadeCount} kademe");
            GameSettings.Quality = q0; GameSettings.Apply(false);
            Log($"Kalite geri alındı: {GameSettings.QualityNames[q0]}, ölçek {urp.renderScale}, gölge {urp.shadowDistance} m");
            UIManager.I.Resume();
            float money = gm.save.money; int dayN = gm.save.day, served = gm.save.served;
            UIManager.I.ToMenu();
            yield return new WaitForSeconds(2f);
            var info = SaveSlots.Peek(0);
            Log($"Ana menüye dönüldü. Yuva 1: var {info.exists}, gün {info.day}, kasa {info.money}, yıkanan {info.served} (beklenen kasa {money}, gün {dayN}, yıkanan {served})");
            UIManager.I.OpenSlots();
            yield return new WaitForSeconds(0.4f);
            yield return Shot("13_kayitlar");
            GameManager.I.LoadSlot(0);
            UIManager.I.StartGame();
            yield return new WaitForSeconds(1f);
            bool ok = Mathf.Approximately(GameManager.I.save.money, money) && GameManager.I.save.served == served;
            Log(ok ? $"Yuva 1 yüklendi: kasa {GameManager.I.save.money}, yıkanan {GameManager.I.save.served}" : $"HATA: yüklenen kayıt farklı: kasa {GameManager.I.save.money}, yıkanan {GameManager.I.save.served}");
            yield return Shot("14_yuklendi");
            Log("TAMAM");
            Application.Quit(0);
        }
    }
}
