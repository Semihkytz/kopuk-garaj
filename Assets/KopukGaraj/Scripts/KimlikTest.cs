using System.Collections;
using System.IO;
using UnityEngine;

namespace KopukGaraj
{
    /// Yalnızca "-kimliktest <klasör>" parametresiyle çalışır: yeni işletme ekranını doldurur, oyunu başlatır,
    /// eller, tabelalar ve kayıt yuvası için ekran görüntüsü çeker, eski kaydın dönüşümünü dener ve kapanır.
    public class KimlikTest : MonoBehaviour
    {
        string dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-kimliktest") { Application.runInBackground = true; PlayerController.Scripted = true; var go = new GameObject("KimlikTest"); DontDestroyOnLoad(go); go.AddComponent<KimlikTest>().dir = args[i + 1]; }
        }

        void Log(string s) { Debug.Log("[KIMLIKTEST] " + s); File.AppendAllText(Path.Combine(dir, "log.txt"), s + "\n"); }

        IEnumerator Shot(string name, bool clearToast = true)
        {
            if (clearToast) UIManager.I.ClearToast();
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

        static string Sign(string name)
        {
            var go = GameObject.Find(name);
            var tm = go ? go.GetComponent<TextMesh>() : null;
            return tm ? $"{tm.text.Replace("\n", " / ")} (boyut {tm.characterSize:0.000})" : "BULUNAMADI";
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "log.txt"), "");
            yield return new WaitForSeconds(1.5f);
            var ui = UIManager.I; var gm = GameManager.I;

            ui.OpenSlots(); yield return new WaitForSeconds(0.3f);
            yield return Shot("01_yuvalar_bos");
            ui.OpenNewShop(0); yield return new WaitForSeconds(0.3f);
            yield return Shot("02_yeni_isletme_bos");
            ui.FillNewShop("Işıltı", "Ayşe", 0, 5, 5); yield return new WaitForSeconds(0.2f);
            yield return Shot("03_yeni_isletme_eldivensiz");
            ui.FillNewShop("Parlak Damla Oto Yıkama", "Semih", 3, 1, 3); yield return new WaitForSeconds(0.2f);
            yield return Shot("04_yeni_isletme_dolu");

            ui.ConfirmNewShop();
            yield return new WaitForSeconds(0.6f);
            var s = gm.save;
            Log($"Kayıt: dükkân '{s.shopName}', oyuncu '{s.playerName}', ten {s.skin}, eldiven {s.glove}, kıyafet {s.outfit}");
            if (s.shopName != "Parlak Damla Oto Yıkama" || s.playerName != "Semih" || s.skin != 3 || s.glove != 1 || s.outfit != 3) Log("HATA: kayıttaki kimlik yanlış");
            // tabanca hortumla bölmeye bağlı: kol görüntüleri birinci bölmede alınır
            Place(new Vector3(Layout.BayX[0] + 2.2f, 0.05f, 3.2f), -150, 12);
            ToolController.I.SetTool(ToolType.Pressure); yield return new WaitForSeconds(0.6f);
            yield return Shot("05_baslangic_tabanca", false);
            ToolController.I.SetTool(ToolType.Foam); yield return new WaitForSeconds(0.4f);
            yield return Shot("06_kopuk_lansi");
            ToolController.I.SetTool(ToolType.Chem); yield return new WaitForSeconds(0.4f);
            yield return Shot("07_jant_spreyi");
            ToolController.I.SetTool(ToolType.Pressure);

            Log("Cephe tabelası: " + Sign("TabelaYazi"));
            Log("Direk tabelası: " + Sign("Ust"));
            Log("Ofis ekranı: " + Sign("MonitorYazi"));
            Place(new Vector3(5.4f, 0.05f, 16.5f), 180, -8); yield return new WaitForSeconds(0.8f);
            yield return Shot("08_cephe_tabelasi");
            Place(new Vector3(15f, 0.05f, 19f), 0, -24); yield return new WaitForSeconds(0.8f);
            yield return Shot("09_direk_tabelasi");
            Place(new Vector3(8.4f, 0.05f, -5.7f), 180, 14); yield return new WaitForSeconds(0.8f);
            yield return Shot("10_ofis_ekrani");

            // eldivensiz ve açık ten: eller yeniden boyanır
            s.skin = 0; s.glove = 5; s.outfit = 5; Kimlik.Apply(s);
            Place(new Vector3(5.4f, 0.05f, 3f), 180, 10); yield return new WaitForSeconds(0.6f);
            yield return Shot("11_eldivensiz");

            gm.Save();
            ui.ShowDaySummary(); yield return new WaitForSeconds(0.3f);
            yield return Shot("12_gun_sonu");
            ui.OpenSlots(); yield return new WaitForSeconds(0.3f);
            yield return Shot("13_yuvalar_dolu");
            var info = SaveSlots.Peek(0);
            Log($"Yuva 1: '{info.shop}', '{info.player}', gün {info.day}");

            // eski sürüm kaydı: dükkân adı ve görünüm alanları yok
            File.WriteAllText(Path.Combine(SaveSlots.Dir, "yuva2.json"), "{\"money\":4100,\"day\":6,\"rep\":3.8,\"served\":21}");
            gm.LoadSlot(1);
            Log($"Eski kayıt: dükkân '{gm.save.shopName}', oyuncu '{gm.save.playerName}', ten {gm.save.skin}, eldiven {gm.save.glove}, kıyafet {gm.save.outfit}, kasa {gm.save.money}");
            if (gm.save.shopName != Kimlik.DefaultShop || gm.save.money != 4100) Log("HATA: eski kayıt dönüştürülemedi");
            Log("Kısaltma: '" + Kimlik.Clean("  Çok   <b>uzun</b> bir dükkân adı deneme yazısı ", Kimlik.ShopMax) + "'");
            Log("Büyük harf: '" + Kimlik.Upper("ışıltı iğde") + "'");
            Log("TAMAM");
            yield return new WaitForSeconds(0.5f);
            Application.Quit(0);
        }
    }
}
