using System.Collections;
using System.IO;
using UnityEngine;

namespace KopukGaraj
{
    /// Yalnızca "-arabaturu <klasör>" parametresiyle çalışır: her araba modelini sırayla kirli hâlde bölmeye alır,
    /// önden ve yandan ekran görüntüsü çeker, ölçülerini yazar ve kapanır. Normal oyunda hiçbir etkisi yoktur.
    public class CarTour : MonoBehaviour
    {
        string dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-arabaturu") { Application.runInBackground = true; PlayerController.Scripted = true; var go = new GameObject("CarTour"); DontDestroyOnLoad(go); go.AddComponent<CarTour>().dir = args[i + 1]; }
        }

        void Log(string s) { Debug.Log("[ARABATURU] " + s); File.AppendAllText(Path.Combine(dir, "log.txt"), s + "\n"); }

        IEnumerator Shot(string name)
        {
            UIManager.I.ClearToast();
            yield return null;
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

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "log.txt"), "");
            yield return new WaitForSeconds(1.5f);
            yield return Shot("00_ana_menu");
            var gm = GameManager.I;
            gm.NewGame();
            UIManager.I.StartGame();
            gm.clock = 11 * 60;   // dükkân kapalı kalır: araya kendiliğinden müşteri girmesin
            var bay = gm.bays[0];
            var ids = CarFactory.ModelIds;
            Log($"{ids.Length} model: {string.Join(", ", ids)}");
            for (int i = 0; i < ids.Length; i++)
            {
                CarFactory.NextModel = ids[i];
                gm.DebugSpawn(0, 0);
                Time.timeScale = 6f;
                float t0 = Time.realtimeSinceStartup;
                CarAgent car = null;
                while (Time.realtimeSinceStartup - t0 < 90f)
                {
                    car = bay.car;
                    if (car && car.state == CarAgent.State.InBay) break;
                    yield return null;
                }
                Time.timeScale = 1f;
                if (!car || car.state != CarAgent.State.InBay) { Log($"HATA: {ids[i]} bölmeye girmedi"); continue; }
                if (car.typeName != CarFactory.DisplayName(ids[i])) Log($"HATA: {ids[i]} beklenirken {car.typeName} geldi");
                car.patience = 1e6f;
                var m = car.wash.Measure();
                Log($"{ids[i]}: {car.typeName}, {car.colorName}, boy {car.length:0.00} en {car.width:0.00} yükseklik {car.height:0.00}, temizlik {m.clean:0.00}");
                Vector3 c = car.transform.position;
                Place(c + new Vector3(1.2f, 0, -3.6f), -18, 24); yield return new WaitForSeconds(0.6f);
                yield return Shot($"{i + 1:00}_{ids[i]}_on");
                Place(c + new Vector3(2.9f, 0, 0.4f), -95, 20); yield return new WaitForSeconds(0.4f);
                yield return Shot($"{i + 1:00}_{ids[i]}_yan");
                gm.Deliver(bay);
                Place(c + new Vector3(2.9f, 0, -6f), 0, 0);
            }
            Log("TAMAM");
            yield return new WaitForSeconds(0.5f);
            Application.Quit(0);
        }
    }
}
