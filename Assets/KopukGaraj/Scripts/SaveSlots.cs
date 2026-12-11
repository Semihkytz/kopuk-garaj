using System;
using System.IO;
using UnityEngine;

namespace KopukGaraj
{
    /// Üç kayıt yuvası: her biri kullanıcı klasöründe ayrı bir JSON dosyası.
    /// Yazma önce geçici dosyaya yapılır, sonra yer değiştirilir; elektrik kesilse bile eski kayıt bozulmaz.
    public static class SaveSlots
    {
        public const int Count = 3;
        const string OldPrefsKey = "kopuk-garaj-unity-v1";

        public struct Info { public bool exists; public int day, served; public float money, rep; public DateTime time; public string shop, player; }

        static string dir;
        /// Kayıt klasörü. Otomatik testte oyuncunun kayıtlarına dokunulmasın diye test klasörü kullanılır.
        public static string Dir
        {
            get
            {
                if (dir != null) return dir;
                string d = Path.Combine(Application.persistentDataPath, "Kayitlar");
                var args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                    if (args[i] == "-autotest" || args[i] == "-steamshots" || args[i] == "-arabaturu" || args[i] == "-kimliktest" || args[i] == "-insantest" || args[i] == "-hortumtest" || args[i] == "-coophost" || args[i] == "-coopjoin") d = Path.Combine(args[i + 1], "kayitlar");
                Directory.CreateDirectory(d);
                dir = d;
                MigrateOld();
                return dir;
            }
        }

        static string PathOf(int slot) => Path.Combine(Dir, $"yuva{slot + 1}.json");

        /// Eski sürümdeki tek kaydı (PlayerPrefs) birinci yuvaya taşır.
        static void MigrateOld()
        {
            if (!PlayerPrefs.HasKey(OldPrefsKey)) return;
            string p = Path.Combine(dir, "yuva1.json");
            if (!File.Exists(p))
            {
                string json = PlayerPrefs.GetString(OldPrefsKey, "");
                if (!string.IsNullOrEmpty(json)) File.WriteAllText(p, json);
            }
            PlayerPrefs.DeleteKey(OldPrefsKey); PlayerPrefs.Save();
        }

        public static Info Peek(int slot)
        {
            var info = new Info();
            try
            {
                string p = PathOf(slot);
                if (!File.Exists(p)) return info;
                var s = JsonUtility.FromJson<SaveData>(File.ReadAllText(p));
                if (s == null) return info;
                info.exists = true; info.day = s.day; info.served = s.served; info.money = s.money; info.rep = s.rep;
                info.time = File.GetLastWriteTime(p);
                info.shop = string.IsNullOrWhiteSpace(s.shopName) ? Kimlik.DefaultShop : s.shopName;
                info.player = string.IsNullOrWhiteSpace(s.playerName) ? Kimlik.DefaultPlayer : s.playerName;
            }
            catch (Exception e) { Debug.LogWarning($"Kayıt {slot + 1} okunamadı: {e.Message}"); }
            return info;
        }

        public static SaveData Read(int slot)
        {
            try
            {
                string p = PathOf(slot);
                if (File.Exists(p)) return JsonUtility.FromJson<SaveData>(File.ReadAllText(p));
            }
            catch (Exception e) { Debug.LogWarning($"Kayıt {slot + 1} okunamadı: {e.Message}"); }
            return null;
        }

        public static void Write(int slot, SaveData data)
        {
            try
            {
                string p = PathOf(slot), tmp = p + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data));
                if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p);
            }
            catch (Exception e) { Debug.LogError($"Kayıt {slot + 1} yazılamadı: {e.Message}"); }
        }

        public static void Delete(int slot)
        {
            string p = PathOf(slot);
            if (File.Exists(p)) File.Delete(p);
        }
    }
}
