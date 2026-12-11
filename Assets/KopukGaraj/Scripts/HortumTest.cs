using System.Collections;
using System.IO;
using UnityEngine;

namespace KopukGaraj
{
    /// Yalnızca "-hortumtest <klasör>" parametresiyle çalışır: tabancayı askıdan alır, hortumu aracın çevresinde
    /// fotoğraflar, bölmeden çıkmayı dener (hortum yetmemeli), ofise girerken aletlerin bırakıldığını denetler,
    /// ilerleme sistemini (tecrübe, seviye, hedefler, sözleşme) dener ve kapanır.
    public class HortumTest : MonoBehaviour
    {
        string dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-hortumtest") { Application.runInBackground = true; PlayerController.Scripted = true; var go = new GameObject("HortumTest"); DontDestroyOnLoad(go); go.AddComponent<HortumTest>().dir = args[i + 1]; }
        }

        void Log(string s) { Debug.Log("[HORTUMTEST] " + s); File.AppendAllText(Path.Combine(dir, "log.txt"), s + "\n"); }

        IEnumerator Shot(string name, bool clear = true)
        {
            if (clear) UIManager.I.ClearToast();
            yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null; yield return null;
        }

        void Look(Vector3 from, Vector3 target)
        {
            var p = PlayerController.I;
            Vector3 eye = from + Vector3.up * 1.65f, d = target - eye;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            p.Teleport(new Vector3(from.x, 0.05f, from.z), yaw);
            typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(p, pitch);
        }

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
            var gm = GameManager.I; var tc = ToolController.I; var pc = PlayerController.I;
            gm.NewGame();
            UIManager.I.StartGame();
            yield return new WaitForSeconds(0.5f);
            var bay = gm.bays[0]; float bx = bay.transform.position.x;
            var hose = Hortum.For(bay);
            Log("Başlangıç: eller " + (tc.holstered ? "boş" : "dolu") + ", " + hose.Durum());
            if (!tc.holstered) Log("HATA: gün başında eller boş olmalı");

            // ofiste tabanca seçilirse elde olmamalı
            tc.SetTool(ToolType.Pressure); yield return null; yield return null;
            Log($"Ofiste 1'e basınca: elde {tc.InHand}, bağlı bölme {(tc.HoseBay ? tc.HoseBay.index + 1 : 0)}");
            if (tc.InHand) Log("HATA: ofiste tabanca ele gelmemeli");

            // askıdaki tabanca
            Look(new Vector3(bx - 1.2f, 0, 4.6f), new Vector3(bx - 2.85f, 0.8f, 6.33f));
            tc.Holster(true);
            yield return new WaitForSeconds(0.8f);
            yield return Shot("01_askidaki_tabanca");

            // müşteri aracı gelsin
            gm.DebugSpawn(0, 1);
            gm.ToggleOpen();
            Time.timeScale = 3f;
            yield return Until(() => bay.car && bay.car.state == CarAgent.State.InBay, 60);
            Time.timeScale = 1f;
            if (!bay.car) { Log("HATA: araç bölmeye gelmedi"); }
            var car = bay.car;
            Vector3 c = car ? car.transform.position : new Vector3(bx, 0, 0);
            Log($"Araç: {(car ? car.typeName : "-")} · {(car ? car.sizeName : "-")} · ücret {(car ? car.price : 0)} ₺ · süre {(car ? car.time0 : 0):0} sn");

            // bölmeye girince 1 ile tabanca ele gelir
            Look(c + new Vector3(2.2f, 0, -0.5f), c + new Vector3(0, 0.7f, 0.3f));
            yield return null;
            tc.SetTool(ToolType.Pressure);
            yield return new WaitForSeconds(1.5f);
            Log($"Bölmede 1: elde {tc.InHand}, bağlı bölme {(tc.HoseBay ? tc.HoseBay.index + 1 : 0)}, " + hose.Durum());
            if (!tc.InHand || tc.HoseBay != bay) Log("HATA: bölmede tabanca ele gelmedi");
            tc.debugFire = true; yield return new WaitForSeconds(1.2f);
            yield return Shot("02_yan_yikama");
            tc.debugFire = false;

            // aşağı bakınca hortum kabzadan yere iner
            Look(c + new Vector3(2.3f, 0, -0.2f), c + new Vector3(1.2f, -0.9f, -0.6f));
            yield return new WaitForSeconds(1.2f);
            yield return Shot("03_hortum_ayakta");

            // aracın önüne dolaşınca hortum kaputun önünden sarkar
            Look(c + new Vector3(0.8f, 0, 3.6f), c + new Vector3(0, 0.6f, 1.6f));
            yield return new WaitForSeconds(2f);
            Log("Önde: " + hose.Durum());
            yield return Shot("04_on_taraf");

            // aracın arkası: hortum kaportaya girmemeli
            Look(c + new Vector3(-1.0f, 0, -3.7f), c + new Vector3(0, 0.6f, -1.5f));
            yield return new WaitForSeconds(2f);
            Log("Arkada: " + hose.Durum());
            yield return Shot("05_arka_taraf");

            // genel görünüm: bölmenin köşesinden döner kol ve hortum
            Look(c + new Vector3(2.5f, 0, -5.4f), new Vector3(bx + 0.4f, 2.5f, 0.8f));
            yield return new WaitForSeconds(1.5f);
            yield return Shot("06_doner_kol");

