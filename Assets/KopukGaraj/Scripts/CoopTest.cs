using System.Collections;
using System.IO;
using UnityEngine;

namespace KopukGaraj
{
    /// Ortak oyun testi, iki ayrı oyun penceresiyle çalışır:
    ///   kurucu:  "-coophost <klasör>"  dükkânı açar, araç çağırır, yıkar, tabancayı bırakır, katılanın işini izler
    ///   katılan: "-coopjoin <klasör> [-coopip 127.0.0.1]"  bağlanır, kurucuyu izler, tabanca paylaşımını,
    ///   "-coopnet relay" ile ikisi de internetten (Unity Relay) bağlanır: kurucu davet kodunu "kod.txt"ye yazar,
    ///   katılan "-coopcode <kurucunun kod.txt dosyası>" ile okuyup kodla katılır.
    ///   yıkamanın iki tarafta aynı çıkmasını, teslimi, siparişi ve koli taşımayı dener, sonra ayrılır.
    /// Her iki taraf da klasöre log.txt yazar (sorunlar "HATA" ile başlar, sonunda TAMAM) ve ekran görüntüsü alır.
    public class CoopTest : MonoBehaviour
    {
        string dir, ip = "127.0.0.1", codeFile; bool host, relay;
        const string Shop = "Ortak Test Garajı";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            string d = null, addr = null, cf = null; bool h = false, rl = false;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-coophost") { d = args[i + 1]; h = true; }
                else if (args[i] == "-coopjoin") d = args[i + 1];
                else if (args[i] == "-coopip") addr = args[i + 1];
                else if (args[i] == "-coopnet") rl = args[i + 1] == "relay";
                else if (args[i] == "-coopcode") cf = args[i + 1];
            }
            if (d == null || FindAnyObjectByType<CoopTest>()) return;
            Application.runInBackground = true; PlayerController.Scripted = true;
            var go = new GameObject("CoopTest"); DontDestroyOnLoad(go);
            var t = go.AddComponent<CoopTest>(); t.dir = d; t.host = h; t.relay = rl; t.codeFile = cf; if (!string.IsNullOrEmpty(addr)) t.ip = addr;
            // aynı bilgisayardaki iki pencere Unity hizmetlerinde ayrı kişi olsun
            if (rl) Net.Profile = h ? "kurucu" : "katilan";
        }

        int errors;
        void Log(string s)
        {
            if (s.StartsWith("HATA")) errors++;
            Debug.Log("[ORTAKTEST] " + s);
            File.AppendAllText(Path.Combine(dir, "log.txt"), $"[{Time.realtimeSinceStartup:0.0}] {s}\n");
        }

        IEnumerator Shot(string name)
        {
            UIManager.I.ClearToast();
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

        static IEnumerator Until(System.Func<bool> cond, float realTimeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!cond() && Time.realtimeSinceStartup - t0 < realTimeout) yield return null;
        }

        float started;
        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "log.txt"), "");
            started = Time.realtimeSinceStartup;
            yield return new WaitForSeconds(1.5f);
            yield return host ? HostRun() : JoinRun();
            Log(errors == 0 ? "TAMAM" : $"TAMAM ({errors} hata)");
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }

        void Update()
        {
            // takılırsa test sonsuza dek açık kalmasın
            if (Time.realtimeSinceStartup - started > 420f && started > 0) { started = 0; Log("HATA: zaman aşımı"); Log("TAMAM"); Application.Quit(); }
        }

        // ---------------- kurucu ----------------
        IEnumerator HostRun()
        {
            var gm = GameManager.I; var tc = ToolController.I;
            gm.NewGame();
            gm.save.shopName = Shop; gm.save.playerName = "Kurucu"; gm.save.outfit = 2; gm.Save();
            UIManager.I.StartGame();
            yield return new WaitForSeconds(0.3f);
            File.Delete(Path.Combine(dir, "kod.txt"));
            if (relay)
            {
                bool? res = null; float t0 = Time.realtimeSinceStartup;
                Net.HostOnline(ok => res = ok);
                yield return Until(() => res.HasValue, 40);
                if (res == true) Log($"Kurucu: dükkân internete açıldı, davet kodu {Net.JoinCode} ({Time.realtimeSinceStartup - t0:0.0} sn)");
                else Log("HATA: internet daveti açılamadı: " + Net.LastError);
                if (!Net.LooksLikeCode(Net.JoinCode)) Log($"HATA: davet kodu kod gibi görünmüyor: '{Net.JoinCode}'");
            }
            if (!Net.Active)
            {
                if (!Net.Host("127.0.0.1")) { Log("HATA: ortak oyun açılamadı: " + Net.LastError); yield break; }
                Log($"Kurucu: ortak oyun yerel ağa açıldı, kapı {Net.Port}");
            }
            File.WriteAllText(Path.Combine(dir, "kod.txt"), string.IsNullOrEmpty(Net.JoinCode) ? "127.0.0.1" : Net.JoinCode);
            UIManager.I.Pause();
            yield return new WaitForSeconds(0.4f);
            yield return Shot("esc_menusu");
            UIManager.I.Resume();
            var bay = gm.bays[0];
            gm.DebugSpawn(0, 1);
            gm.ToggleOpen();

            yield return Until(() => NetSync.Ready.Count > 0, 90);
            if (NetSync.Ready.Count == 0) { Log("HATA: katılan gelmedi"); yield break; }
            foreach (var p in Net.Players.Values) if (p.id != Net.HostId) Log($"Katılan geldi: {p.name} · gövde {(p.avatar ? "var" : "YOK")}");

            yield return Until(() => bay.car && bay.car.state == CarAgent.State.InBay, 90);
            var car = bay.car;
            if (!car) { Log("HATA: araç bölmeye gelmedi"); yield break; }
            Vector3 c = car.transform.position;
            Log($"Araç bölmede: {car.typeName} · model {car.modelId} · tohum {car.seed}");

            // kurucu yıkar; katılan bu sırada aynı tabancayı almayı dener
            Look(c + new Vector3(2.2f, 0, -0.5f), c + new Vector3(0, 0.7f, 0.3f));
            yield return null;
            tc.SetTool(ToolType.Pressure);
            yield return new WaitForSeconds(0.4f);
            if (tc.HoseBay != bay) Log("HATA: kurucu tabancayı alamadı");
            tc.debugFire = true;
            for (int i = 0; i < 5; i++) { Look(c + new Vector3(2.2f, 0, 1.4f - i * 0.7f), c + new Vector3(0, 0.6f, 1.4f - i * 0.7f)); yield return new WaitForSeconds(1f); }
            tc.debugFire = false;
            Log($"Kurucu yıkadı: temizlik %{car.wash.Measure().clean * 100:0.0}");
            yield return new WaitForSeconds(3f);
            if (tc.HoseBay != bay) Log("HATA: kurucunun tabancası elinden alındı");
            tc.Holster(true);
            Log("Kurucu tabancayı askıya bıraktı");

            // katılanın yıkamasını izle
            Look(c + new Vector3(-3.0f, 0, 5.2f), c + new Vector3(-1.6f, 1.0f, 0));
            yield return Until(() => OrtakOyuncu.Holder(bay), 40);
            var av = OrtakOyuncu.Holder(bay);
            if (!av) { Log("HATA: katılanın elinde tabanca görünmedi"); }
            else
            {
                Log($"{av.player.name} tabancayı aldı");
                var before = car.wash.Measure();
                yield return new WaitForSeconds(2.5f);
                Look(c + new Vector3(-3.0f, 0, 5.2f), av.transform.position + Vector3.up * 1.0f);
                yield return new WaitForSeconds(0.6f);
                yield return Shot("kurucu_katilani_goruyor");
                yield return Until(() => !OrtakOyuncu.Holder(bay), 15);
                var after = car.wash.Measure();
                Log($"Katılanın yıkaması kurucuda: ıslaklık %{before.wet * 100:0.0} → %{after.wet * 100:0.0}, temizlik %{before.clean * 100:0.0} → %{after.clean * 100:0.0}, su lekesi %{after.spots * 100:0.0}");
                if (after.wet < before.wet + 0.001f) Log("HATA: katılanın yıkaması kurucuya yansımadı");
            }

            // teslim, sipariş, koli
            int m0 = gm.save.money; float st0 = gm.save.stock[Defs.Shampoo];
            yield return Until(() => !bay.car || bay.car != car || car.state != CarAgent.State.InBay, 40);
            if (bay.car == car && car && car.state == CarAgent.State.InBay) Log("HATA: katılanın teslim isteği işlenmedi");
            else Log($"Araç teslim edildi: kasa {Defs.TL(m0)} → {Defs.TL(gm.save.money)}");
            yield return Until(() => gm.save.stock[Defs.Shampoo] > st0 + 0.5f, 90);
            Log($"Şampuan stoğu: {st0:0.0} → {gm.save.stock[Defs.Shampoo]:0.0}");
            if (gm.save.stock[Defs.Shampoo] <= st0 + 0.5f) Log("HATA: katılanın rafa dizdiği koli stoğa eklenmedi");

            yield return Until(() => Net.Players.Count <= 1, 60);
            if (Net.Players.Count > 1) Log("HATA: katılan ayrılmadı");
            else Log($"Katılan ayrıldı · araç {gm.cars.Count} · ortak oyun açık: {Net.Active}");
            Net.Leave();
        }

        // ---------------- katılan ----------------
        IEnumerator JoinRun()
        {
            var gm = GameManager.I; var tc = ToolController.I; var pc = PlayerController.I;
            OrtakGiris.Skin = 4 % Kimlik.Skins.Length; OrtakGiris.Glove = 2 % Kimlik.Gloves.Length; OrtakGiris.Outfit = 3 % Kimlik.Outfits.Length;
            yield return new WaitForSeconds(3f);
            string target = ip;
            if (!string.IsNullOrEmpty(codeFile))
            {
                yield return Until(() => File.Exists(codeFile), 90);
                if (!File.Exists(codeFile)) { Log("HATA: kurucunun davet kodu dosyası gelmedi"); yield break; }
                yield return new WaitForSeconds(0.3f);
                target = File.ReadAllText(codeFile).Trim();
                Log($"Katılan: {(Net.LooksLikeCode(target) ? "davet kodu" : "adres")} {target}");
            }
            for (int attempt = 0; attempt < 4 && !Net.Joined; attempt++)
            {
                float t0 = Time.realtimeSinceStartup;
                UIManager.I.JoinCoop(target, "Yardımcı");
                if (attempt == 0) { yield return new WaitForSeconds(0.2f); yield return Shot("ortak_oyun_paneli"); }
                yield return Until(() => Net.Joined || (!Net.Active && !Net.Busy), 30);
                if (Net.Joined) Log($"Bağlandı ({Time.realtimeSinceStartup - t0:0.0} sn)");
                if (Net.Joined) break;
                Log($"Bağlanılamadı ({Net.LastError}), yeniden denenecek");
                if (Net.Active) Net.Leave();
                yield return new WaitForSeconds(3f);
            }
            if (!Net.Joined) { Log("HATA: dükkâna katılınamadı"); yield break; }
            yield return new WaitForSeconds(0.5f);
            Log($"Katıldı: {gm.save.shopName} · kasa {Defs.TL(gm.save.money)} · gün {gm.save.day} · {Net.Players.Count} kişi · oyun {(gm.started ? "başladı" : "BAŞLAMADI")}");
            if (gm.save.shopName != Shop) Log("HATA: dükkân adı kurucudan gelmedi");
            if (!gm.started) Log("HATA: katılanda oyun başlamadı");
            if (!Net.Players.TryGetValue(Net.HostId, out var hp) || !hp.avatar) Log("HATA: kurucunun gövdesi yok");

            var bay = gm.bays[0];
            yield return Until(() => bay.car && bay.car.state == CarAgent.State.InBay, 90);
            var car = bay.car;
            if (!car) { Log("HATA: araç katılanda bölmeye gelmedi"); yield break; }
            Vector3 c = car.transform.position;
            Log($"Araç bölmede: {car.typeName} · model {car.modelId} · tohum {car.seed} · {car.customer}");

            // kurucu yıkarken izle
            Look(c + new Vector3(-1.4f, 0, -4.8f), c + new Vector3(1.8f, 0.9f, -0.2f));
            yield return Until(() => OrtakOyuncu.Holder(bay), 30);
            var hav = OrtakOyuncu.Holder(bay);
            if (!hav) Log("HATA: kurucunun elinde tabanca görünmedi");
            yield return new WaitForSeconds(1.4f);
            if (hav)
            {
                Vector3 rel = hav.transform.position - c;
                Log($"Kurucunun gövdesi araca göre ({rel.x:0.0}, {rel.z:0.0}) · kurucu bölmenin {(rel.x > 0 ? "sağında" : "solunda")}");
                Look(c + new Vector3(rel.x * 0.4f - 1.2f, 0, -5.2f), hav.transform.position + Vector3.up * 1.0f);
                yield return new WaitForSeconds(0.5f);
            }
            yield return Shot("katilan_kurucuyu_goruyor");

            // tabanca kurucudayken alınamamalı
            Look(c + new Vector3(-2.2f, 0, -0.5f), c + new Vector3(0, 0.7f, 0.3f));
            yield return null;
            tc.SetTool(ToolType.Pressure);
            yield return null; yield return null;
            Log($"Tabanca kurucudayken: elde {tc.InHand}, bağlı bölme {(tc.HoseBay ? tc.HoseBay.index + 1 : 0)}");
            if (tc.HoseBay == bay) Log("HATA: aynı tabanca iki ustada");

            // kurucu bırakınca kir ızgaraları iki tarafta aynı olmalı
            yield return Until(() => !OrtakOyuncu.Holder(bay), 30);
            yield return new WaitForSeconds(0.8f);
            float lc = car.wash.Measure().clean;
            Log($"Kurucunun yıkamasından sonra temizlik: burada %{lc * 100:0.0}, kurucuda %{car.hostClean * 100:0.0}");
            if (car.hostClean < 0 || Mathf.Abs(lc - car.hostClean) > 0.03f) Log("HATA: kir ızgarası kurucuyla aynı değil");

            // katılan yıkar
            // katılan aracın sol yanını yıkar (kurucu sağ yanı yıkamıştı)
            Look(c + new Vector3(-2.3f, 0, 1.6f), c + new Vector3(0, 0.6f, 1.6f));
            yield return null;
            tc.SetTool(ToolType.Pressure);
            yield return new WaitForSeconds(0.4f);
            if (tc.HoseBay != bay) Log("HATA: katılan tabancayı alamadı");
            var b0 = car.wash.Measure();
            tc.debugFire = true;
            for (int i = 0; i < 6; i++) { Look(c + new Vector3(-2.3f, 0, 1.6f - i * 0.7f), c + new Vector3(0, 0.6f, 1.6f - i * 0.7f)); yield return new WaitForSeconds(1f); }
            yield return Shot("katilan_yikiyor");
            tc.debugFire = false;
            var b1 = car.wash.Measure();
            tc.Holster(true);
            yield return new WaitForSeconds(1.2f);
            float lc2 = car.wash.Measure().clean;
            Log($"Katılan yıkadı: ıslaklık %{b0.wet * 100:0.0} → %{b1.wet * 100:0.0}, temizlik %{b0.clean * 100:0.0} → %{b1.clean * 100:0.0}, su lekesi %{b1.spots * 100:0.0} · bir saniye sonra temizlik burada %{lc2 * 100:0.0}, kurucuda %{car.hostClean * 100:0.0}");
            if (b1.wet < b0.wet + 0.001f) Log("HATA: katılanın yıkaması aracı ıslatmadı");
            if (Mathf.Abs(lc2 - car.hostClean) > 0.03f) Log("HATA: katılanın yıkaması kurucuda aynı çıkmadı");

            // teslim
            int m0 = gm.save.money;
            gm.Deliver(bay);
            yield return Until(() => !car || car.state != CarAgent.State.InBay, 15);
            yield return Until(() => gm.save.money > m0, 5);
            Log($"Teslim: araç {(car ? car.state.ToString() : "yok")} · kasa {Defs.TL(m0)} → {Defs.TL(gm.save.money)}");
            if (gm.save.money <= m0) Log("HATA: teslim kasaya yansımadı");

            // sipariş ve koli
            int m1 = gm.save.money; float st0 = gm.save.stock[Defs.Shampoo];
            gm.Order(Defs.Shampoo);
            yield return Until(() => gm.save.money < m1, 5);
            Log($"Sipariş: kasa {Defs.TL(m1)} → {Defs.TL(gm.save.money)}");
            if (gm.save.money >= m1) Log("HATA: sipariş kasadan düşmedi");
            yield return Until(() => gm.boxes.Count > 0, 60);
            if (gm.boxes.Count == 0) { Log("HATA: koli gelmedi"); }
            else
            {
                var box = gm.boxes[0];
                pc.Teleport(box.transform.position + new Vector3(0, 0, -1.1f), 0);
                yield return new WaitForSeconds(0.3f);
                box.Interact(pc);
                yield return Until(() => pc.carried == box, 5);
                Log($"Koli: {(pc.carried == box ? "elde" : "ALINAMADI")}");
                if (pc.carried != box) Log("HATA: koli alınamadı");
                else
                {
                    yield return new WaitForSeconds(0.6f);
                    gm.shelf.Interact(pc);
                    yield return Until(() => gm.save.stock[Defs.Shampoo] > st0 + 0.5f, 8);
                    Log($"Raf: şampuan {st0:0.0} → {gm.save.stock[Defs.Shampoo]:0.0}");
                    if (gm.save.stock[Defs.Shampoo] <= st0 + 0.5f) Log("HATA: koli stoğa eklenmedi");
                }
            }

            // ayrıl: ana menüye döner
            UIManager.I.ToMenu();
            yield return new WaitForSeconds(2f);
            Log($"Ayrıldı · ağ {(Net.Active ? "HÂLÂ AÇIK" : "kapalı")}");
            if (Net.Active) Log("HATA: ayrılınca bağlantı kapanmadı");
        }
    }
}
