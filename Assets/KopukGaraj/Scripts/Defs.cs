using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    public enum ToolType { Pressure, Foam, Chem, Mitt, Towel, Wax, Clay }

    [System.Serializable]
    public class Review { public int day, stars, service; public string name, text; }

    [System.Serializable]
    public class Regular { public string name, plate, colorName, model; public float r, g, b; public int visits, lastStars; }

    [System.Serializable]
    public class SaveData
    {
        public int money = 2500;
        public int day = 1;
        public float rep = 3f;
        public int served;
        public float[] stock = { 5f, 2.5f, 0.6f };
        public int[] upg = new int[8];
        public int[] prices = { 250, 420, 650, 600 };
        public bool apprentice;
        public int weather, weatherTomorrow = 1;
        public List<Review> reviews = new List<Review>();
        public List<Regular> regulars = new List<Regular>();
        // dükkân kimliği ve oyuncu görünümü (Kimlik.cs'deki renk listelerinin sırası)
        public string shopName = Kimlik.DefaultShop, playerName = Kimlik.DefaultPlayer;
        public int skin = Kimlik.DefaultSkin, glove, outfit;
        // ilerleme: seviye, tecrübe, günlük hedefler ve sözleşmeler (Kariyer.cs)
        public int level = 1, xp;
        public bool kariyerInit;
        public List<Goal> goals = new List<Goal>();
        public int goalDay;
        public int contract = -1, contractLeft, contractDone, contractOk, contractDay, contractsDone;
    }

    [System.Serializable]
    public class DayStats
    {
        public int revenue, tips, served, lost, ratingSum, wages, xp, goals, goalMoney;
        public float utility, supplies;
    }

    public class WeatherDef { public string name; public float spawn, evap, sun, exposure; public bool rain; }

    public class ServiceDef { public string name; public int basePrice; public float clean, wax, time, weight; public bool interior; }
    public class SupplyDef { public string name, unit, desc; public float pack; public int price; public Color color; }
    public class UpgradeDef { public string name, desc; public string[] levels; public int[] costs; public float[] values; }
    public class DirtPreset { public float dust, grime, mud, bugs; public string[] quotes; }

    public static class Defs
    {
        public static readonly ServiceDef[] Services =
        {
            new ServiceDef { name = "Hızlı Dış Yıkama",   basePrice = 250, clean = 0.85f, wax = 0f,   time = 240, weight = 0.45f },
            new ServiceDef { name = "Detaylı Dış Yıkama", basePrice = 420, clean = 0.95f, wax = 0f,   time = 330, weight = 0.35f },
            new ServiceDef { name = "Yıkama ve Cila",     basePrice = 650, clean = 0.93f, wax = 0.8f, time = 420, weight = 0.20f },
            new ServiceDef { name = "İç ve Dış Yıkama",   basePrice = 600, clean = 0.9f,  wax = 0f,   time = 480, weight = 0.18f, interior = true },
        };

        public static readonly WeatherDef[] Weathers =
        {
            new WeatherDef { name = "Güneşli",          spawn = 1.15f, evap = 1.2f, sun = 1.0f,  exposure = 1.0f },
            new WeatherDef { name = "Parçalı bulutlu",  spawn = 1.0f,  evap = 1.0f, sun = 0.55f, exposure = 0.8f },
            new WeatherDef { name = "Yağmurlu",         spawn = 0.55f, evap = 0.6f, sun = 0.15f, exposure = 0.5f, rain = true },
        };

        /// İç temizlikte basılı tutularak yapılan işler (aracın neresinde, ne kadar sürer)
        public static readonly (string name, float seconds)[] InteriorTasks =
        {
            ("Sürücü tarafı: süpür, torpidoyu ve direksiyonu sil", 8f),
            ("Yolcu tarafı: süpür, camları içten sil", 7f),
            ("Arka koltuk ve bagaj: süpür, paspasları yıka", 9f),
        };

        public static readonly string[] StainNames = { "", "Kuş pisliği", "Böcek kalıntısı", "Ağaç reçinesi" };

        public const int Shampoo = 0, Chem = 1, Wax = 2;
        public static readonly SupplyDef[] Supplies =
        {
            new SupplyDef { name = "Köpük şampuanı",          unit = "L",  pack = 5, price = 220, color = new Color(0.18f, 0.5f, 0.85f), desc = "Köpük lansında kullanılır" },
            new SupplyDef { name = "Jant ve böcek temizleyici", unit = "L",  pack = 5, price = 260, color = new Color(0.78f, 0.2f, 0.17f), desc = "Fren tozunu ve böcek kalıntısını çözer" },
            new SupplyDef { name = "Sert cila",                unit = "kg", pack = 1, price = 300, color = new Color(0.91f, 0.66f, 0.23f), desc = "Boyaya parlaklık ve koruma verir" },
        };

        public const int UpBay2 = 0, UpPump = 1, UpFoam = 2, UpMitt = 3, UpTowel = 4, UpFilter = 5, UpAd = 6, UpClay = 7;
        public const int ApprenticeWage = 300;
        public static readonly UpgradeDef[] Upgrades =
        {
            new UpgradeDef { name = "2. yıkama bölmesi",       desc = "Aynı anda iki araç yıkanır, daha çok müşteri gelir.", levels = new[] { "Kilitli", "Açık" }, costs = new[] { 6000 }, values = new[] { 0f, 1f } },
            new UpgradeDef { name = "Pompa basıncı",           desc = "Basınçlı su kiri daha hızlı alır.", levels = new[] { "130 bar", "160 bar", "190 bar" }, costs = new[] { 600, 1400 }, values = new[] { 1f, 1.3f, 1.6f } },
            new UpgradeDef { name = "Köpük lansı",             desc = "Daha kalın köpük, daha geniş püskürtme.", levels = new[] { "Standart", "Yoğun köpük", "Profesyonel" }, costs = new[] { 500, 1200 }, values = new[] { 1f, 1.4f, 1.8f } },
            new UpgradeDef { name = "Yıkama eldiveni",         desc = "Boyayı daha az çizer.", levels = new[] { "Sünger", "Mikrofiber", "Kuzu yünü" }, costs = new[] { 550, 1300 }, values = new[] { 1f, 0.6f, 0.35f } },
            new UpgradeDef { name = "Kurulama havlusu",        desc = "Daha geniş alanı tek seferde kurular.", levels = new[] { "Küçük havlu", "Büyük havlu", "Örgü havlu" }, costs = new[] { 400, 1000 }, values = new[] { 1f, 1.35f, 1.7f } },
            new UpgradeDef { name = "Su yumuşatma filtresi",   desc = "Kireç lekesini yarıdan fazla azaltır.", levels = new[] { "Yok", "Kurulu" }, costs = new[] { 1800 }, values = new[] { 1f, 0.45f } },
            new UpgradeDef { name = "Yol kenarı reklam panosu", desc = "Sokaktan geçenler seni fark eder.", levels = new[] { "Yok", "Kurulu" }, costs = new[] { 2500 }, values = new[] { 1f, 1.35f } },
            new UpgradeDef { name = "Kil bar seti",            desc = "Ağaç reçinesi ve böcek gibi yapışık kirleri söker (7. alet).", levels = new[] { "Yok", "Var" }, costs = new[] { 400 }, values = new[] { 0f, 1f } },
        };

        public const int Rent = 350;

        public static readonly string[] Names =
        {
            "Ahmet Bey", "Zeynep Hanım", "Mehmet Bey", "Elif Hanım", "Murat Bey", "Ayşe Hanım", "Can Bey", "Selin Hanım",
            "Burak Bey", "Deniz Hanım", "Kemal Bey", "Gül Hanım", "Emre Bey", "Esra Hanım", "Hakan Bey", "Merve Hanım"
        };

        public static readonly (string name, Color color)[] Colors =
        {
            ("Gece Mavisi", Hex(0x1c3766)), ("İnci Beyazı", Hex(0xe6e6e1)), ("Ateş Kırmızısı", Hex(0x8e1616)), ("Grafit Gri", Hex(0x3b3e44)),
            ("Zümrüt Yeşili", Hex(0x1d4a37)), ("Obsidyen Siyah", Hex(0x0e0f11)), ("Gümüş", Hex(0xa9aeb4)), ("Kum Beji", Hex(0xb9a27f)),
            ("Okyanus Mavisi", Hex(0x2a5d8a)), ("Bordo", Hex(0x4a1018)),
        };

        public static readonly DirtPreset[] Presets =
        {
            new DirtPreset { dust = 0.5f,  grime = 0.35f, mud = 1.0f,  bugs = 0.2f, quotes = new[] { "Köy yolundan döndüm, çamur içinde kaldı.", "Hafta sonu yaylaya çıktık, alt taraf çamur dolu." } },
            new DirtPreset { dust = 0.95f, grime = 0.25f, mud = 0.15f, bugs = 0.1f, quotes = new[] { "Haftalardır açık otoparkta toz yuttu.", "İnşaatın yanına park ediyorum, her yer toz." } },
            new DirtPreset { dust = 0.45f, grime = 0.6f,  mud = 0.3f,  bugs = 1.0f, quotes = new[] { "Otoban dönüşü, ön taraf böcek dolu.", "Ankara-İstanbul gidip geldim, yol kiri tuttu." } },
            new DirtPreset { dust = 0.35f, grime = 0.25f, mud = 0.1f,  bugs = 0.3f, quotes = new[] { "Haftalık bakım, çok kirli değil.", "Yağmurdan sonra lekelendi, bir yıkatayım dedim." } },
        };

        public static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
        public static string TL(float v) => Mathf.RoundToInt(v).ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) + " ₺";
        public static string Clock(float minutes) => $"{Mathf.FloorToInt(minutes / 60f):00}:{Mathf.FloorToInt(minutes % 60f):00}";
        public static string MinSec(float s) { s = Mathf.Max(0, Mathf.Round(s)); return $"{Mathf.FloorToInt(s / 60f)}:{Mathf.FloorToInt(s % 60f):00}"; }
        public static T Pick<T>(IList<T> list) => list[Random.Range(0, list.Count)];
    }

    /// Yerleşim sabitleri: sahne kurucu ve oyun kodu aynı koordinatları kullanır.
    public static class Layout
    {
        public static readonly float[] BayX = { -7.5f, -0.5f };
        public const float HalfX = 12f, HalfZ = 8f, WallH = 4.6f;
        public static Vector3 QueueSpot(int i) => new Vector3(-3.4f, 0f, 13.6f + i * 5.4f);
        public static readonly Vector3 PlayerSpawn = new Vector3(8f, 0f, 2.5f);
        public static readonly Vector3 Delivery = new Vector3(10.2f, 0f, 6f);

        // müşteri bekleme alanı (ofis, bölme duvarı boyunca)
        public const float BenchX0 = 3.86f, BenchX1 = 4.4f, BenchZ0 = -5.4f, BenchZ1 = -2.1f, BenchH = 0.45f;
        /// Banka oturan kişinin kök noktası (yüzü +x)
        public static readonly Vector3[] Seats = { new Vector3(4.12f, 0, -4.95f), new Vector3(4.12f, 0, -4.15f), new Vector3(4.12f, 0, -3.35f), new Vector3(4.12f, 0, -2.55f) };
        /// Oturmadan önce bankın önünde durulan mesafe
        public const float SeatStep = 0.62f;
        /// Ayakta bekleme noktaları ve baktıkları yön
        public static readonly Vector3[] StandSpots = { new Vector3(4.35f, 0, -1.5f), new Vector3(4.65f, 0, -6.55f), new Vector3(6.3f, 0, -0.6f) };
        public static readonly Vector3[] StandFace = { new Vector3(1, 0, -0.5f), new Vector3(1, 0, 0.6f), new Vector3(-1, 0, -0.3f) };
        /// Ofise giriş: bölme duvarının açık ucu
        public static readonly Vector3 Gate = new Vector3(4.45f, 0, 2.9f);
    }

    /// Catmull-Rom eğrisi, yay uzunluğuna göre örneklenir.
    public class SplinePath
    {
        readonly List<Vector3> pts = new List<Vector3>();
        readonly List<float> cum = new List<float>();
        public float Length { get; }

        public SplinePath(IList<Vector3> c)
        {
            for (int i = 0; i < c.Count - 1; i++)
            {
                Vector3 p0 = c[Mathf.Max(i - 1, 0)], p1 = c[i], p2 = c[i + 1], p3 = c[Mathf.Min(i + 2, c.Count - 1)];
                int seg = Mathf.Max(4, Mathf.CeilToInt(Vector3.Distance(p1, p2) / 0.2f));
                for (int k = 0; k < seg; k++) pts.Add(CR(p0, p1, p2, p3, k / (float)seg));
            }
            pts.Add(c[c.Count - 1]);
            cum.Add(0);
            for (int i = 1; i < pts.Count; i++) cum.Add(cum[i - 1] + Vector3.Distance(pts[i - 1], pts[i]));
            Length = cum[cum.Count - 1];
        }

        static Vector3 CR(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        public void Sample(float s, out Vector3 pos, out Vector3 tan)
        {
            s = Mathf.Clamp(s, 0, Length);
            int lo = 0, hi = cum.Count - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (cum[mid] < s) lo = mid; else hi = mid; }
            float seg = Mathf.Max(1e-5f, cum[hi] - cum[lo]);
            pos = Vector3.Lerp(pts[lo], pts[hi], (s - cum[lo]) / seg);
            tan = pts[hi] - pts[lo];
            if (tan.sqrMagnitude < 1e-8f) tan = Vector3.forward;
            tan.Normalize();
        }
    }

    public static class Noise
    {
        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + z * 1440670441;
                h = (h ^ (int)((uint)h >> 13)) * 1274126177;
                h ^= (int)((uint)h >> 16);
                return (uint)h / 4294967296f;
            }
        }
        public static float Value(float x, float y, float z)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
            float xf = x - xi, yf = y - yi, zf = z - zi;
            float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf), w = zf * zf * (3 - 2 * zf);
            float a = Hash(xi, yi, zi), b = Hash(xi + 1, yi, zi), c = Hash(xi, yi + 1, zi), d = Hash(xi + 1, yi + 1, zi);
            float e = Hash(xi, yi, zi + 1), f = Hash(xi + 1, yi, zi + 1), g = Hash(xi, yi + 1, zi + 1), h = Hash(xi + 1, yi + 1, zi + 1);
            float x00 = Mathf.Lerp(a, b, u), x10 = Mathf.Lerp(c, d, u), x01 = Mathf.Lerp(e, f, u), x11 = Mathf.Lerp(g, h, u);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, v), Mathf.Lerp(x01, x11, v), w);
        }
        public static float Fbm(float x, float y, float z) =>
            Value(x, y, z) * 0.5f + Value(x * 2.13f, y * 2.13f, z * 2.13f) * 0.3f + Value(x * 4.31f, y * 4.31f, z * 4.31f) * 0.2f;
        public static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }
    }
}
