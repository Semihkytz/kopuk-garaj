using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    [System.Serializable]
    public class Goal { public int type, target, progress, money, xp; public bool done, failed; }

    public class ContractDef
    {
        public string name, desc, customer, model, colorName, quote;
        public Color color;
        public int level, cars, service, price, bonus, xp, minStars;
        public bool roofSign;
    }

    /// İşletmenin büyümesi: tecrübe puanı ve seviye, seviyeyle açılan hizmet ve geliştirmeler,
    /// günlük hedefler, toplu müşteri sözleşmeleri ve araç büyüklüğüne göre ücret.
    public static class Kariyer
    {
        static GameManager GM => GameManager.I;
        static SaveData S => GameManager.I.save;

        /// Bu seviyeden bir sonrakine geçmek için gereken tecrübe puanı
        public static int Need(int level) => 150 + (level - 1) * 100;

        // ---------- seviyeyle açılan içerik ----------
        public static readonly int[] ServiceLevel = { 1, 1, 2, 4 };
        public static bool ServiceOpen(int svc) => S.level >= ServiceLevel[Mathf.Clamp(svc, 0, ServiceLevel.Length - 1)];

        /// Geliştirmenin bir sonraki kademesi (lv: şu anki kademe) hangi seviyede alınabilir
        public static int UpgradeLevel(int id, int lv)
        {
            switch (id)
            {
                case Defs.UpBay2: return 3;
                case Defs.UpAd: return 2;
                case Defs.UpClay: return 3;
                case Defs.UpFilter: return 4;
                default: return lv == 0 ? 1 : 5;   // pompa, köpük lansı, eldiven, havlu: en iyi kademe 5. seviyede
            }
        }
        public static bool UpgradeOpen(int id) => S.level >= UpgradeLevel(id, S.upg[id]);
        public const int ApprenticeLevel = 2, BranchLevel = 8;

        /// Bu seviyeye gelince açılanlar
        public static List<string> Unlocks(int level)
        {
            var l = new List<string>();
            if (level <= 1) return l;
            for (int k = 0; k < Defs.Services.Length; k++) if (ServiceLevel[k] == level) l.Add(Defs.Services[k].name + " hizmeti");
            if (level == ApprenticeLevel) l.Add("Çırak (Personel)");
            for (int k = 0; k < Defs.Upgrades.Length; k++)
            {
                var u = Defs.Upgrades[k];
                for (int lv = 0; lv < u.levels.Length - 1; lv++)
                    if (UpgradeLevel(k, lv) == level) l.Add(lv == 0 ? u.name : $"{u.name}: {u.levels[lv + 1]}");
            }
            foreach (var c in Contracts) if (c.level == level) l.Add(c.name + " sözleşmesi");
            return l;
        }

        // ---------- tecrübe ----------
        static readonly int[] ServiceXp = { 20, 30, 40, 45 };
        static readonly float[] StarXp = { 0f, 0.3f, 0.6f, 1f, 1.3f, 1.6f };
        public static int DeliveryXp(CarAgent car, int stars) =>
            Mathf.RoundToInt(ServiceXp[Mathf.Clamp(car.service, 0, ServiceXp.Length - 1)] * StarXp[Mathf.Clamp(stars, 0, 5)] * car.sizeMul);

        public static void AddXp(int amount, string why)
        {
            if (amount <= 0) return;
            S.xp += amount; GM.day.xp += amount;
            var opened = new List<string>();
            int before = S.level;
            while (S.xp >= Need(S.level)) { S.xp -= Need(S.level); S.level++; opened.AddRange(Unlocks(S.level)); }
            if (S.level > before)
            {
                AudioFx.Play("chime");
                UIManager.I?.ShowLevelUp(S.level, opened);
                NetSync.LevelUp(S.level, opened);
                GM.Save();
            }
        }

        // ---------- araç büyüklüğü ----------
        public static readonly float[] SizeMul = { 0.9f, 1f, 1.2f, 1.4f };
        public static readonly string[] SizeNames = { "küçük araç", "orta araç", "büyük araç", "çok büyük araç" };

        public static void ApplySize(CarAgent car)
        {
            string t = car.typeName ?? "";
            int cls = t.Contains("Mini") || t.Contains("Hatchback") ? 0
                : t.Contains("SUV") || t.Contains("Station") ? 2
                : t.Contains("Pikap") || t.Contains("Minibüs") ? 3 : 1;
            car.sizeClass = cls; car.sizeMul = SizeMul[cls]; car.sizeName = SizeNames[cls];
        }
        public static int PriceFor(int svc, CarAgent car) => Mathf.RoundToInt(S.prices[svc] * car.sizeMul / 10f) * 10;
        public static float TimeFor(int svc, CarAgent car) => Defs.Services[svc].time * (0.6f + 0.4f * car.sizeMul);

        // ---------- günlük hedefler ----------
        const int GDeliver = 0, GFive = 1, GRevenue = 2, GNoScratch = 3, GStain = 4, GNoLoss = 5, GWax = 6, GInterior = 7, GBig = 8, GRegular = 9;

        public static void NewGoals()
        {
            S.goals.Clear(); S.goalDay = S.day;
            var pool = new List<int> { GFive, GRevenue, GNoScratch, GStain, GNoLoss, GBig, GRegular };
            if (ServiceOpen(2)) pool.Add(GWax);
            if (ServiceOpen(3)) pool.Add(GInterior);
            var pick = new List<int> { GDeliver };
            while (pick.Count < 3 && pool.Count > 0) { int k = pool[Random.Range(0, pool.Count)]; pool.Remove(k); pick.Add(k); }
            int L = S.level;
            foreach (int k in pick)
            {
                var g = new Goal { type = k };
                switch (k)
                {
                    case GDeliver: g.target = 3 + L / 2; break;
                    case GFive: g.target = 1 + L / 4; break;
                    case GRevenue: g.target = Mathf.RoundToInt((900 + L * 250) / 50f) * 50; break;
                    case GNoScratch: g.target = 2 + L / 4; break;
                    case GStain: g.target = 1 + L / 5; break;
                    case GNoLoss: g.target = 3 + L / 3; break;
                    case GBig: g.target = 1 + L / 4; break;
                    default: g.target = 1; break;
                }
                g.money = Mathf.RoundToInt((150 + L * 40) * (k == GNoLoss || k == GRevenue ? 1.3f : 1f) / 50f) * 50;
                g.xp = 50 + L * 10;
                S.goals.Add(g);
            }
        }

        public static string GoalText(Goal g) => GoalText(g, true);
        public static string GoalText(Goal g, bool progress)
        {
            string t;
            switch (g.type)
            {
                case GDeliver: t = $"{g.target} araç teslim et"; break;
                case GFive: t = g.target > 1 ? $"{g.target} kez 5 yıldız al" : "5 yıldızlı bir teslim yap"; break;
                case GRevenue: t = $"Bugün {Defs.TL(g.target)} hizmet geliri"; break;
                case GNoScratch: t = $"{g.target} aracı çiziksiz teslim et"; break;
                case GStain: t = g.target > 1 ? $"Lekeli {g.target} aracı lekesiz teslim et" : "Lekeli bir aracı lekesiz teslim et"; break;
                case GNoLoss: t = $"Müşteri kaçırmadan {g.target} araç yıka"; break;
                case GWax: t = "Yıkama ve Cila'yı 4+ yıldızla teslim et"; break;
                case GInterior: t = "İç ve Dış Yıkama'yı 4+ yıldızla teslim et"; break;
                case GBig: t = g.target > 1 ? $"{g.target} büyük araç yıka (SUV, pikap, minibüs)" : "Bir büyük araç yıka (SUV, pikap, minibüs)"; break;
                default: t = "Yeni bir sadık müşteri kazan"; break;
            }
            if (!progress) return t;
            if (g.failed) return t + " (kaçtı)";
            if (g.done) return t;
            string p = g.type == GRevenue ? $"{Defs.TL(g.progress)} / {Defs.TL(g.target)}" : $"{g.progress}/{g.target}";
            return $"{t} ({p})";
        }

        public static void OnDeliver(CarAgent car, GameManager.Result r, bool newRegular)
        {
            AddXp(DeliveryXp(car, r.stars), "teslim");
            bool noScratch = Mathf.Clamp01(r.m.scratch * 5) <= 0.03f && r.stars >= 3;
            bool hadStain = car.wash.HasStain(1) || car.wash.HasStain(2) || car.wash.HasStain(3);
            foreach (var g in S.goals)
            {
                if (g.done || g.failed) continue;
                switch (g.type)
                {
                    case GDeliver: g.progress++; break;
                    case GFive: if (r.stars >= 5) g.progress++; break;
                    case GRevenue: g.progress += r.pay; break;
                    case GNoScratch: if (noScratch) g.progress++; break;
                    case GStain: if (hadStain && r.m.stains < 0.05f && r.stars >= 3) g.progress++; break;
                    case GNoLoss: g.progress++; break;
                    case GWax: if (car.service == 2 && r.stars >= 4) g.progress++; break;
                    case GInterior: if (car.service == 3 && r.stars >= 4) g.progress++; break;
                    case GBig: if (car.sizeClass >= 2 && r.stars >= 3) g.progress++; break;
                    case GRegular: if (newRegular) g.progress++; break;
                }
                Check(g);
            }
            if (car.contract >= 0) ContractDelivered(car, r.stars);
        }

        /// Kuyruktan kızıp giden müşteri: "müşteri kaçırmadan" hedefi bozulur
        public static void OnLost()
        {
            foreach (var g in S.goals)
                if (!g.done && !g.failed && g.type == GNoLoss) { g.failed = true; NetSync.Hint("goalfail", "Müşteri kaçtı: \"müşteri kaçırmadan\" hedefi bozuldu.", 5); }
        }

        static void Check(Goal g)
        {
            if (g.done || g.progress < g.target) return;
            g.done = true;
            S.money += g.money; GM.day.goalMoney += g.money; GM.day.goals++;
            AudioFx.Play("chime");
            NetSync.Toast($"Hedef tamam: {GoalText(g, false)}. +{Defs.TL(g.money)}, +{g.xp} TP", true);
            AddXp(g.xp, "hedef");
        }

        // ---------- sözleşmeler ----------
        public static readonly ContractDef[] Contracts =
        {
            new ContractDef { name = "Taksi durağı", customer = "Taksici", model = "Kiri10", colorName = "Taksi Sarısı", color = Defs.Hex(0xF2B705), roofSign = true,
                level = 3, cars = 3, service = 0, price = 200, bonus = 900, xp = 150, minStars = 3,
                quote = "Duraktan geliyorum, hızlıca alalım, müşteri bekliyor.",
                desc = "Mahalledeki durak bugün 3 taksisini yıkatacak. Hızlı dış yıkama, araç başı 200 ₺. Üçü de en az 3 yıldızla teslim edilirse durak 900 ₺ prim öder." },
            new ContractDef { name = "Kurye firması", customer = "Kurye", model = "Shvan92", colorName = "Filo Beyazı", color = Defs.Hex(0xE6E6E2),
                level = 4, cars = 2, service = 1, price = 480, bonus = 1200, xp = 180, minStars = 3,
                quote = "Firmanın aracı, gün içinde dağıtıma çıkacak.",
                desc = "Kargo firması 2 minibüsünü detaylı yıkatacak. Araç başı 480 ₺. İkisi de en az 3 yıldızla teslim edilirse 1.200 ₺ prim." },
            new ContractDef { name = "Oto galeri", customer = "Galerici",
                level = 6, cars = 2, service = 2, price = 720, bonus = 2000, xp = 260, minStars = 4,
                quote = "Bu araç vitrine çıkacak, cilası kusursuz olsun.",
                desc = "Galerici satışa çıkacak 2 aracını cilalatacak. Araç başı 720 ₺. İkisi de en az 4 yıldızla teslim edilirse 2.000 ₺ prim; galerici titizdir." },
        };

        public static bool Accept(int id)
        {
            if (Net.IsClient) { NetSync.Req(NetSync.R.Contract, id); return true; }
            var c = Contracts[id];
            if (S.contract >= 0 || S.level < c.level) return false;
            if (GM.clock > 16 * 60) { NetSync.Toast("Sözleşme 16:00'ya kadar alınır; araçların yıkanacak vakti kalmalı.", false); return false; }
            S.contract = id; S.contractLeft = c.cars; S.contractDone = 0; S.contractOk = 0; S.contractDay = S.day;
            GM.contractT = 6f;
            AudioFx.Play("chime");
            NetSync.Toast($"{c.name} ile anlaştın. {c.cars} araç bugün gelecek{(GM.open ? "" : "; önce dükkânı aç")}.", true);
            GM.Save();
            return true;
        }

        public static string ContractText()
        {
            if (S.contract < 0) return "Sözleşme yok";
            var c = Contracts[S.contract];
            return $"{c.name}: {S.contractDone}/{c.cars} teslim, {S.contractOk} tanesi {c.minStars}+ yıldız";
        }

        static void ContractDelivered(CarAgent car, int stars)
        {
            if (S.contract != car.contract) return;
            var c = Contracts[car.contract];
            S.contractDone++; if (stars >= c.minStars) S.contractOk++;
            if (S.contractDone >= c.cars) Finish();
        }

        /// Sözleşmeli müşteri beklemekten sıkılıp gitti
        public static void ContractLost(CarAgent car)
        {
            if (S.contract != car.contract) return;
            S.contractDone++;
            if (S.contractDone >= Contracts[car.contract].cars) Finish();
        }

        static void Finish()
        {
            var c = Contracts[S.contract];
            bool ok = S.contractOk >= c.cars;
            S.contract = -1;
            if (ok)
            {
                S.money += c.bonus; GM.day.goalMoney += c.bonus; S.contractsDone++;
                S.rep = Mathf.Clamp(S.rep + 0.1f, 0, 5);
                NetSync.Toast($"{c.name} sözleşmesi tamam: +{Defs.TL(c.bonus)} prim, +{c.xp} TP. Yine çalışmak istiyorlar.", true);
                AddXp(c.xp, "sözleşme");
            }
            else
            {
                S.rep = Mathf.Clamp(S.rep - 0.1f, 0, 5);
                NetSync.Toast($"{c.name} memnun kalmadı: {S.contractOk}/{c.cars} araç istenen kalitede. Prim yok.", false);
            }
        }

        /// Gün sonu: yarım kalan sözleşme bozulur
        public static string EndDay()
        {
            if (S.contract < 0) return null;
            var c = Contracts[S.contract];
            S.contract = -1;
            S.rep = Mathf.Clamp(S.rep - 0.15f, 0, 5);
            return $"{c.name} sözleşmesi yarım kaldı, itibar düştü.";
        }

        /// Durak taksisinin tavanındaki "TAKSİ" lambası
        public static void AddTaxiSign(CarAgent car)
        {
            var A = GameAssets.I;
            var sign = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(sign.GetComponent<Collider>());
            sign.name = "TaksiLambasi"; sign.transform.SetParent(car.transform, false);
            sign.transform.localPosition = new Vector3(0, car.height + 0.075f, -car.length * 0.04f);
            sign.transform.localScale = new Vector3(0.62f, 0.19f, 0.2f);
            var m = new Material(A.toolYellow) { name = "TaksiLambasi" };
            m.SetColor("_BaseColor", new Color(0.98f, 0.86f, 0.25f)); m.SetFloat("_Smoothness", 0.7f);
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.55f, 0.45f, 0.08f));
            sign.GetComponent<Renderer>().sharedMaterial = m;
            foreach (float side in new[] { 1f, -1f })
            {
                var lb = new GameObject("TaksiYazisi"); lb.transform.SetParent(sign.transform, false);
                lb.transform.localPosition = new Vector3(0, 0, side * 0.52f);
                lb.transform.localRotation = Quaternion.Euler(0, side > 0 ? 180 : 0, 0);
                lb.transform.localScale = new Vector3(0.042f / 0.62f, 0.042f / 0.19f, 1);
                var tm = lb.AddComponent<TextMesh>(); tm.font = A.font; tm.fontSize = 48; tm.characterSize = 0.5f;
                tm.anchor = TextAnchor.MiddleCenter; tm.text = "TAKSİ"; tm.color = new Color(0.08f, 0.08f, 0.08f); tm.fontStyle = FontStyle.Bold;
                lb.GetComponent<MeshRenderer>().sharedMaterial = Text3DMaterials.For(A.font);
            }
        }
    }
}
