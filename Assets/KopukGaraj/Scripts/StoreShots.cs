using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace KopukGaraj
{
    /// Yalnızca "-steamshots <klasör>" parametresiyle çalışır: mağaza sayfası için sahneleri kurar,
    /// oyun içi (arayüzlü) ekran görüntüleri ve arayüzsüz 4K tanıtım görselleri çeker, sonra kapanır.
    /// Kamera konumları klasördeki "kamera.txt" ile derlemeden değiştirilebilir: "anahtar = x y z" ya da "anahtar = sayı".
    public class StoreShots : MonoBehaviour
    {
        string dir;
        readonly Dictionary<string, float[]> over = new Dictionary<string, float[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-steamshots")
                {
                    Application.runInBackground = true; PlayerController.Scripted = true;
                    var go = new GameObject("StoreShots"); DontDestroyOnLoad(go);
                    go.AddComponent<StoreShots>().dir = args[i + 1];
                }
        }

        void Log(string s) { Debug.Log("[STEAM] " + s); File.AppendAllText(Path.Combine(dir, "log.txt"), s + "\n"); }

        void LoadOverrides()
        {
            var f = Path.Combine(dir, "kamera.txt");
            if (!File.Exists(f)) return;
            foreach (var line in File.ReadAllLines(f))
            {
                int eq = line.IndexOf('=');
                if (eq < 0 || line.TrimStart().StartsWith("#")) continue;
                var parts = line.Substring(eq + 1).Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
                var v = new float[parts.Length];
                for (int k = 0; k < parts.Length; k++) float.TryParse(parts[k], NumberStyles.Float, CultureInfo.InvariantCulture, out v[k]);
                over[line.Substring(0, eq).Trim()] = v;
            }
            Log($"kamera.txt: {over.Count} değer");
        }
        Vector3 V(string key, Vector3 def) => over.TryGetValue(key, out var v) && v.Length >= 3 ? new Vector3(v[0], v[1], v[2]) : def;
        float F(string key, float def) => over.TryGetValue(key, out var v) && v.Length >= 1 ? v[0] : def;

        // ---------- çekim yardımcıları ----------
        IEnumerator Shot(string name)
        {
            UIManager.I.ClearToast();
            // fare kilitli değilse ortada "ekrana tıkla" ipucu çıkıyor
            if (!UIManager.I.ModalOpen) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
            Log("çekildi: " + name);
        }

        /// Arayüzsüz görsel: oyuncunun kamerasını istenen yere taşır, aletleri gizler ve doku üzerine çizer.
        /// (Ayrı bir kamera aracın kir/köpük katmanını çizmediği için oyuncu kamerası kullanılır.)
        IEnumerator Art(string name, Vector3 pos, Vector3 look, float fov, int w = 3840, int h = 2160)
        {
            var pc = PlayerController.I; var cam = pc.cam; var tc = ToolController.I;
            pc.enabled = false; tc.enabled = false;
            var models = (GameObject[])typeof(ToolController).GetField("models", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(tc);
            var was = new bool[models.Length];
            for (int i = 0; i < models.Length; i++) { was[i] = models[i].activeSelf; models[i].SetActive(false); }
            var lp = cam.transform.localPosition; var lr = cam.transform.localRotation; float f0 = cam.fieldOfView;
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
            cam.fieldOfView = fov;
            var rt = new RenderTexture(w, h, 24, GraphicsFormat.R8G8B8A8_SRGB);
            rt.Create();
            cam.targetTexture = rt;
            yield return null; yield return null;
            yield return new WaitForEndOfFrame();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(false);
            RenderTexture.active = prev;
            cam.targetTexture = null;
            cam.transform.localPosition = lp; cam.transform.localRotation = lr; cam.fieldOfView = f0;
            for (int i = 0; i < models.Length; i++) models[i].SetActive(was[i]);
            pc.enabled = true; tc.enabled = true;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Destroy(tex); rt.Release(); Destroy(rt);
            Log($"çizildi: {name} ({w}x{h})");
        }
        void Place(Vector3 pos, float yaw, float pitch)
        {
            var p = PlayerController.I;
            p.Teleport(pos, yaw);
            typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(p, pitch);
        }
        void Hide() => Place(V("gizli", Layout.PlayerSpawn), 90, 0);

        void SetClock(float minutes)
        {
            var gm = GameManager.I;
            gm.clock = minutes;
            typeof(GameManager).GetMethod("UpdateSun", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(gm, null);
            DynamicGI.UpdateEnvironment();
        }

        IEnumerator Pass(CarAgent car, ToolType tool, int steps, float power, bool contact)
        {
            var st = new ToolStats();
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

        static bool InBay(Bay b) => b.car && b.car.state == CarAgent.State.InBay;

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "log.txt"), "");
            LoadOverrides();
            Random.InitState(Mathf.RoundToInt(F("tohum", 7)));
            yield return new WaitForSeconds(1.5f);
            var gm = GameManager.I; var ui = UIManager.I; var tc = ToolController.I;

            // ilerlemiş bir işletme: iki bölme, kil bar, reklam panosu
            gm.NewGame();
            var s = gm.save;
            s.day = 12; s.money = 18450; s.rep = 4.4f; s.served = 96;
            s.upg[Defs.UpBay2] = 1; s.upg[Defs.UpClay] = 1; s.upg[Defs.UpAd] = 1;
            gm.ApplyUpgrades();
            ui.StartGame();
            Hide();
            gm.ToggleOpen();

            // müşteriler: ilk ikisi bölmelere girer, kalanı sırada bekler
            Time.timeScale = 4f;
            // 1. bölmeye az kirli (köpükte kırmızısı görünsün), 2. bölmeye çamurlu araç
            int[] svc = { 2, 1, -1, -1, -1 }, pre = { 3, 0, -1, -1, -1 };
            for (int k = 0; k < svc.Length; k++) { gm.DebugSpawn(svc[k], pre[k]); yield return new WaitForSecondsRealtime(0.9f); }
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 45f)
            {
                bool queued = gm.queue.TrueForAll(c => c.state == CarAgent.State.Queued && !c.Moving);
                if (InBay(gm.bays[0]) && InBay(gm.bays[1]) && queued) break;
                yield return null;
            }
            Time.timeScale = 1f;
            foreach (var c in gm.cars) c.patience = c.patience0 = 1e6f;
            if (!InBay(gm.bays[0]) || !InBay(gm.bays[1])) { Log("HATA: araçlar bölmelere girmedi"); Application.Quit(1); yield break; }
            var car1 = gm.bays[0].car; var car2 = gm.bays[1].car;
            Vector3 c1 = car1.transform.position, c2 = car2.transform.position;
            // vitrin renkleri: kırmızı araç köpükte iyi görünür, beyaz araçta kir belli olur
            CarFactory.DebugRepaint(car1, Defs.Colors[2].name, Defs.Colors[2].color);
            CarFactory.DebugRepaint(car2, Defs.Colors[1].name, Defs.Colors[1].color);
            int[] qc = { 8, 6, 7, 0, 9 };
            for (int k = 0; k < gm.queue.Count; k++)
            {
                var q = gm.queue[k];
                CarFactory.DebugRepaint(q, Defs.Colors[qc[k % qc.Length]].name, Defs.Colors[qc[k % qc.Length]].color);
                q.wash.DebugSet(F("sira.kir", 0.4f), 0, 0, 0);
            }
            Log($"Bölme 1: {car1.typeName} {car1.colorName}; bölme 2: {car2.typeName} {car2.colorName}; sırada {gm.queue.Count} araç");

            // 1) dış cephe, ikindi
            SetClock(F("dis.saat", 16f) * 60f);
            yield return new WaitForSeconds(0.6f);
            yield return Art("01_dis_cephe", V("dis.pos", new Vector3(-13f, 2.4f, 23f)), V("dis.hedef", new Vector3(0f, 1.8f, 6f)), F("dis.fov", 50));

            // 2) kirli araç ve bölme kartı (oyun içi)
            SetClock(13f * 60f);
            tc.SetTool(ToolType.Pressure);
            Place(c2 + V("kirli.off", new Vector3(1.2f, 0, -3.6f)), F("kirli.yaw", -18), F("kirli.pitch", 24));
            yield return new WaitForSeconds(0.8f);
            yield return Shot("02_kirli_arac");

            // 3) köpük: önce ıslat, sonra köpükle; lansla sıkarken çek
            yield return Pass(car1, ToolType.Pressure, 60, 2.6f, false);
            yield return Pass(car1, ToolType.Foam, Mathf.RoundToInt(F("kopuk.adim", 220)), 1.8f, false);
            for (int k = 0; k < 4; k++) car1.wash.Simulate(1f, 0.45f);
            tc.SetTool(ToolType.Foam);
            Place(c1 + V("kopuk.off", new Vector3(2.5f, 0, -1.8f)), F("kopuk.yaw", -58), F("kopuk.pitch", 16));
            tc.debugFire = true;
            yield return new WaitForSeconds(1.6f);
            yield return Shot("03_kopuk");
            tc.debugFire = false;

            // köpüklü araç, arayüzsüz (kapsül görselleri için yatay ve dikey): kar köpüğü gibi her yeri kaplasın
            if (F("akopuk.kopuk", -1) >= 0) car1.wash.DebugSet(F("akopuk.kir", 0.15f), F("akopuk.kopuk", -1), 0.9f, 0);
            if (F("akopuk.temiz", 0) > 0)
            {
                // kapsül için: lekesiz araca doğal köpük
                car1.wash.DebugSet(0, 0, 0.8f, 0);
                yield return Pass(car1, ToolType.Foam, Mathf.RoundToInt(F("kopuk.adim", 220)), 1.8f, false);
                for (int k = 0; k < 4; k++) car1.wash.Simulate(1f, 0.45f);
            }
            Hide();
            yield return new WaitForSeconds(0.5f);
            yield return Art("A_kopuk", c1 + V("akopuk.off", new Vector3(3.4f, 0.95f, -4.3f)), c1 + V("akopuk.hedef", new Vector3(0.1f, 0.6f, 0.2f)), F("akopuk.fov", 44));
            yield return Art("A_kopuk_dikey", c1 + V("akopukd.off", new Vector3(2.9f, 1.4f, -6.2f)), c1 + V("akopukd.hedef", new Vector3(-0.3f, 0.45f, 0.3f)), F("akopukd.fov", 48), 1800, 2400);

            // 4) basınçlı suyla durulama (oyun içi)
            tc.SetTool(ToolType.Pressure);
            Place(c1 + V("jet.off", new Vector3(2.4f, 0, -0.6f)), F("jet.yaw", -80), F("jet.pitch", 24));
            tc.debugFire = true;
            yield return new WaitForSeconds(1.8f);
            yield return Shot("04_basincli_su");
            tc.debugFire = false;

            // 5) cilalı, pırıl pırıl araç (arayüzsüz)
            car1.wash.DebugSet(0, 0, 0, 1);
            gm.floorWet = 0.9f;
            Hide();
            yield return new WaitForSeconds(0.6f);
            yield return Art("05_cilali", c1 + V("parlak.off", new Vector3(3.4f, 0.95f, -4.3f)), c1 + V("parlak.hedef", new Vector3(0.1f, 0.6f, 0.2f)), F("parlak.fov", 44));
            yield return Art("A_cilali_dikey", c1 + V("akopukd.off", new Vector3(2.9f, 1.4f, -6.2f)), c1 + V("akopukd.hedef", new Vector3(-0.3f, 0.45f, 0.3f)), F("akopukd.fov", 48), 1800, 2400);

            // 6) teslim ve müşteri puanı (oyun içi)
            Place(c1 + V("sonuc.off", new Vector3(3.4f, 0, -2.6f)), F("sonuc.yaw", 305), F("sonuc.pitch", 12));
            var r = gm.Evaluate(car1);
            Log($"Değerlendirme: {r.stars} yıldız, {r.pay} + {r.tip} bahşiş, \"{r.comment}\"");
            gm.Deliver(gm.bays[0]);
            yield return new WaitForSeconds(F("sonuc.bekle", 0.3f));
            yield return Shot("06_teslim");

            // 7) yönetim bilgisayarı
            ui.OpenPCTab(2);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("07_gelistirme");
            ui.OpenPCTab(4);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("07b_yorumlar");
            ui.ClosePC();

            // 8) çırak ikinci bölmede yıkıyor
            gm.SetApprentice(true);
            Place(V("cirak.pos", new Vector3(4.5f, 0, 11.5f)), F("cirak.yaw", 205), F("cirak.pitch", 6));
            yield return new WaitForSeconds(F("cirak.bekle", 6f));
            // çırak başladıktan sonra bölmeye girip yakından çek
            Place(c2 + V("cirak.off", new Vector3(2.6f, 0, 3.4f)), F("cirak.yaw2", 215), F("cirak.pitch2", 12));
            yield return new WaitForSeconds(1.2f);
            yield return Shot("08_cirak");

            // 9) yağmurlu gün, dışarıdan
            s.weather = 2;
            SetClock(F("yagmur.saat", 15.5f) * 60f);
            Vector3 yp = V("yagmur.pos", new Vector3(-12f, 2.2f, 27f));
            Place(new Vector3(yp.x, 0, yp.z + 3f), 180, 0);
            yield return new WaitForSeconds(3.5f);
            yield return Art("09_yagmur", yp, V("yagmur.hedef", new Vector3(-2f, 1.5f, 8f)), F("yagmur.fov", 55));
            s.weather = 0;

            Log("TAMAM");
            Application.Quit(0);
        }
    }
}