            // bölmeden çıkmayı dene: hortum yetmez
            Look(new Vector3(bx + 1.5f, 0, 5.0f), new Vector3(bx + 1.5f, 1.2f, 12f));
            yield return new WaitForSeconds(0.3f);
            pc.debugMove = new Vector2(0, 1);
            yield return new WaitForSeconds(2.5f);
            Vector3 pp = pc.transform.position;
            Log($"Kapıya yürüdü: z {pp.z:0.00} (sınır {Hortum.InZ}), elde {tc.InHand}");
            if (pp.z > Hortum.InZ + 0.05f) Log("HATA: tabancayla bölmeden çıkılabiliyor");
            yield return Shot("07_hortum_yetmiyor", false);
            // ofis tarafına (bölme 1 → bölme 2'ye doğru) yürü
            Look(new Vector3(bx + 2.5f, 0, -6.5f), new Vector3(bx + 8f, 1.2f, -6.5f));
            pc.debugMove = new Vector2(0, 1);
            yield return new WaitForSeconds(2.5f);
            pp = pc.transform.position;
            Log($"Yana yürüdü: x {pp.x:0.00} (sınır {bx + Hortum.InR:0.00})");
            if (pp.x > bx + Hortum.InR + 0.05f) Log("HATA: tabancayla yan bölmeye geçilebiliyor");
            pc.debugMove = Vector2.zero;

            // X ile bırakınca tabanca askıya döner, sonra çıkabilir
            tc.Holster();
            yield return new WaitForSeconds(0.5f);
            Log($"X sonrası: elde {tc.InHand}, " + hose.Durum());
            if (tc.InHand || tc.HoseBay) Log("HATA: X ile tabanca bırakılmadı");

            // eldivenle ofise girince eller boşalır
            Look(c + new Vector3(1.6f, 0, 0), c + Vector3.up * 0.8f);
            tc.SetTool(ToolType.Mitt); yield return null; yield return null;
            Log($"Eldiven: elde {tc.InHand}");
            Look(new Vector3(7f, 0, -3f), new Vector3(9f, 1.2f, -3f));
            yield return null; yield return null;
            Log($"Ofiste: eller {(tc.holstered ? "boş" : "dolu")}");
            if (!tc.holstered) Log("HATA: ofise eldivenle girildi");

            // ---------- ilerleme ----------
            var s = gm.save;
            Log($"Kariyer başı: seviye {s.level}, tecrübe {s.xp}/{Kariyer.Need(s.level)}, hedef {s.goals.Count}");
            foreach (var g in s.goals) Log("  Hedef: " + Kariyer.GoalText(g));
            if (s.goals.Count != 3) Log("HATA: günde üç hedef olmalı");
            Log("Açık hizmetler: " + string.Join(", ", System.Array.ConvertAll(Defs.Services, d => d.name + (Kariyer.ServiceOpen(System.Array.IndexOf(Defs.Services, d)) ? "" : " (kilitli)"))));
            if (Kariyer.ServiceOpen(3)) Log("HATA: İç ve Dış Yıkama 1. seviyede kilitli olmalı");

            // aracı yıka ve teslim et: tecrübe gelmeli
            if (car)
            {
                car.wash.DebugSet(0, 0, 0, 0);
                int xp0 = s.xp, lv0 = s.level;
                gm.Deliver(bay);
                yield return new WaitForSeconds(0.5f);
                Log($"Teslim sonrası: seviye {s.level}, tecrübe {s.xp}, hedef ilerlemesi: {string.Join("; ", s.goals.ConvertAll(Kariyer.GoalText))}");
                if (s.level == lv0 && s.xp <= xp0) Log("HATA: teslimde tecrübe gelmedi");
            }

            // seviye atlat: 3. seviyede taksi sözleşmesi açılır
            Kariyer.AddXp(Kariyer.Need(1) + Kariyer.Need(2) + 5, "test");
            yield return new WaitForSeconds(0.4f);
            yield return Shot("08_seviye_atladi", false);
            Log($"Seviye: {s.level}, açılanlar: {string.Join(", ", Kariyer.Unlocks(3))}");
            if (s.level < 3) Log("HATA: seviye atlamadı");
            UIManager.I.OpenPCTab(UIManager.CareerTab);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("09_kariyer_sekmesi");
            if (!Kariyer.Accept(0)) Log("HATA: taksi sözleşmesi kabul edilemedi");
            UIManager.I.ClosePC();
            Log($"Sözleşme: {Kariyer.ContractText()}");

            // taksiler gelsin, ilkini teslim et
            // araya giren normal müşterileri hemen teslim et: bölmeye taksi gelene kadar
            Time.timeScale = 4f;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 150f)
            {
                yield return Until(() => bay.car && bay.car.state == CarAgent.State.InBay, 60);
                if (!bay.car || bay.car.contract == 0) break;
                Log($"Araya giren müşteri: {bay.car.customer} ({bay.car.typeName}, {bay.car.sizeName}, {bay.car.price} ₺)");
                bay.car.wash.DebugSet(0, 0, 0, 0); gm.Deliver(bay);
                yield return new WaitForSeconds(1f);
            }
            Time.timeScale = 1f;
            if (bay.car && bay.car.contract == 0)
            {
                var taxi = bay.car;
                Log($"Taksi geldi: {taxi.customer} · {taxi.typeName} · {taxi.colorName} · {taxi.plate} · ücret {taxi.price} ₺");
                Look(taxi.transform.position + new Vector3(2.6f, 0, -3.2f), taxi.transform.position + Vector3.up * 0.9f);
                yield return new WaitForSeconds(0.8f);
                yield return Shot("10_taksi");
                taxi.wash.DebugSet(0, 0, 0, 0);
                gm.Deliver(bay);
                yield return new WaitForSeconds(0.3f);
                Log($"Taksi teslim: {Kariyer.ContractText()}");
            }
            else Log("HATA: taksi bölmeye gelmedi");
            UIManager.I.OpenPCTab(UIManager.CareerTab);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("11_kariyer_sozlesme");
            UIManager.I.ClosePC();
            Log("TAMAM");
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }
    }
}
