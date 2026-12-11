using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace KopukGaraj
{
    /// Dükkân adı ve oyuncunun görünümü: renk seçenekleri, adın tabelalara, ekrana ve ellere uygulanması.
    public static class Kimlik
    {
        public const string DefaultShop = "Köpük Garaj", DefaultPlayer = "Usta";
        public const int ShopMax = 26, PlayerMax = 16, DefaultSkin = 2;

        public struct Swatch { public string name; public Color color; public bool bare; }
        static Swatch S(string n, float r, float g, float b, bool bare = false) => new Swatch { name = n, color = new Color(r, g, b), bare = bare };

        public static readonly Swatch[] Skins =
        {
            S("Açık", 0.95f, 0.8f, 0.69f), S("Buğday", 0.87f, 0.68f, 0.54f), S("Orta", 0.78f, 0.58f, 0.44f),
            S("Esmer", 0.62f, 0.43f, 0.31f), S("Kahverengi", 0.45f, 0.3f, 0.2f), S("Koyu", 0.29f, 0.19f, 0.13f),
        };
        public static readonly Swatch[] Gloves =
        {
            S("Siyah nitril", 0.035f, 0.035f, 0.04f), S("Mavi nitril", 0.16f, 0.36f, 0.78f), S("Turuncu", 0.95f, 0.42f, 0.1f),
            S("Yeşil", 0.2f, 0.55f, 0.3f), S("Beyaz", 0.88f, 0.88f, 0.84f), S("Eldivensiz", 0, 0, 0, true),
        };
        public static readonly Swatch[] Outfits =
        {
            S("Lacivert", 0.07f, 0.1f, 0.16f), S("Gri", 0.32f, 0.34f, 0.36f), S("Kırmızı", 0.55f, 0.1f, 0.1f), S("Turuncu", 0.85f, 0.38f, 0.08f),
            S("Yeşil", 0.12f, 0.3f, 0.18f), S("Turkuaz", 0.06f, 0.42f, 0.48f), S("Siyah", 0.05f, 0.05f, 0.055f),
        };

        public static readonly string[] ShopIdeas =
        {
            "Köpük Garaj", "Parlak Damla", "Mavi Köpük Oto", "Pırıl Garaj", "Temiz Teker", "Köşe Oto Yıkama",
            "Işıltı Oto Kuaför", "Altın Cila", "Su Sesi Garaj", "Yıldız Oto Yıkama", "Damla Damla", "Bulut Köpük",
        };

        public static Color SkinColor(int i) => Skins[Mathf.Clamp(i, 0, Skins.Length - 1)].color;
        /// Eldivensiz seçilirse el ten rengini alır.
        public static Color GloveColor(int glove, int skin) { var g = Gloves[Mathf.Clamp(glove, 0, Gloves.Length - 1)]; return g.bare ? SkinColor(skin) : g.color; }
        public static Color OutfitColor(int i) => Outfits[Mathf.Clamp(i, 0, Outfits.Length - 1)].color;

        static CultureInfo tr;
        public static string Upper(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try { if (tr == null) tr = new CultureInfo("tr-TR"); return s.ToUpper(tr); }
            catch { return s.Replace('i', 'İ').ToUpperInvariant(); }
        }

        /// Kullanıcının yazdığı adı temizler: baştaki/sondaki boşluk, çift boşluk, zengin metin işaretleri, uzunluk.
        public static string Clean(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            bool space = false;
            foreach (char c in s.Trim())
            {
                if (c == '<' || c == '>' || c == '\n' || c == '\r' || c == '\t' || char.IsControl(c)) continue;
                if (c == ' ') { if (!space) sb.Append(' '); space = true; continue; }
                space = false; sb.Append(c);
            }
            string r = sb.ToString().Trim();
            return r.Length > max ? r.Substring(0, max).Trim() : r;
        }

        /// Adı en ortadaki boşluktan iki satıra böler (direk tabelası için).
        public static string TwoLines(string s)
        {
            int best = -1; float mid = s.Length / 2f;
            for (int i = 0; i < s.Length; i++) if (s[i] == ' ' && (best < 0 || Mathf.Abs(i - mid) < Mathf.Abs(best - mid))) best = i;
            return best < 0 ? s : s.Substring(0, best) + "\n" + s.Substring(best + 1);
        }

        /// Ekranın sol üstündeki logo için: ilk kelime büyük, gerisi alt satırda (kısaysa harfleri aralıklı).
        public static (string top, string bottom) HudLines(string shop)
        {
            string up = Upper(shop);
            int sp = up.IndexOf(' ');
            string top = sp < 0 ? up : up.Substring(0, sp), rest = sp < 0 ? "OTO YIKAMA" : up.Substring(sp + 1);
            if (rest.Length <= 7)
            {
                var sb = new StringBuilder();
                foreach (char c in rest) { if (sb.Length > 0) sb.Append(' '); if (c != ' ') sb.Append(c); else sb.Append(' '); }
                rest = sb.ToString();
            }
            return (top, rest);
        }

        // ---------- dünyaya uygulama ----------
        static readonly Dictionary<TextMesh, float> baseSize = new Dictionary<TextMesh, float>();

        public static void Apply(SaveData s)
        {
            ApplyWorld(s.shopName);
            if (UIManager.I) UIManager.I.SetBrand(s.shopName);
            if (ToolController.I) ToolController.I.ApplyLook(s.skin, s.glove, s.outfit);
        }

        /// Tabela, direk, reklam panosu ve ofis bilgisayarındaki dükkân adını değiştirir; uzun adlar tabelaya sığacak kadar küçülür.
        public static void ApplyWorld(string shop)
        {
            string up = Upper(string.IsNullOrWhiteSpace(shop) ? DefaultShop : shop);
            // sahne yeniden yüklendiyse eski yazıları unut
            var dead = new List<TextMesh>(); foreach (var k in baseSize.Keys) if (!k) dead.Add(k);
            foreach (var k in dead) baseSize.Remove(k);
            foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                float maxW; string text;
                switch (tm.gameObject.name)
                {
                    case "TabelaYazi": maxW = 7.5f; text = up; break;
                    case "Ust": maxW = 2.1f; text = TwoLines(up); break;
                    case "PanoYazi": maxW = 5.5f; text = up + "\nElde yıkama · Cila\n200 m ileride"; break;
                    case "MonitorYazi": maxW = 0.64f; text = up + "\nYÖNETİM PANELİ\n\n[E] ile kullan"; break;
                    default: continue;
                }
                if (!baseSize.TryGetValue(tm, out float bs)) { bs = tm.characterSize; baseSize[tm] = bs; }
                tm.text = text;
                tm.characterSize = bs;
                float w = Width(tm) * Mathf.Abs(tm.transform.lossyScale.x);
                if (w > maxW) tm.characterSize = bs * maxW / w;
            }
        }

        /// TextMesh'in en uzun satırının dünya birimindeki genişliği (ölçeksiz).
        static float Width(TextMesh tm)
        {
            var f = tm.font; if (!f) return 0;
            int size = tm.fontSize > 0 ? tm.fontSize : f.fontSize;
            f.RequestCharactersInTexture(tm.text, size, tm.fontStyle);
            float best = 0, cur = 0;
            foreach (char c in tm.text)
            {
                if (c == '\n') { best = Mathf.Max(best, cur); cur = 0; continue; }
                if (f.GetCharacterInfo(c, out var ci, size, tm.fontStyle)) cur += ci.advance;
            }
            best = Mathf.Max(best, cur);
            // TextMesh: bir piksel = characterSize / 10 birim
            return best * tm.characterSize * 0.1f;
        }
    }
}
