using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace KopukGaraj
{
    /// Tüm arayüz kodla kurulur; sahnede ayrıca bir şey hazırlamak gerekmez.
    [DefaultExecutionOrder(-100)]
    public class UIManager : MonoBehaviour
    {
        public static UIManager I;

        static readonly Color CPanel = new Color(0.05f, 0.08f, 0.1f, 0.86f), CInk = new Color(0.05f, 0.08f, 0.1f, 0.97f),
            CLine = new Color(0.63f, 0.77f, 0.82f, 0.18f), CFg = new Color(0.92f, 0.95f, 0.96f), CMuted = new Color(0.58f, 0.66f, 0.69f),
            CWater = new Color(0.25f, 0.76f, 0.86f), CCash = new Color(0.95f, 0.76f, 0.29f), CGood = new Color(0.38f, 0.83f, 0.57f),
            CWarn = new Color(1f, 0.6f, 0.27f), CBad = new Color(1f, 0.36f, 0.36f), CDim = new Color(0.02f, 0.05f, 0.06f, 0.7f);

        Font font; Sprite round;
        RectTransform root;
        Text moneyT, dayT, clockT, repT, openT, weatherT; Image openBg;
        Text[] stockT = new Text[3];
        Text promptT; GameObject promptGO; Image cross;
        GameObject bayCard; Text bayTitle, bayWho, bayTime; Image bayTimeFill; RectTransform bayMeters;
        readonly List<(Text val, Image fill, RectTransform target)> meters = new List<(Text, Image, RectTransform)>();
        Text toastT; Image toastBg; CanvasGroup toastCG; float toastTimer;
        GameObject resultGO; Text resultT; float resultTimer;
        readonly List<(Image bg, Text name)> slots = new List<(Image, Text)>();
        GameObject mittGO; Image mittFill;
        GameObject lockHint;
        RectTransform labels;
        readonly Dictionary<CarAgent, (RectTransform rt, Text t, Image fill)> carLabels = new Dictionary<CarAgent, (RectTransform, Text, Image)>();
        GameObject menuPanel, pcPanel, dayPanel;
        RectTransform pcBody; Text pcInfo; int pcTab;
        public const int CareerTab = 6;
        readonly List<Image> tabBgs = new List<Image>();
        Text levelT, xpT, goalsT; Image xpFill;
        GameObject levelGO; Text levelUpT; float levelTimer;
        readonly Dictionary<string, float> hintT = new Dictionary<string, float>();

        public bool ModalOpen => (menuPanel && menuPanel.activeSelf) || (pcPanel && pcPanel.activeSelf) || (dayPanel && dayPanel.activeSelf)
            || (slotPanel && slotPanel.activeSelf) || (settingsPanel && settingsPanel.activeSelf) || (pausePanel && pausePanel.activeSelf)
            || (newPanel && newPanel.activeSelf) || (coopPanel && coopPanel.activeSelf);
        public bool PointerOverUI => EventSystem.current && EventSystem.current.IsPointerOverGameObject();

        void Awake()
        {
            I = this;
            font = GameAssets.I && GameAssets.I.font ? GameAssets.I.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            round = MakeRound();
            if (!FindAnyObjectByType<EventSystem>())
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }
            var cgo = new GameObject("Arayuz", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            root = cgo.GetComponent<RectTransform>();
            BuildHud();
            BuildMenu();
            BuildPC();
            BuildDay();
            BuildSlots();
            BuildNewShop();
            BuildCoop();
            BuildPause();
            BuildSettings();
        }

        void Start()
        {
            GameSettings.Apply(false);
            // ortak oyundan düşüp ana menüye dönüldüyse nedenini göster
            if (!string.IsNullOrEmpty(Net.LastError)) menuNote.text = Net.LastError;
        }

        // ---------- yardımcılar ----------
        static Sprite MakeRound()
        {
            const int S = 32, R = 10;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(R - x - 0.5f, x + 0.5f - (S - R))), dy = Mathf.Max(0, Mathf.Max(R - y - 0.5f, y + 0.5f - (S - R)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(R - d + 0.5f)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(R, R, R, R));
        }
        RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false); rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }
        Image Panel(RectTransform rt, Color c, bool rounded = true)
        {
            var im = rt.gameObject.AddComponent<Image>(); im.color = c;
            if (rounded) { im.sprite = round; im.type = Image.Type.Sliced; }
            return im;
        }
        Text Label(Transform parent, string s, int size, Color c, TextAnchor a = TextAnchor.UpperLeft, FontStyle st = FontStyle.Normal)
        {
            var rt = Rect("Yazi", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var t = rt.gameObject.AddComponent<Text>(); t.font = font; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.fontStyle = st;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = true; t.raycastTarget = false;
            return t;
        }
        Text LabelAt(Transform parent, string s, int size, Color c, Vector2 pos, Vector2 sz, TextAnchor a = TextAnchor.UpperLeft, FontStyle st = FontStyle.Normal)
        {
            var t = Label(parent, s, size, c, a, st);
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1); rt.anchoredPosition = pos; rt.sizeDelta = sz;
            return t;
        }
        Button Btn(Transform parent, string label, Color bg, Color fg, UnityAction onClick, Vector2 size)
        {
            var rt = Rect("Dugme", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            var im = Panel(rt, bg);
            var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.onClick.AddListener(onClick);
            var cb = b.colors; cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f); cb.pressedColor = new Color(0.85f, 0.85f, 0.85f); cb.disabledColor = new Color(1, 1, 1, 0.35f); b.colors = cb;
            Label(rt, label, 20, fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            var le = rt.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = size.x; le.preferredHeight = size.y;
            return b;
        }
        (Image fill, RectTransform track) Bar(Transform parent, Vector2 pos, Vector2 size, Color c)
        {
            var tr = Rect("Cubuk", parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), pos, size);
            Panel(tr, new Color(1, 1, 1, 0.1f));
            var f = Rect("Dolgu", tr, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(0, 0));
            var im = Panel(f, c);
            return (im, tr);
        }
        static void SetBar(Image fill, float v) { var rt = fill.rectTransform; rt.anchorMax = new Vector2(Mathf.Clamp01(v), 1); rt.sizeDelta = Vector2.zero; }
        /// Yazı kutusuna sığmazsa yazıyı küçültür.
        static void Fit(Text t, int min, int max) { t.resizeTextForBestFit = true; t.resizeTextMinSize = min; t.resizeTextMaxSize = max; t.verticalOverflow = VerticalWrapMode.Truncate; }

        Text brandTop, brandBot;
        /// Ekranın sol üstündeki logoya dükkânın adını yazar.
        public void SetBrand(string shop)
        {
            var (top, bottom) = Kimlik.HudLines(shop);
            brandTop.text = top; brandBot.text = bottom;
        }

        // ---------- HUD ----------
        void BuildHud()
        {
            var hud = Rect("HUD", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero); hudCG = hud.gameObject.AddComponent<CanvasGroup>(); hudCG.blocksRaycasts = false;
            var tl = Rect("SolUst", hud, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -20), new Vector2(620, 118));
            Panel(tl, CPanel);
            weatherT = LabelAt(tl, "", 15, CMuted, new Vector2(150, -86), new Vector2(460, 24));
            // dükkânın adı (oyuncunun seçtiği); uzun adlar kutuya sığacak kadar küçülür
            brandTop = LabelAt(tl, "KÖPÜK", 32, CFg, new Vector2(18, -12), new Vector2(128, 40), TextAnchor.UpperLeft, FontStyle.Bold);
            brandBot = LabelAt(tl, "G A R A J", 16, CWater, new Vector2(20, -52), new Vector2(126, 22), TextAnchor.UpperLeft, FontStyle.Bold);
            Fit(brandTop, 14, 32); Fit(brandBot, 9, 16);
            LabelAt(tl, "KASA", 13, CMuted, new Vector2(150, -14), new Vector2(150, 20));
            moneyT = LabelAt(tl, "", 28, CCash, new Vector2(150, -36), new Vector2(160, 40), TextAnchor.UpperLeft, FontStyle.Bold);
            dayT = LabelAt(tl, "GÜN 1", 13, CMuted, new Vector2(310, -14), new Vector2(100, 20));
            clockT = LabelAt(tl, "07:30", 28, CFg, new Vector2(310, -36), new Vector2(100, 40), TextAnchor.UpperLeft, FontStyle.Bold);
            LabelAt(tl, "İTİBAR", 13, CMuted, new Vector2(410, -14), new Vector2(100, 20));
            repT = LabelAt(tl, "", 28, CFg, new Vector2(410, -36), new Vector2(100, 40), TextAnchor.UpperLeft, FontStyle.Bold);
            var pill = Rect("Durum", tl, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(510, -28), new Vector2(96, 36));
            openBg = Panel(pill, new Color(1, 0.36f, 0.36f, 0.2f));
            openT = Label(pill, "KAPALI", 18, CBad, TextAnchor.MiddleCenter, FontStyle.Bold);

            // işletme seviyesi, tecrübe ve günün hedefleri
            var kr = Rect("Kariyer", hud, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -146), new Vector2(460, 138));
            Panel(kr, CPanel);
            levelT = LabelAt(kr, "SEVİYE 1", 17, CWater, new Vector2(16, -10), new Vector2(150, 24), TextAnchor.UpperLeft, FontStyle.Bold);
            xpFill = Bar(kr, new Vector2(150, -18), new Vector2(180, 8), CWater).fill;
            xpT = LabelAt(kr, "", 14, CMuted, new Vector2(338, -12), new Vector2(110, 22), TextAnchor.UpperRight);
            goalsT = LabelAt(kr, "", 15, CFg, new Vector2(16, -38), new Vector2(432, 96));

            // ortak oyunda kimler var
            var co = Rect("OrtakOyun", hud, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(490, -146), new Vector2(380, 66));
            Panel(co, CPanel);
            coopT = LabelAt(co, "", 15, CFg, new Vector2(14, -8), new Vector2(354, 54));
            Fit(coopT, 10, 15);
            coopGO = co.gameObject; coopGO.SetActive(false);

            // seviye atlama kartı
            var lu = Rect("SeviyeAtladi", hud, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -196), new Vector2(620, 170));
            Panel(lu, CInk);
            levelUpT = LabelAt(lu, "", 20, CFg, new Vector2(24, -16), new Vector2(572, 146), TextAnchor.UpperCenter);
            levelGO = lu.gameObject; levelGO.SetActive(false);

            var tr = Rect("Stok", hud, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -20), new Vector2(600, 78));
            Panel(tr, CPanel);
            for (int k = 0; k < 3; k++)
            {
                Fit(LabelAt(tr, Kimlik.Upper(Defs.Supplies[k].name), 13, CMuted, new Vector2(18 + k * 195, -12), new Vector2(180, 18)), 9, 13);
                stockT[k] = LabelAt(tr, "", 24, CFg, new Vector2(18 + k * 195, -34), new Vector2(190, 36), TextAnchor.UpperLeft, FontStyle.Bold);
            }

            var cr = Rect("Nisangah", hud, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 8));
            cross = Panel(cr, Color.white);

            var pr = Rect("Istem", hud, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(560, 46));
            Panel(pr, CPanel);
            promptT = Label(pr, "", 20, CFg, TextAnchor.MiddleCenter);
            promptGO = pr.gameObject; promptGO.SetActive(false);

            // alet çubuğu
            var bar = Rect("Aletler", hud, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(7 * 118 + 16, 100));
            Panel(bar, CPanel);
            string[] names = { "Basınçlı su", "Köpük", "Jant spreyi", "Eldiven", "Havlu", "Cila", "Kil bar" };
            for (int i = 0; i < 7; i++)
            {
                var s = Rect("Yuva", bar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8 + i * 118, 0), new Vector2(112, 84));
                var bg = Panel(s, new Color(1, 1, 1, 0.04f));
                LabelAt(s, (i + 1).ToString(), 14, CMuted, new Vector2(8, -4), new Vector2(30, 20));
                var nm = Label(s, names[i], 18, CFg, TextAnchor.MiddleCenter, FontStyle.Bold);
                slots.Add((bg, nm));
            }
            var mitt = Rect("EldivenKiri", hud, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 130), new Vector2(420, 40));
            Panel(mitt, CPanel);
            LabelAt(mitt, "ELDİVEN KİRİ", 14, CMuted, new Vector2(14, -11), new Vector2(120, 20));
            mittFill = Bar(mitt, new Vector2(130, -15), new Vector2(150, 10), CWarn).fill;
            LabelAt(mitt, "Kovaya git: E", 15, CFg, new Vector2(295, -10), new Vector2(120, 24));
            mittGO = mitt.gameObject; mittGO.SetActive(false);

            // bölme kartı
            var bc = Rect("BolmeKarti", hud, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-20, 40), new Vector2(360, 520));
            Panel(bc, CPanel);
            bayTitle = LabelAt(bc, "", 24, CFg, new Vector2(18, -14), new Vector2(330, 34), TextAnchor.UpperLeft, FontStyle.Bold);
            bayWho = LabelAt(bc, "", 15, CMuted, new Vector2(18, -50), new Vector2(330, 60));
            Fit(bayWho, 10, 15);
            var tb = Bar(bc, new Vector2(18, -118), new Vector2(240, 8), CWater); bayTimeFill = tb.fill;
            bayTime = LabelAt(bc, "", 20, CFg, new Vector2(266, -106), new Vector2(80, 30), TextAnchor.UpperRight, FontStyle.Bold);
            string[] mn = { "Temizlik", "Köpük", "Islaklık", "Su lekesi", "Çizik", "Cila", "Leke (kuş, böcek, reçine)", "İç temizlik" };
            for (int i = 0; i < mn.Length; i++)
            {
                float y = -146 - i * 46;
                LabelAt(bc, mn[i].ToUpperInvariant(), 13, CMuted, new Vector2(18, y), new Vector2(240, 20));
                var v = LabelAt(bc, "", 17, CFg, new Vector2(260, y - 2), new Vector2(84, 22), TextAnchor.UpperRight, FontStyle.Bold);
                var b = Bar(bc, new Vector2(18, y - 24), new Vector2(326, 7), i == 0 || i == 5 || i == 7 ? CWater : CWarn);
                var tg = Rect("Hedef", b.track, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3, 8));
                Panel(tg, CFg, false);
                meters.Add((v, b.fill, tg));
            }
            bayCard = bc.gameObject; bayCard.SetActive(false);

            // bildirim
            var to = Rect("Bildirim", hud, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(760, 52));
            toastBg = Panel(to, CInk);
            toastT = Label(to, "", 20, CFg, TextAnchor.MiddleCenter);
            toastCG = to.gameObject.AddComponent<CanvasGroup>(); toastCG.alpha = 0; toastCG.blocksRaycasts = false;

            // sonuç kartı
            var rc = Rect("Sonuc", hud, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, 20), new Vector2(430, 230));
            Panel(rc, CPanel);
            resultT = LabelAt(rc, "", 18, CFg, new Vector2(18, -14), new Vector2(396, 210));
            resultGO = rc.gameObject; resultGO.SetActive(false);

            var help = Rect("Yardim", hud, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(20, 20), new Vector2(520, 90));
            var ht = Label(help, "<b>WASD</b> yürü · <b>Shift</b> koş · <b>C</b> çömel · <b>E</b> etkileşim\n<b>1-7</b> ya da tekerlek: alet · <b>X</b> bırak · <b>Sol tık</b> kullan · <b>Q</b> koli\n<b>Esc</b> duraklat ve ayarlar", 15, new Color(1, 1, 1, 0.85f), TextAnchor.LowerLeft);
            ht.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.6f);

            var lh = Rect("KilitIpucu", hud, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -140), new Vector2(460, 46));
            Panel(lh, CInk);
            Label(lh, "Ekrana tıkla: fareyle bakmayı başlat", 19, CWater, TextAnchor.MiddleCenter);
            lockHint = lh.gameObject;

            labels = Rect("Etiketler", hud, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            labels.SetAsFirstSibling();
        }

        // ---------- ana menü ----------
        void BuildMenu()
        {
            var bg = Rect("AnaMenu", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Panel(bg, CDim, false);
            var card = Rect("Kart", bg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 640));
            Panel(card, CInk);
            LabelAt(card, "Köpük <color=#3fc3dc>Garaj</color> İşletmesi", 60, CFg, new Vector2(40, -30), new Vector2(1000, 80), TextAnchor.UpperLeft, FontStyle.Bold);
            LabelAt(card, "Kendi oto yıkama işletmeni yönet. Dükkânı aç, kuyruğa giren müşterilerin araçlarını yıka, malzeme siparişi ver, kolileri rafa diz, fiyatları belirle ve kazancınla işletmeni büyüt.", 20, new Color(0.8f, 0.86f, 0.88f), new Vector2(40, -118), new Vector2(1010, 70));
            LabelAt(card, "BİR İŞ GÜNÜ", 16, CWater, new Vector2(40, -200), new Vector2(500, 24), TextAnchor.UpperLeft, FontStyle.Bold);
            LabelAt(card, "• Kapının yanındaki tabeladan dükkânı aç.\n• Boş bölmeye giren aracı istenen hizmete göre yıka: ön yıkama, köpük, eldiven, durulama, kurulama, istenirse cila.\n• Bitince bölmedeki ekrandan teslim et.\n• Malzeme bitmeden ofisteki bilgisayardan sipariş ver, gelen kolileri rafa taşı.\n• Saat 20:00'de dükkân kapanır, gün sonu hesabı çıkar.", 18, new Color(0.8f, 0.86f, 0.88f), new Vector2(40, -230), new Vector2(500, 300));
            LabelAt(card, "KONTROLLER", 16, CWater, new Vector2(580, -200), new Vector2(480, 24), TextAnchor.UpperLeft, FontStyle.Bold);
            LabelAt(card, "<b>WASD</b>  yürü, <b>Shift</b> ile koş\n<b>Fare</b>  etrafa bak\n<b>Sol tık</b>  elindeki aleti kullan\n<b>E</b>  bilgisayar, tabela, koli, kova, bölme ekranı; basılı tut: iç temizlik\n<b>1-7</b>  basınçlı su, köpük, jant spreyi, eldiven, havlu, cila, kil bar\n<b>X</b>  aletleri bırak (tabanca askıya döner)\n<b>C</b>  çömel, alt kısımları yıka\n<b>Q</b>  taşıdığın koliyi bırak", 18, new Color(0.8f, 0.86f, 0.88f), new Vector2(580, -230), new Vector2(480, 300));
            Fit(LabelAt(card, "Araç modelleri (CC BY 4.0): \"Car Concept\", Eric Chadwick / Darmstadt Graphics Group (Khronos glTF Sample Assets); Milano, Kiri, Urban, Ace, Compact, Sigil, Tozzo, Conquer ve Shvan, Daniel Zhabotinsky (Sketchfab).", 13, CMuted, new Vector2(40, -556), new Vector2(330, 88)), 9, 13);
            menuNote = LabelAt(card, "", 17, CWarn, new Vector2(40, -500), new Vector2(1020, 50));
            LabelAt(card, $"Sürüm {Application.version}", 14, CMuted, new Vector2(860, -24), new Vector2(210, 22), TextAnchor.UpperRight);
            var row = Rect("Dugmeler", card, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 36), new Vector2(690, 56));
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 14; hl.childAlignment = TextAnchor.MiddleRight; hl.childControlWidth = false; hl.childControlHeight = false;
            Btn(row, "Ayarlar", CGhost, CFg, OpenSettings, new Vector2(150, 54));
            Btn(row, "Çıkış", CGhost, CFg, Application.Quit, new Vector2(110, 54));
            Btn(row, "Ortak oyun", CGhost, CFg, OpenCoop, new Vector2(180, 54));
            Btn(row, "Oyna", CWater, CDark, OpenSlots, new Vector2(200, 54));
            menuPanel = bg.gameObject;
        }

        public void StartGame()
        {
            menuPanel.SetActive(false); slotPanel.SetActive(false);
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            GameManager.I.Begin();
            if (hostOnStart) { hostOnStart = false; HostNow(); }
        }

        /// Açık dükkânı ortak oyuna açar: aynı ağdaki arkadaşlar bu bilgisayarın adresiyle katılır
        /// Önce internete açar (davet kodu); olmazsa yerel ağa (adres)
        public void HostNow()
        {
            if (Net.Active || Net.Busy) return;
            hostNote = null;
            Toast("Davet kodu alınıyor…", true);
            Net.HostOnline(ok =>
            {
                if (ok) Toast($"Dükkân internete açık. Davet kodu: {Net.JoinCode}  (Esc menüsünde de yazar)", true);
                else
                {
                    hostNote = Net.LastError;
                    if (GameManager.I.started && Net.Host())
                    {
                        var ips = Net.LocalAddresses();
                        Toast($"İnternet daveti açılamadı; dükkân yerel ağa açıldı. Adres: {(ips.Count > 0 ? ips[0] : "127.0.0.1")}", true);
                    }
                    else Toast(Net.LastError ?? "Ortak oyun açılamadı.");
                }
                if (pausePanel.activeSelf) RenderPause();
            });
        }
        string hostNote;

        static readonly Color CGhost = new Color(1, 1, 1, 0.08f), CDark = new Color(0.02f, 0.13f, 0.15f);
        static void Place(Component c, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2? size = null)
        {
            var rt = (RectTransform)c.transform; rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.anchoredPosition = pos;
            if (size.HasValue) rt.sizeDelta = size.Value;
        }
        RectTransform Modal(string name, Vector2 size, string title)
        {
            var bg = Rect(name, root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Panel(bg, CDim, false);
            var card = Rect("Kart", bg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            Panel(card, CInk);
            LabelAt(card, title, 38, CFg, new Vector2(36, -26), new Vector2(size.x - 72, 50), TextAnchor.UpperLeft, FontStyle.Bold);
            bg.gameObject.SetActive(false);
            return card;
        }
        static VerticalLayoutGroup Column(RectTransform rt, float spacing)
        {
            var vl = rt.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = spacing; vl.childControlHeight = false; vl.childControlWidth = true; vl.childForceExpandHeight = false;
            return vl;
        }

        // ---------- kayıt yuvaları ----------
        GameObject slotPanel; RectTransform slotList; int deleteArm = -1;
        void BuildSlots()
        {
            var card = Modal("Kayitlar", new Vector2(920, 580), "Kayıt seç");
            LabelAt(card, "Her yuva ayrı bir işletme. Oyun her teslimatta, siparişte ve gün sonunda kendiliğinden kaydedilir.", 17, CMuted, new Vector2(36, -80), new Vector2(850, 30));
            slotList = Rect("Liste", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -122), new Vector2(-72, 360));
            Column(slotList, 12);
            var back = Btn(card, "Geri", CGhost, CFg, CloseSlots, new Vector2(140, 48));
            Place(back, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-36, 28));
            slotPanel = card.parent.gameObject;
        }
        public void OpenSlots() { deleteArm = -1; menuPanel.SetActive(false); slotPanel.SetActive(true); RenderSlots(); }
        void CloseSlots()
        {
            slotPanel.SetActive(false);
            if (hostOnStart) { hostOnStart = false; OpenCoop(); }
            else if (!GameManager.I.started) menuPanel.SetActive(true);
        }
        void RenderSlots()
        {
            foreach (Transform c in slotList) Destroy(c.gameObject);
            for (int i = 0; i < SaveSlots.Count; i++)
            {
                int k = i; var info = SaveSlots.Peek(i);
                var r = Rect("Yuva", slotList, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 108));
                Panel(r, new Color(1, 1, 1, 0.04f));
                LabelAt(r, info.exists ? $"YUVA {i + 1} · {Kimlik.Upper(info.player)}" : $"YUVA {i + 1}", 14, CWater, new Vector2(20, -14), new Vector2(480, 20), TextAnchor.UpperLeft, FontStyle.Bold);
                if (info.exists)
                {
                    LabelAt(r, info.shop, 26, CFg, new Vector2(20, -36), new Vector2(480, 36), TextAnchor.UpperLeft, FontStyle.Bold);
                    LabelAt(r, $"Gün {info.day} · {Defs.TL(info.money)} · {info.rep:0.0} ★ · {info.served} araç · {info.time:dd.MM.yyyy HH:mm}", 16, CMuted, new Vector2(20, -74), new Vector2(500, 24));
                }
                else LabelAt(r, "Boş yuva", 24, CMuted, new Vector2(20, -42), new Vector2(480, 36));
                var row = Rect("Dugmeler", r, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(330, 52));
                var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 10; hl.childAlignment = TextAnchor.MiddleRight; hl.childControlWidth = false; hl.childControlHeight = false;
                if (info.exists)
                {
                    bool armed = deleteArm == k;
                    // silme iki tıkla: ilki onay ister
                    Btn(row, armed ? "Emin misin?" : "Sil", armed ? new Color(0.85f, 0.25f, 0.25f) : CGhost, armed ? Color.white : CMuted,
                        () => { if (deleteArm == k) { SaveSlots.Delete(k); deleteArm = -1; } else deleteArm = k; RenderSlots(); }, new Vector2(armed ? 150 : 90, 48));
                    Btn(row, "Devam et", CWater, CDark, () => { GameManager.I.LoadSlot(k); StartGame(); }, new Vector2(150, 48));
                }
                else Btn(row, "Yeni işletme", CWater, CDark, () => OpenNewShop(k), new Vector2(180, 48));
            }
        }

        // ---------- yeni işletme: dükkân adı ve karakter ----------
        GameObject newPanel; InputField shopIn, nameIn;
        int newSlot, newSkin = Kimlik.DefaultSkin, newGlove, newOutfit, ideaI;
        readonly List<(Image ring, int group, int idx)> swatches = new List<(Image, int, int)>();
        readonly Text[] swTitle = new Text[3];
        Image swBare, pvSleeve, pvWrist, pvHand, pvThumb; Text pvShop, pvWho;
        static readonly string[] SwHeads = { "TEN RENGİ", "ELDİVEN", "İŞ KIYAFETİ" };

        InputField Field(Transform parent, Vector2 pos, Vector2 size, string placeholder, int limit)
        {
            var rt = Rect("Giris", parent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), pos, size);
            var bg = Panel(rt, new Color(1, 1, 1, 0.07f));
            var ph = Label(rt, placeholder, 24, new Color(1, 1, 1, 0.28f), TextAnchor.MiddleLeft, FontStyle.Italic);
            ph.rectTransform.sizeDelta = new Vector2(-36, 0);
            var tx = Label(rt, "", 24, CFg, TextAnchor.MiddleLeft, FontStyle.Bold);
            tx.rectTransform.sizeDelta = new Vector2(-36, 0); tx.supportRichText = false;
            var f = rt.gameObject.AddComponent<InputField>();
            f.targetGraphic = bg; f.textComponent = tx; f.placeholder = ph; f.characterLimit = limit; f.lineType = InputField.LineType.SingleLine;
            f.customCaretColor = true; f.caretColor = CWater; f.caretWidth = 2; f.selectionColor = new Color(0.25f, 0.76f, 0.86f, 0.35f);
            return f;
        }

        void Swatch(Transform row, int group, int idx, Kimlik.Swatch sw)
        {
            var rt = Rect("Renk", row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 60));
            var ring = Panel(rt, new Color(1, 1, 1, 0.06f));
            var inner = Rect("Ic", rt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-14, -14));
            var im = Panel(inner, sw.color); im.raycastTarget = false;
            // eldivensiz seçeneği: ten renginde, üstünde çizgi
            if (sw.bare) { swBare = im; Label(inner, "—", 24, new Color(0, 0, 0, 0.5f), TextAnchor.MiddleCenter, FontStyle.Bold); }
            var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = ring;
            b.onClick.AddListener(() => { if (group == 0) newSkin = idx; else if (group == 1) newGlove = idx; else newOutfit = idx; RefreshNewShop(); });
            var le = rt.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = 60; le.preferredHeight = 60;
            swatches.Add((ring, group, idx));
        }

        void BuildNewShop()
        {
            var card = Modal("YeniIsletme", new Vector2(1180, 780), "Yeni işletme");
            LabelAt(card, "Dükkânına bir ad ver ve kendini tanıt. Ad tabelada, ekranda ve müşteri yorumlarında görünür.", 17, CMuted, new Vector2(36, -80), new Vector2(1100, 28));
            const float x = 36;
            LabelAt(card, "DÜKKÂN ADI", 15, CWater, new Vector2(x, -128), new Vector2(300, 22), TextAnchor.UpperLeft, FontStyle.Bold);
            shopIn = Field(card, new Vector2(x, -154), new Vector2(470, 56), Kimlik.DefaultShop, Kimlik.ShopMax);
            var idea = Btn(card, "Ad öner", CGhost, CFg, () => { ideaI = (ideaI + 1) % Kimlik.ShopIdeas.Length; shopIn.text = Kimlik.ShopIdeas[ideaI]; RefreshNewShop(); }, new Vector2(140, 56));
            Place(idea, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x + 484, -154));
            LabelAt(card, "ADIN", 15, CWater, new Vector2(x, -232), new Vector2(300, 22), TextAnchor.UpperLeft, FontStyle.Bold);
            nameIn = Field(card, new Vector2(x, -258), new Vector2(470, 56), Kimlik.DefaultPlayer, Kimlik.PlayerMax);
            shopIn.onValueChanged.AddListener(_ => RefreshNewShop());
            nameIn.onValueChanged.AddListener(_ => RefreshNewShop());
            var lists = new[] { Kimlik.Skins, Kimlik.Gloves, Kimlik.Outfits };
            for (int g = 0; g < 3; g++)
            {
                float y = -342 - g * 110;
                swTitle[g] = LabelAt(card, SwHeads[g], 15, CWater, new Vector2(x, y), new Vector2(620, 22), TextAnchor.UpperLeft, FontStyle.Bold);
                var row = Rect("Renkler", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x - 4, y - 28), new Vector2(620, 64));
                var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 10; hl.childAlignment = TextAnchor.MiddleLeft; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false;
                for (int i = 0; i < lists[g].Length; i++) Swatch(row, g, i, lists[g][i]);
            }

            // önizleme: tabela ve birinci şahısta görünen kol
            const float px = 700, pw = 444;
            LabelAt(card, "ÖNİZLEME", 15, CWater, new Vector2(px, -128), new Vector2(pw, 22), TextAnchor.UpperLeft, FontStyle.Bold);
            var sign = Rect("Tabela", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(px, -154), new Vector2(pw, 132));
            Panel(sign, new Color(0.1f, 0.12f, 0.14f, 1f));
            Panel(Rect("Serit", sign, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(-40, 4)), CWater, false);
            pvShop = LabelAt(sign, "", 44, Color.white, new Vector2(20, -16), new Vector2(pw - 40, 64), TextAnchor.MiddleCenter, FontStyle.Bold);
            Fit(pvShop, 18, 44);
            LabelAt(sign, "OTO YIKAMA · DETAY · CİLA", 15, new Color(0.62f, 0.85f, 0.9f), new Vector2(20, -84), new Vector2(pw - 40, 24), TextAnchor.MiddleCenter, FontStyle.Bold);

            var hand = Rect("El", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(px, -300), new Vector2(pw, 348));
            Panel(hand, new Color(1, 1, 1, 0.04f));
            hand.gameObject.AddComponent<RectMask2D>();
            pvSleeve = Panel(Rect("Kol", hand, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), new Vector2(318, -40), new Vector2(128, 250)), Color.white);
            pvSleeve.rectTransform.localEulerAngles = new Vector3(0, 0, 26);
            Panel(Rect("Reflektor", pvSleeve.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(0, 14)), new Color(0.78f, 0.81f, 0.83f), false);
            pvWrist = Panel(Rect("Bilek", pvSleeve.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, -8), new Vector2(84, 48)), Color.white);
            pvWrist.transform.SetAsFirstSibling();
            pvHand = Panel(Rect("Eldiven", pvWrist.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, -12), new Vector2(110, 116)), Color.white);
            pvThumb = Panel(Rect("Basparmak", pvHand.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(2, -6), new Vector2(38, 80)), Color.white);
            pvThumb.rectTransform.localEulerAngles = new Vector3(0, 0, -24);
            pvWho = LabelAt(hand, "", 22, CFg, new Vector2(20, -262), new Vector2(200, 70));

            var btns = Rect("Dugmeler", card, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-36, 28), new Vector2(600, 56));
            var bl = btns.gameObject.AddComponent<HorizontalLayoutGroup>(); bl.spacing = 14; bl.childAlignment = TextAnchor.MiddleRight; bl.childControlWidth = false; bl.childControlHeight = false;
            Btn(btns, "Geri", CGhost, CFg, CloseNewShop, new Vector2(140, 54));
            Btn(btns, "İşletmeyi aç", CWater, CDark, ConfirmNewShop, new Vector2(240, 54));
            newPanel = card.parent.gameObject;
        }

        public void OpenNewShop(int slot)
        {
            newSlot = slot; slotPanel.SetActive(false); menuPanel.SetActive(false); newPanel.SetActive(true);
            shopIn.text = ""; nameIn.text = "";
            newSkin = Kimlik.DefaultSkin; newGlove = 0; newOutfit = 0; ideaI = Random.Range(0, Kimlik.ShopIdeas.Length);
            RefreshNewShop();
            shopIn.Select(); shopIn.ActivateInputField();
        }
        void CloseNewShop() { newPanel.SetActive(false); slotPanel.SetActive(true); RenderSlots(); }

        /// Test modları için: oluşturma ekranını doldurur.
        public void FillNewShop(string shop, string player, int skin, int glove, int outfit)
        {
            shopIn.text = shop; nameIn.text = player; newSkin = skin; newGlove = glove; newOutfit = outfit; RefreshNewShop();
        }

        public void ConfirmNewShop()
        {
            string shop = Kimlik.Clean(shopIn.text, Kimlik.ShopMax), who = Kimlik.Clean(nameIn.text, Kimlik.PlayerMax);
            var gm = GameManager.I;
            gm.NewGame(newSlot);
            gm.save.shopName = shop == "" ? Kimlik.DefaultShop : shop;
            gm.save.playerName = who == "" ? Kimlik.DefaultPlayer : who;
            gm.save.skin = newSkin; gm.save.glove = newGlove; gm.save.outfit = newOutfit;
            gm.Save();
            newPanel.SetActive(false);
            StartGame();
        }

        void RefreshNewShop()
        {
            foreach (var (ring, g, i) in swatches) ring.color = (g == 0 ? newSkin : g == 1 ? newGlove : newOutfit) == i ? CWater : new Color(1, 1, 1, 0.06f);
            if (swBare) swBare.color = Kimlik.SkinColor(newSkin);
            string[] sel = { Kimlik.Skins[newSkin].name, Kimlik.Gloves[newGlove].name, Kimlik.Outfits[newOutfit].name };
            for (int g = 0; g < 3; g++) swTitle[g].text = $"{SwHeads[g]}  <color=#93a8b1>· {sel[g]}</color>";
            string shop = Kimlik.Clean(shopIn.text, Kimlik.ShopMax); if (shop == "") shop = Kimlik.DefaultShop;
            string who = Kimlik.Clean(nameIn.text, Kimlik.PlayerMax); if (who == "") who = Kimlik.DefaultPlayer;
            pvShop.text = Kimlik.Upper(shop);
            pvWho.text = $"<b>{who}</b>\n<size=15><color=#93a8b1>İşletme sahibi</color></size>";
            pvSleeve.color = Kimlik.OutfitColor(newOutfit);
            pvWrist.color = Kimlik.SkinColor(newSkin);
            pvHand.color = pvThumb.color = Kimlik.GloveColor(newGlove, newSkin);
        }

        // ---------- ortak oyun ----------
        GameObject coopPanel, coopGO; Text coopT, menuNote;
        InputField coopAddr, coopName; Text coopIps, coopStatus, coopJoinT;
        readonly Image[] coopChip = new Image[3]; readonly Text[] coopChipT = new Text[3];
        bool hostOnStart, joining;

        void BuildCoop()
        {
            var card = Modal("OrtakOyun", new Vector2(1180, 720), "Ortak oyun");
            LabelAt(card, "2-4 kişi aynı dükkânda birlikte çalışır. Kasa, araçlar, malzeme ve müşteriler ortaktır; dükkân, kuran kişinin kaydında ilerler. Arkadaşın başka şehirde de olsa davet koduyla katılır.", 17, CMuted, new Vector2(36, -80), new Vector2(1100, 50));

            // dükkânı aç
            var L = Rect("Kur", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -144), new Vector2(530, 480));
            Panel(L, new Color(1, 1, 1, 0.035f));
            LabelAt(L, "DÜKKÂNINI AÇ, ARKADAŞLARIN GELSİN", 15, CWater, new Vector2(24, -20), new Vector2(482, 22), TextAnchor.UpperLeft, FontStyle.Bold);
            LabelAt(L, "Kayıtlarından birini seç ya da yeni işletme kur. Oyun açılınca ekranda 6 haneli bir <b>davet kodu</b> çıkar; arkadaşların bu kodu yazıp nereden olursa olsun internetten katılır. Modemde ayar gerekmez.", 17, new Color(0.8f, 0.86f, 0.88f), new Vector2(24, -52), new Vector2(482, 110));
            LabelAt(L, "İNTERNET YOKSA: AYNI MODEMDEKİLER BU ADRESİ YAZAR", 13, CMuted, new Vector2(24, -176), new Vector2(482, 20), TextAnchor.UpperLeft, FontStyle.Bold);
            coopIps = LabelAt(L, "", 24, CFg, new Vector2(24, -200), new Vector2(482, 170), TextAnchor.UpperLeft, FontStyle.Bold);
            var hb = Btn(L, "Kayıt seç ve dükkânı aç", CWater, CDark, () => { hostOnStart = true; coopPanel.SetActive(false); OpenSlots(); }, new Vector2(330, 54));
            Place(hb, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(24, 24));

            // arkadaşının dükkânına katıl
            var R = Rect("Katil", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(590, -144), new Vector2(554, 480));
            Panel(R, new Color(1, 1, 1, 0.035f));
            LabelAt(R, "ARKADAŞININ DÜKKÂNINA KATIL", 15, CWater, new Vector2(24, -20), new Vector2(506, 22), TextAnchor.UpperLeft, FontStyle.Bold);
            LabelAt(R, "DAVET KODU (YA DA AYNI AĞDAYSAN ADRES)", 13, CMuted, new Vector2(24, -56), new Vector2(506, 20), TextAnchor.UpperLeft, FontStyle.Bold);
            coopAddr = Field(R, new Vector2(24, -78), new Vector2(506, 56), "ör. K7Q2XD  ya da  192.168.1.20", 64);
            LabelAt(R, "ADIN", 13, CMuted, new Vector2(24, -148), new Vector2(200, 20), TextAnchor.UpperLeft, FontStyle.Bold);
            coopName = Field(R, new Vector2(24, -170), new Vector2(506, 56), Kimlik.DefaultPlayer, Kimlik.PlayerMax);
            LabelAt(R, "GÖRÜNÜŞÜN (TIKLAYINCA DEĞİŞİR)", 13, CMuted, new Vector2(24, -240), new Vector2(506, 20), TextAnchor.UpperLeft, FontStyle.Bold);
            for (int g = 0; g < 3; g++)
            {
                int gg = g;
                var b = Btn(R, "", CGhost, CFg, () => CycleLook(gg), new Vector2(160, 48));
                Place(b, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24 + g * 173, -262));
                var t = b.GetComponentInChildren<Text>(); coopChipT[g] = t;
                t.alignment = TextAnchor.MiddleLeft; t.rectTransform.offsetMin = new Vector2(44, 0); t.rectTransform.offsetMax = new Vector2(-6, 0);
                Fit(t, 10, 16);
                coopChip[g] = Panel(Rect("Renk", b.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(26, 26)), Color.white);
                coopChip[g].raycastTarget = false;
            }
            coopStatus = LabelAt(R, "", 17, CMuted, new Vector2(24, -326), new Vector2(506, 70));
            var jb = Btn(R, "Katıl", CWater, CDark, JoinClicked, new Vector2(190, 54));
            Place(jb, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 24));
            coopJoinT = jb.GetComponentInChildren<Text>();

            var back = Btn(card, "Geri", CGhost, CFg, CloseCoop, new Vector2(140, 48));
            Place(back, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-36, 26));
            coopPanel = card.parent.gameObject;
        }

        public void OpenCoop()
        {
            menuPanel.SetActive(false); coopPanel.SetActive(true);
            var ips = Net.LocalAddresses();
            coopIps.text = (ips.Count > 0 ? string.Join("\n", ips.GetRange(0, Mathf.Min(3, ips.Count))) : "Ağ bağlantısı bulunamadı") + $"\n<size=16><color=#93a8b1>kapı {Net.Port}</color></size>";
            coopAddr.text = OrtakGiris.Address; coopName.text = OrtakGiris.Name;
            if (!joining) { coopStatus.text = Net.LastError ?? ""; coopStatus.color = CBad; }
            menuNote.text = "";
            RefreshCoop();
        }
        void CloseCoop()
        {
            if (joining) { joining = false; Net.Leave(); }
            coopPanel.SetActive(false);
            if (!GameManager.I.started) menuPanel.SetActive(true);
        }
        void CycleLook(int g)
        {
            if (g == 0) OrtakGiris.Skin = (OrtakGiris.Look().skin + 1) % Kimlik.Skins.Length;
            else if (g == 1) OrtakGiris.Glove = (OrtakGiris.Look().glove + 1) % Kimlik.Gloves.Length;
            else OrtakGiris.Outfit = (OrtakGiris.Look().outfit + 1) % Kimlik.Outfits.Length;
            RefreshCoop();
        }
        void RefreshCoop()
        {
            var me = OrtakGiris.Look();
            coopChip[0].color = Kimlik.SkinColor(me.skin); coopChipT[0].text = Kimlik.Skins[me.skin].name;
            coopChip[1].color = Kimlik.GloveColor(me.glove, me.skin); coopChipT[1].text = Kimlik.Gloves[me.glove].name;
            coopChip[2].color = Kimlik.OutfitColor(me.outfit); coopChipT[2].text = Kimlik.Outfits[me.outfit].name;
            coopJoinT.text = joining ? "Vazgeç" : "Katıl";
        }
        void JoinClicked()
        {
            if (joining)
            {
                joining = false; Net.Leave();
                coopStatus.text = "Bağlantı iptal edildi."; coopStatus.color = CMuted; RefreshCoop(); return;
            }
            if (Net.Busy) return;
            OrtakGiris.Address = coopAddr.text.Trim(); OrtakGiris.Name = Kimlik.Clean(coopName.text, Kimlik.PlayerMax); PlayerPrefs.Save();
            var me = OrtakGiris.Look();
            string target = OrtakGiris.Address;
            if (Net.LooksLikeCode(target))
            {
                string code = Net.CleanCode(target);
                joining = true;
                coopStatus.text = $"{code} davet koduyla dükkân aranıyor…"; coopStatus.color = CWater;
                RefreshCoop();
                Net.JoinOnline(code, me.name, me.skin, me.glove, me.outfit, ok =>
                {
                    if (!joining) return;
                    if (!ok) { joining = false; coopStatus.text = Net.LastError ?? "Bağlanılamadı."; coopStatus.color = CBad; RefreshCoop(); return; }
                    coopStatus.text = "Dükkân bulundu, bağlanılıyor…";
                });
                return;
            }
            if (!Net.Join(target, me.name, me.skin, me.glove, me.outfit)) { coopStatus.text = Net.LastError; coopStatus.color = CBad; return; }
            joining = true;
            coopStatus.text = $"{(target == "" ? "127.0.0.1" : target)} adresindeki dükkâna bağlanılıyor…"; coopStatus.color = CWater;
            RefreshCoop();
        }
        /// Test modları için: katılma ekranını doldurup bağlanır
        public void JoinCoop(string address, string name)
        {
            if (!Net.Active && !Net.Busy) joining = false;
            OpenCoop(); coopAddr.text = address; coopName.text = name; JoinClicked();
        }
        /// Kurucunun dükkânı yüklendi: menüler kapanır, oyun başlar
        public void StartGuest()
        {
            joining = false; hostOnStart = false;
            coopPanel.SetActive(false); menuPanel.SetActive(false); slotPanel.SetActive(false); newPanel.SetActive(false);
            settingsPanel.SetActive(false); underSettings = null;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            GameManager.I.BeginGuest();
        }
        /// Katılma olmadı (adres yanlış, dükkân dolu, sürüm farklı, kurucu kapattı)
        public void CoopFailed()
        {
            joining = false;
            if (!GameManager.I.started && !coopPanel.activeSelf) { menuPanel.SetActive(false); coopPanel.SetActive(true); }
            coopStatus.text = Net.LastError ?? "Bağlantı kurulamadı."; coopStatus.color = CBad;
            RefreshCoop();
        }
        static string PlayerList()
        {
            var names = new List<string>();
            foreach (var p in Net.Players.Values) names.Add(p.id == Net.HostId ? p.name + " (kurucu)" : p.name);
            return string.Join(", ", names);
        }

        // ---------- ayarlar ----------
        GameObject settingsPanel; RectTransform setList;
        void BuildSettings()
        {
            var card = Modal("Ayarlar", new Vector2(880, 760), "Ayarlar");
            setList = Rect("Liste", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -92), new Vector2(-72, 580));
            Column(setList, 4);
            var close = Btn(card, "Kapat", CWater, CDark, CloseSettings, new Vector2(150, 48));
            Place(close, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-36, 26));
            var reset = Btn(card, "Varsayılanlar", CGhost, CFg, () =>
            {
                foreach (var k in new[] { "kalite", "tamekran", "genislik", "yukseklik", "vsync", "hassasiyet", "tersy", "gorus", "sallanma", "ses", "ortam" }) PlayerPrefs.DeleteKey("ayar." + k);
                GameSettings.Apply(true); RenderSettings();
            }, new Vector2(190, 48));
            Place(reset, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(36, 26));
            settingsPanel = card.parent.gameObject;
        }
        // ayarlar açıkken altındaki panel gizlenir; yarı saydam kartlar üst üste binmesin
        GameObject underSettings;
        public void OpenSettings()
        {
            underSettings = pausePanel.activeSelf ? pausePanel : menuPanel.activeSelf ? menuPanel : null;
            if (underSettings) underSettings.SetActive(false);
            settingsPanel.SetActive(true); RenderSettings();
        }
        void CloseSettings() { settingsPanel.SetActive(false); PlayerPrefs.Save(); if (underSettings) underSettings.SetActive(true); underSettings = null; }

        RectTransform SetRow(string title, float controlW)
        {
            var r = Rect("Ayar", setList, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 54));
            Panel(r, new Color(1, 1, 1, 0.035f));
            LabelAt(r, title, 20, CFg, new Vector2(18, -14), new Vector2(380, 28));
            return Rect("Kontrol", r, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, 0), new Vector2(controlW, 42));
        }
        void Choice(string title, string value, UnityAction prev, UnityAction next)
        {
            var c = SetRow(title, 330);
            var b1 = Btn(c, "‹", CGhost, CFg, () => { prev(); RenderSettings(); }, new Vector2(48, 40));
            Place(b1, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero);
            Label(c, value, 20, CFg, TextAnchor.MiddleCenter, FontStyle.Bold);
            var b2 = Btn(c, "›", CGhost, CFg, () => { next(); RenderSettings(); }, new Vector2(48, 40));
            Place(b2, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero);
        }
        void Toggle(string title, bool on, UnityAction<bool> set)
        {
            var c = SetRow(title, 160);
            var b = Btn(c, on ? "Açık" : "Kapalı", on ? new Color(0.25f, 0.76f, 0.86f, 0.9f) : CGhost, on ? CDark : CMuted, () => { set(!on); RenderSettings(); }, new Vector2(160, 40));
            Place(b, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }
        void SliderRow(string title, float min, float max, float val, System.Func<float, string> fmt, UnityAction<float> set)
        {
            var c = SetRow(title, 400);
            var valT = Label(c, fmt(val), 19, CFg, TextAnchor.MiddleRight, FontStyle.Bold);
            Place(valT, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(80, 0));
            var sr = Rect("Kaydirac", c, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(300, 28));
            var track = Rect("Ray", sr, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 8));
            Panel(track, new Color(1, 1, 1, 0.12f));
            var fillArea = Rect("DolguAlani", sr, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-14, 8));
            var fill = Rect("Dolgu", fillArea, Vector2.zero, new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14, 0));
            Panel(fill, CWater);
            var handleArea = Rect("TutamakAlani", sr, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-14, 0));
            var handle = Rect("Tutamak", handleArea, Vector2.zero, new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18, 0));
            var hImg = Panel(handle, CFg);
            var s = sr.gameObject.AddComponent<Slider>();
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = hImg; s.direction = Slider.Direction.LeftToRight;
            s.minValue = min; s.maxValue = max; s.SetValueWithoutNotify(val);
            s.onValueChanged.AddListener(v => { set(v); valT.text = fmt(v); });
        }
        void RenderSettings()
        {
            foreach (Transform c in setList) Destroy(c.gameObject);
            int q = GameSettings.Quality;
            Choice("Grafik kalitesi", GameSettings.QualityNames[q], () => { GameSettings.Quality = (q + 2) % 3; GameSettings.Apply(false); }, () => { GameSettings.Quality = (q + 1) % 3; GameSettings.Apply(false); });
            var res = GameSettings.Resolutions();
            int rw = GameSettings.ResW > 0 ? GameSettings.ResW : Screen.width, rh = GameSettings.ResH > 0 ? GameSettings.ResH : Screen.height;
            int ri = res.FindIndex(v => v.x == rw && v.y == rh);
            if (ri < 0) { ri = 0; for (int i = 0; i < res.Count; i++) if (res[i].x <= rw) ri = i; }
            void SetRes(int d) { int n = Mathf.Clamp(ri + d, 0, res.Count - 1); GameSettings.ResW = res[n].x; GameSettings.ResH = res[n].y; GameSettings.Apply(true); }
            Choice("Çözünürlük", $"{rw} × {rh}", () => SetRes(-1), () => SetRes(1));
            Toggle("Tam ekran", GameSettings.Fullscreen, v => { GameSettings.Fullscreen = v; GameSettings.Apply(true); });
            Toggle("Dikey eşitleme (V-Sync)", GameSettings.VSync, v => { GameSettings.VSync = v; GameSettings.Apply(false); });
            SliderRow("Görüş açısı", 55, 95, GameSettings.Fov, v => $"{v:0}°", v => { GameSettings.Fov = v; GameSettings.Apply(false); });
            SliderRow("Fare hassasiyeti", 0.02f, 0.4f, GameSettings.Sensitivity, v => $"{v * 10:0.0}", v => GameSettings.Sensitivity = v);
            Toggle("Fareyi ters çevir (dikey)", GameSettings.InvertY, v => GameSettings.InvertY = v);
            Toggle("Kamera sallanması ve sarsıntı", GameSettings.CameraSway, v => GameSettings.CameraSway = v);
            SliderRow("Ana ses", 0, 1, GameSettings.Master, v => $"%{v * 100:0}", v => { GameSettings.Master = v; AudioListener.volume = v; });
            SliderRow("Ortam sesleri (şehir, yağmur, kuşlar)", 0, 1, GameSettings.Ambient, v => $"%{v * 100:0}", v => GameSettings.Ambient = v);
        }

        // ---------- duraklatma ----------
        GameObject pausePanel; Text pauseTitle, pauseNote, pauseMenuT, pauseQuitT, pauseHostT; Button pauseHost;
        void PauseHostClicked()
        {
            if (!Net.Active && !Net.Busy) { Time.timeScale = 1; AudioListener.pause = false; HostNow(); }
            else if (!string.IsNullOrEmpty(Net.JoinCode)) { GUIUtility.systemCopyBuffer = Net.JoinCode; Toast($"Davet kodu kopyalandı: {Net.JoinCode}", true); }
            RenderPause();
        }
        void BuildPause()
        {
            var card = Modal("Duraklat", new Vector2(560, 680), "Duraklatıldı");
            pauseTitle = card.GetComponentInChildren<Text>();
            var col = Rect("Dugmeler", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(-72, 340));
            Column(col, 12);
            Btn(col, "Devam et", CWater, CDark, Resume, new Vector2(420, 56));
            Btn(col, "Ayarlar", CGhost, CFg, OpenSettings, new Vector2(420, 56));
            pauseHost = Btn(col, "Arkadaşlarını çağır (ortak oyun)", CGhost, CFg, PauseHostClicked, new Vector2(420, 56));
            pauseHostT = pauseHost.GetComponentInChildren<Text>();
            pauseMenuT = Btn(col, "Kaydet ve ana menüye dön", CGhost, CFg, ToMenu, new Vector2(420, 56)).GetComponentInChildren<Text>();
            pauseQuitT = Btn(col, "Kaydet ve çık", CGhost, CFg, () => { GameManager.I.Save(); if (Net.Active) Net.Leave(); Application.Quit(); }, new Vector2(420, 56)).GetComponentInChildren<Text>();
            pauseNote = LabelAt(card, "", 15, CMuted, new Vector2(36, -460), new Vector2(488, 190));
            pausePanel = card.parent.gameObject;
        }
        void RenderPause()
        {
            bool coop = Net.Active, guest = Net.IsClient;
            string code = Net.JoinCode;
            pauseTitle.text = coop || Net.Busy ? "Menü" : "Duraklatıldı";
            pauseHost.gameObject.SetActive(!guest && (!coop || !string.IsNullOrEmpty(code)));
            pauseHost.interactable = !Net.Busy;
            pauseHostT.text = Net.Busy ? "Davet kodu alınıyor…" : coop ? $"Davet kodunu kopyala ({code})" : "Arkadaşlarını çağır (ortak oyun)";
            pauseMenuT.text = guest ? "Ortak oyundan ayrıl" : "Kaydet ve ana menüye dön";
            pauseQuitT.text = guest ? "Ayrıl ve oyunu kapat" : "Kaydet ve çık";
            if (!coop) pauseNote.text = "Ana menüye dönersen içinde olduğun gün sabahtan yeniden başlar. Kasa, stok ve geliştirmeler korunur.\n\n<b>Arkadaşlarını çağır</b>: dükkân internete açılır, ekrana çıkan davet kodunu arkadaşların Ortak oyun > Katıl ekranına yazar.";
            else if (guest) pauseNote.text = $"<color=#3fc3dc><b>ORTAK OYUN</b></color> · {PlayerList()}\nDükkân kurucunun kaydında ilerler. Bu menü açıkken oyun durmaz, diğerleri çalışmaya devam eder.";
            else
            {
                var ips = Net.LocalAddresses();
                string where = !string.IsNullOrEmpty(code) ? $"davet kodu <size=26><b><color=#f3c24b>{code}</color></b></size>"
                    : $"yerel ağ · adres <b>{(ips.Count > 0 ? string.Join(", ", ips.GetRange(0, Mathf.Min(2, ips.Count))) : "127.0.0.1")}</b>";
                pauseNote.text = $"<color=#3fc3dc><b>ORTAK OYUN AÇIK</b></color> · {where}\n{PlayerList()}\n{(hostNote != null && string.IsNullOrEmpty(code) ? $"<color=#ff9a45>{hostNote}</color>\n" : "")}Bu menü açıkken oyun durmaz. Ana menüye dönersen dükkân kaydedilir ve herkesin bağlantısı kopar.";
            }
        }
        public bool Paused => pausePanel && (pausePanel.activeSelf || underSettings == pausePanel);
        /// Kaydeder ve sahneyi baştan yükler: ana menü yeniden açılır.
        public void ToMenu()
        {
            GameManager.I.Save();
            if (Net.Active) Net.Leave();
            Time.timeScale = 1; AudioListener.pause = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }
        public void Pause()
        {
            pausePanel.SetActive(true); RenderPause();
            // ortak oyunda dünya durmaz
            if (!Net.Active) { Time.timeScale = 0; AudioListener.pause = true; }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        public void Resume()
        {
            settingsPanel.SetActive(false); underSettings = null; pausePanel.SetActive(false); Time.timeScale = 1; AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        }
        /// Mağaza görüntüleri için arayüzü gizler
        CanvasGroup hudCG; bool hudOff;
        public void SetHud(bool on) { hudOff = !on; }

        // ---------- yönetim bilgisayarı ----------
        void BuildPC()
        {
            var bg = Rect("Yonetim", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Panel(bg, CDim, false);
            var card = Rect("Kart", bg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180, 760));
            Panel(card, CInk);
            LabelAt(card, "Yönetim paneli", 38, CFg, new Vector2(34, -26), new Vector2(400, 50), TextAnchor.UpperLeft, FontStyle.Bold);
            var tabs = Rect("Sekmeler", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(322, -28), new Vector2(724, 48));
            var hl = tabs.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 4; hl.childControlWidth = false; hl.childControlHeight = false;
            string[] tn = { "Malzeme", "Fiyatlar", "Geliştirme", "Personel", "Yorumlar", "Bugün", "Kariyer" };
            for (int i = 0; i < tn.Length; i++)
            {
                int k = i;
                var tb = Btn(tabs, tn[i], new Color(1, 1, 1, 0.08f), CFg, () => { pcTab = k; RenderPC(); }, new Vector2(100, 44));
                tb.GetComponentInChildren<Text>().fontSize = 18;
                tabBgs.Add(tb.GetComponent<Image>());
            }
            var close = Btn(card, "Kapat", new Color(1, 1, 1, 0.08f), CFg, ClosePC, new Vector2(96, 44));
            var crt = close.GetComponent<RectTransform>(); crt.anchorMin = crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(1, 1); crt.anchoredPosition = new Vector2(-30, -28);
            pcInfo = LabelAt(card, "", 18, new Color(0.8f, 0.86f, 0.88f), new Vector2(34, -96), new Vector2(1110, 50));
            pcBody = Rect("Icerik", card, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(-68, -180));
            var vl = pcBody.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = 10; vl.childControlHeight = false; vl.childControlWidth = true; vl.childForceExpandHeight = false;
            pcPanel = bg.gameObject; pcPanel.SetActive(false);
        }

        public void OpenPCTab(int tab) { pcTab = tab; OpenPC(); }
        public void OpenPC() { pcPanel.SetActive(true); Cursor.lockState = CursorLockMode.None; Cursor.visible = true; RenderPC(); }
        public void ClosePC() { pcPanel.SetActive(false); }
        /// Ortak oyunda kasa ya da stok değişince açık paneli tazeler
        public void RefreshPC() { if (pcPanel.activeSelf) RenderPC(); }

        RectTransform Row(string title, string desc, string value, Color valueColor)
        {
            var r = Rect("Satir", pcBody, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 84));
            Panel(r, new Color(1, 1, 1, 0.04f));
            LabelAt(r, title, 22, CFg, new Vector2(18, -12), new Vector2(640, 30), TextAnchor.UpperLeft, FontStyle.Bold);
            LabelAt(r, desc, 16, CMuted, new Vector2(18, -44), new Vector2(680, 40));
            var v = LabelAt(r, value, 22, valueColor, new Vector2(700, -26), new Vector2(170, 34), TextAnchor.UpperRight, FontStyle.Bold);
            return r;
        }
        Button RowButton(RectTransform r, string label, bool enabled, UnityAction a, Color bg, Color fg, float x = -18, float w = 190)
        {
            var b = Btn(r, label, bg, fg, a, new Vector2(w, 50));
            var rt = b.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(1, 0.5f); rt.pivot = new Vector2(1, 0.5f); rt.anchoredPosition = new Vector2(x, 0);
            b.interactable = enabled;
            return b;
        }

        void RenderPC()
        {
            foreach (Transform c in pcBody) Destroy(c.gameObject);
            var gm = GameManager.I; var s = gm.save;
            for (int i = 0; i < tabBgs.Count; i++) tabBgs[i].color = i == pcTab ? new Color(0.25f, 0.76f, 0.86f, 0.35f) : new Color(1, 1, 1, 0.08f);
            if (pcTab == CareerTab) { RenderCareer(); return; }
            if (pcTab == 0)
            {
                pcInfo.text = $"Siparişler yaklaşık 20 saniyede kapıdaki teslimat alanına bırakılır. Kolileri E ile alıp ofisteki rafa taşı.   Kasa: <color=#f3c24b><b>{Defs.TL(s.money)}</b></color>   Yoldaki koli: {gm.pending.Count}";
                for (int k = 0; k < 3; k++)
                {
                    var d = Defs.Supplies[k]; int kk = k;
                    var r = Row($"{d.name} · {d.pack} {d.unit}", $"{d.desc}. Rafta {s.stock[k]:0.0} {d.unit} var.", Defs.TL(d.price), CCash);
                    RowButton(r, "Sipariş ver", s.money >= d.price, () => { gm.Order(kk); RenderPC(); }, CCash, new Color(0.16f, 0.11f, 0));
                }
            }
            else if (pcTab == 1)
            {
                pcInfo.text = "Fiyat yükseldikçe kazanç artar ama daha az müşteri gelir ve bahşiş azalır.";
                for (int k = 0; k < Defs.Services.Length; k++)
                {
                    var d = Defs.Services[k]; int kk = k;
                    float ratio = (float)s.prices[k] / d.basePrice;
                    string dem = ratio < 0.9f ? "Talep yüksek" : ratio < 1.15f ? "Talep normal" : ratio < 1.35f ? "Talep düşük" : "Çok pahalı";
                    bool lockedSvc = !Kariyer.ServiceOpen(k);
                    var r = Row(d.name + (lockedSvc ? $"  ·  Seviye {Kariyer.ServiceLevel[k]}'de açılır" : ""), $"Piyasa {Defs.TL(d.basePrice)}, orta boy araç; küçükte %10 az, SUV'de %20, pikap ve minibüste %40 fazla · {dem} · hedef temizlik %{Mathf.RoundToInt(d.clean * 100)}{(d.wax > 0 ? $", cila %{Mathf.RoundToInt(d.wax * 100)}" : "")}{(d.interior ? ", iç temizlik dahil" : "")}", Defs.TL(s.prices[k]), CCash);
                    RowButton(r, "+25", true, () => { gm.ChangePrice(kk, 25); RenderPC(); }, new Color(1, 1, 1, 0.1f), CFg, -18, 80);
                    RowButton(r, "−25", true, () => { gm.ChangePrice(kk, -25); RenderPC(); }, new Color(1, 1, 1, 0.1f), CFg, -108, 80);
                }
            }
            else if (pcTab == 2)
            {
                pcInfo.text = $"Kasa: <color=#f3c24b><b>{Defs.TL(s.money)}</b></color>";
                for (int k = 0; k < Defs.Upgrades.Length; k++)
                {
                    var u = Defs.Upgrades[k]; int kk = k; int lv = s.upg[k]; bool max = lv >= u.levels.Length - 1;
                    var r = Rect("Satir", pcBody, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 56));
                    Panel(r, new Color(1, 1, 1, 0.04f));
                    LabelAt(r, u.name, 20, CFg, new Vector2(18, -6), new Vector2(400, 28), TextAnchor.UpperLeft, FontStyle.Bold);
                    LabelAt(r, $"{u.desc} Şu an: {u.levels[lv]}{(max ? "" : " → " + u.levels[lv + 1])}", 15, CMuted, new Vector2(18, -32), new Vector2(720, 24));
                    LabelAt(r, max ? "" : Defs.TL(u.costs[lv]), 20, CCash, new Vector2(720, -18), new Vector2(150, 30), TextAnchor.UpperRight, FontStyle.Bold);
                    bool lockedUp = !max && !Kariyer.UpgradeOpen(k);
                    RowButton(r, max ? "Tamam" : lockedUp ? $"Seviye {Kariyer.UpgradeLevel(k, lv)}" : "Satın al", !max && !lockedUp && s.money >= u.costs[lv], () => { gm.BuyUpgrade(kk); RenderPC(); }, max || lockedUp ? new Color(1, 1, 1, 0.08f) : CCash, max || lockedUp ? CFg : new Color(0.16f, 0.11f, 0));
                }
            }
            else if (pcTab == 3)
            {
                pcInfo.text = $"Kasa: <color=#f3c24b><b>{Defs.TL(s.money)}</b></color>";
                var r = Row("Çırak", $"Sen başka işlerdeyken boş bölmedeki aracı kendisi yıkayıp teslim eder. Hızlıdır ama özensizdir: alt kısımları atlayabilir, eldiveni kirli kalabilir. Senin dokunduğun araca karışmaz. Günlük ücret {Defs.TL(Defs.ApprenticeWage)}, gün sonunda ödenir.", s.apprentice ? "Çalışıyor" : "Yok", s.apprentice ? CGood : CMuted);
                r.sizeDelta = new Vector2(0, 110);
                bool lockedAp = !s.apprentice && s.level < Kariyer.ApprenticeLevel;
                RowButton(r, s.apprentice ? "İşten çıkar" : lockedAp ? $"Seviye {Kariyer.ApprenticeLevel}" : "İşe al", !lockedAp, () => { gm.SetApprentice(!s.apprentice); RenderPC(); }, s.apprentice || lockedAp ? new Color(1, 1, 1, 0.1f) : CCash, s.apprentice || lockedAp ? CFg : new Color(0.16f, 0.11f, 0));
                if (Apprentice.I) AddSum("Şu an", Apprentice.I.Status);
            }
            else if (pcTab == 4)
            {
                int n = s.reviews.Count; float avg = 0; foreach (var rv in s.reviews) avg += rv.stars; avg = n > 0 ? avg / n : 0;
                pcInfo.text = $"Son {n} yorum · ortalama {(n > 0 ? avg.ToString("0.0") : "–")} ★ · sadık müşteri: {s.regulars.Count} (memnun kalan müşteriler tekrar gelir ve daha çok bahşiş bırakır)";
                for (int i = 0; i < Mathf.Min(7, n); i++)
                {
                    var rv = s.reviews[i];
                    var r = Rect("Yorum", pcBody, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 72));
                    Panel(r, new Color(1, 1, 1, 0.04f));
                    LabelAt(r, $"<color=#f3c24b>{new string((char)0x2605, rv.stars)}</color><color=#3a4448>{new string((char)0x2605, 5 - rv.stars)}</color>  <b>{rv.name}</b>  <color=#93a8b1>· {Defs.Services[Mathf.Clamp(rv.service, 0, Defs.Services.Length - 1)].name} · Gün {rv.day}</color>", 18, CFg, new Vector2(18, -8), new Vector2(1050, 28));
                    LabelAt(r, $"<i>“{rv.text}”</i>", 16, new Color(0.8f, 0.86f, 0.88f), new Vector2(18, -38), new Vector2(1050, 28));
                }
                if (n == 0) AddSum("Henüz yorum yok", "");
            }
            else
            {
                var d = gm.day;
                pcInfo.text = $"Bugünün özeti · hava {gm.Weather.name.ToLowerInvariant()}, yarın {Defs.Weathers[s.weatherTomorrow].name.ToLowerInvariant()}";
                AddSum("Hizmet geliri", Defs.TL(d.revenue)); AddSum("Bahşiş", Defs.TL(d.tips));
                AddSum("Su ve elektrik", "−" + Defs.TL(d.utility)); AddSum("Malzeme alımı", "−" + Defs.TL(d.supplies));
                AddSum("Günlük kira (gün sonunda)", "−" + Defs.TL(Defs.Rent));
                if (s.apprentice) AddSum("Çırak ücreti (gün sonunda)", "−" + Defs.TL(Defs.ApprenticeWage));
                AddSum("Hedef ve sözleşme ödülleri", Defs.TL(d.goalMoney));
                AddSum("Yıkanan / kaçırılan", $"{d.served} / {d.lost}");
                AddSum("Kazanılan tecrübe", $"{d.xp} TP · seviye {s.level}");
                AddSum("Bugünkü ortalama puan", d.served > 0 ? $"{(float)d.ratingSum / d.served:0.0} ★" : "–");
                var r = Rect("Satir", pcBody, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 70));
                LabelAt(r, gm.CanEndDay ? "Gün sonu hesabını görüp yeni güne geçebilirsin." : "Günü bitirmek için dükkânı kapat ve bölmelerdeki ile kuyruktaki araçları bitir.", 16, CMuted, new Vector2(0, -20), new Vector2(760, 40));
                RowButton(r, "Günü bitir", gm.CanEndDay, () => { ClosePC(); gm.EndDay(); }, CWater, new Color(0.02f, 0.13f, 0.15f), 0, 200);
            }
        }
        void AddSum(string k, string v)
        {
            var r = Rect("Ozet", pcBody, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 40));
            LabelAt(r, k, 20, new Color(0.8f, 0.86f, 0.88f), new Vector2(8, -6), new Vector2(600, 30));
            LabelAt(r, v, 22, CFg, new Vector2(760, -4), new Vector2(300, 32), TextAnchor.UpperRight, FontStyle.Bold);
        }

        // ---------- gün sonu ----------
        Text dayText; Button dayBtn;
        void BuildDay()
        {
            var bg = Rect("GunSonu", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Panel(bg, CDim, false);
            var card = Rect("Kart", bg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 640));
            Panel(card, CInk);
            dayText = LabelAt(card, "", 22, CFg, new Vector2(36, -30), new Vector2(570, 520));
            dayBtn = Btn(card, "Yeni güne başla", CWater, new Color(0.02f, 0.13f, 0.15f), () => { dayPanel.SetActive(false); GameManager.I.NextDay(); Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }, new Vector2(300, 56));
            var rt = dayBtn.GetComponent<RectTransform>(); rt.anchorMin = rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(1, 0); rt.anchoredPosition = new Vector2(-36, 30);
            dayPanel = bg.gameObject; dayPanel.SetActive(false);
        }
        public void ShowDaySummary()
        {
            var gm = GameManager.I; var d = gm.day;
            float net = d.revenue + d.tips - d.utility - Defs.Rent - d.wages;
            string netS = (net >= 0 ? "<color=#62d391>+" : "<color=#ff5d5d>−") + Defs.TL(Mathf.Abs(net)) + "</color>";
            dayText.text = $"<size=16><color=#93a8b1>{Kimlik.Upper(gm.save.shopName)} · GÜN {gm.save.day} KAPANDI</color></size>\n<size=40><b>Gün sonu raporu</b></size>\n\n" +
                $"Hizmet geliri: <b>{Defs.TL(d.revenue)}</b>\nBahşiş: <b>{Defs.TL(d.tips)}</b>\nSu ve elektrik: <b>−{Defs.TL(d.utility)}</b>\nKira: <b>−{Defs.TL(Defs.Rent)}</b>\n{(d.wages > 0 ? $"Çırak ücreti: <b>−{Defs.TL(d.wages)}</b>\n" : "")}\n" +
                $"Günün kârı (malzeme hariç): <b>{netS}</b>\nHedef ve sözleşme ödülü: <b>{Defs.TL(d.goalMoney)}</b> ({d.goals} hedef)\nMalzeme alımları: <b>{Defs.TL(d.supplies)}</b>\nYıkanan / kaçırılan: <b>{d.served} / {d.lost}</b>\nTecrübe: <b>+{d.xp} TP</b> · Seviye <b>{gm.save.level}</b> ({gm.save.xp}/{Kariyer.Need(gm.save.level)})\nİtibar: <b>{gm.save.rep:0.0} ★</b>   Kasa: <b><color=#f3c24b>{Defs.TL(gm.save.money)}</color></b>\nYarın hava: <b>{Defs.Weathers[gm.save.weatherTomorrow].name}</b>{(gm.endNote != null ? $"\n<color=#ff9a45>{gm.endNote}</color>" : "")}";
            dayBtn.GetComponentInChildren<Text>().text = $"Yeni güne başla · Gün {gm.save.day + 1}";
            dayPanel.SetActive(true); Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        /// Ortak oyunda başka biri yeni güne geçti
        public void HideDaySummary()
        {
            if (!dayPanel.activeSelf) return;
            dayPanel.SetActive(false);
            if (GameManager.I.started && !ModalOpen) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        // ---------- ilerleme ----------
        public void ShowLevelUp(int level, List<string> opened)
        {
            string list = opened.Count > 0 ? string.Join(" · ", opened) : "Daha büyük işler için tecrübe kazanmaya devam et.";
            levelUpT.text = $"<size=15><color=#93a8b1>{Kimlik.Upper(GameManager.I.save.shopName)}</color></size>\n<size=36><b><color=#3fc3dc>SEVİYE {level}</color></b></size>\n<size=15><color=#93a8b1>AÇILANLAR</color></size>\n{list}";
            levelGO.SetActive(true); levelTimer = 7f;
        }

        RectTransform SmallRow(string title, string value, Color valueColor, float h = 46)
        {
            var r = Rect("Satir", pcBody, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, h));
            Panel(r, new Color(1, 1, 1, 0.04f));
            LabelAt(r, title, 18, CFg, new Vector2(18, -12), new Vector2(820, 26));
            LabelAt(r, value, 18, valueColor, new Vector2(840, -12), new Vector2(240, 26), TextAnchor.UpperRight, FontStyle.Bold);
            return r;
        }

        void RenderCareer()
        {
            var gm = GameManager.I; var s = gm.save;
            pcInfo.text = $"<b>Seviye {s.level}</b> · tecrübe {s.xp}/{Kariyer.Need(s.level)} TP · toplam {s.served} araç · tamamlanan sözleşme {s.contractsDone}.  Araç teslim ettikçe, hedefleri ve sözleşmeleri bitirdikçe tecrübe kazanırsın; yeni seviyeler yeni hizmet, alet ve müşteri açar.";
            foreach (var g in s.goals)
                SmallRow((g.done ? "<color=#62d391>●</color> " : g.failed ? "<color=#ff5d5d>●</color> " : "○ ") + Kariyer.GoalText(g), g.done ? "Tamam" : g.failed ? "Kaçtı" : $"{Defs.TL(g.money)} · {g.xp} TP", g.done ? CGood : g.failed ? CBad : CCash);
            for (int k = 0; k < Kariyer.Contracts.Length; k++)
            {
                var c = Kariyer.Contracts[k]; int kk = k;
                bool locked = s.level < c.level, active = s.contract == k, busy = s.contract >= 0 && !active;
                var r = Row(c.name + " sözleşmesi", c.desc, locked ? $"Seviye {c.level}" : active ? $"{s.contractDone}/{c.cars}" : $"+{Defs.TL(c.bonus)}", locked ? CMuted : active ? CWater : CCash);
                r.sizeDelta = new Vector2(0, 92);
                if (!locked && !active)
                    RowButton(r, busy ? "Başka iş var" : gm.clock > 16 * 60 ? "Yarın" : "Kabul et", !busy && gm.clock <= 16 * 60, () => { Kariyer.Accept(kk); RenderPC(); }, CCash, new Color(0.16f, 0.11f, 0), -18, 170);
            }
            var next = Kariyer.Unlocks(s.level + 1);
            SmallRow($"<color=#93a8b1>Seviye {s.level + 1}'de açılacak:</color> {(next.Count > 0 ? string.Join(", ", next) : "yeni sözleşmeler ve büyük işler")}", "", CFg);
            if (s.level < Kariyer.BranchLevel) SmallRow($"<color=#93a8b1>Seviye {Kariyer.BranchLevel} hedefi:</color> başka şehirde ikinci şube", "Yakında", CMuted);
        }

        // ---------- bildirimler ----------
        public void Toast(string text, bool info = false)
        {
            toastT.text = text; toastBg.color = info ? new Color(0.04f, 0.16f, 0.19f, 0.95f) : new Color(0.2f, 0.1f, 0.04f, 0.95f);
            toastTimer = 3.8f;
        }
        /// Ekrandaki bildirimi hemen kaldırır (mağaza görüntüleri için)
        public void ClearToast() { toastTimer = 0; toastCG.alpha = 0; }
        /// Aynı ipucu belli süre tekrarlanmaz; gösterildiyse true döner
        public bool Hint(string key, string text, float cooldown = 10, bool info = false)
        {
            if (hintT.TryGetValue(key, out float t) && Time.time < t + cooldown) return false;
            hintT[key] = Time.time; Toast(text, info);
            return true;
        }
        public void ShowResult(CarAgent car, GameManager.Result r)
        {
            string stars = "<color=#f3c24b>" + new string('★', r.stars) + "</color><color=#3a4448>" + new string('★', 5 - r.stars) + "</color>";
            resultT.text = $"<size=13><color=#93a8b1>{car.customer.ToUpperInvariant()} · {car.typeName} · {car.plate}</color></size>\n<size=22><b>{Defs.Services[car.service].name}</b></size>\n<size=26>{stars}</size>\n<i>“{r.comment}”</i>\n<size=15><color=#93a8b1>Temizlik %{Mathf.RoundToInt(r.m.clean * 100)} · Çizik %{Mathf.RoundToInt(Mathf.Clamp01(r.m.scratch * 5) * 100)} · Kireç %{Mathf.RoundToInt(Mathf.Clamp01(r.m.spots * 3) * 100)}{(r.m.stains > 0.01f ? $" · Kalan leke %{Mathf.RoundToInt(r.m.stains * 100)}" : "")}</color></size>\n<size=28><color=#f3c24b><b>+{Defs.TL(r.pay + r.tip)}</b></color></size>{(r.tip > 0 ? $" <size=15>(bahşiş {Defs.TL(r.tip)})</size>" : "")}";
            resultGO.SetActive(true); resultTimer = 7f;
        }
        public void RefreshHotbar()
        {
            if (!ToolController.I) return;
            for (int i = 0; i < slots.Count; i++)
            {
                bool on = !ToolController.I.holstered && i == (int)ToolController.I.tool;
                bool owned = ToolController.I.Owned((ToolType)i);
                slots[i].bg.color = on ? new Color(0.25f, 0.76f, 0.86f, 0.25f) : new Color(1, 1, 1, owned ? 0.04f : 0.01f);
                slots[i].name.color = on ? Color.white : owned ? CMuted : new Color(1, 1, 1, 0.2f);
            }
        }

        void Update()
        {
            var gm = GameManager.I; var s = gm.save;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (settingsPanel.activeSelf) CloseSettings();
                else if (newPanel.activeSelf) CloseNewShop();
                else if (slotPanel.activeSelf) CloseSlots();
                else if (coopPanel.activeSelf) CloseCoop();
                else if (pcPanel.activeSelf) ClosePC();
                else if (pausePanel.activeSelf) Resume();
                else if (gm.started && !ModalOpen) Pause();
            }
            bool playing = gm.started && !ModalOpen;
            hudCG.alpha = gm.started && !hudOff ? 1 : 0;
            moneyT.text = Defs.TL(s.money);
            coopGO.SetActive(gm.started && Net.Active);
            if (coopGO.activeSelf) coopT.text = $"<color=#3fc3dc><b>ORTAK OYUN</b></color> · {Net.Players.Count} kişi{(!string.IsNullOrEmpty(Net.JoinCode) ? $" · davet kodu <color=#f3c24b><b>{Net.JoinCode}</b></color>" : Net.IsHost ? " · sen kurucusun" : "")}\n{PlayerList()}";
            if (pausePanel.activeSelf && Time.frameCount % 15 == 0) RenderPause();
            dayT.text = $"GÜN {s.day}"; clockT.text = Defs.Clock(gm.clock);
            repT.text = $"{s.rep:0.0} ★";
            weatherT.text = $"Hava: {gm.Weather.name} · Yarın: {Defs.Weathers[s.weatherTomorrow].name}{(Apprentice.I ? " · " + Apprentice.I.Status : "")}";
            openT.text = gm.open ? "AÇIK" : "KAPALI"; openT.color = gm.open ? CGood : CBad; openBg.color = gm.open ? new Color(0.38f, 0.83f, 0.57f, 0.18f) : new Color(1, 0.36f, 0.36f, 0.2f);
            for (int k = 0; k < 3; k++) { stockT[k].text = $"{s.stock[k]:0.0} {Defs.Supplies[k].unit}"; stockT[k].color = s.stock[k] < Defs.Supplies[k].pack * 0.3f ? CWarn : CFg; }

            var pc = PlayerController.I;
            bool showPrompt = playing && pc && pc.focus;
            promptGO.SetActive(showPrompt);
            if (showPrompt) promptT.text = $"<color=#3fc3dc><b>[E]</b></color>  {pc.focus.Prompt}";
            lockHint.SetActive(gm.started && !ModalOpen && Cursor.lockState != CursorLockMode.Locked);
            var tc = ToolController.I;
            mittGO.SetActive(playing && tc && tc.tool == ToolType.Mitt && tc.mittDirt > 0.05f);
            if (tc) SetBar(mittFill, tc.mittDirt);
            cross.rectTransform.sizeDelta = tc && tc.focusCar ? new Vector2(12, 12) : new Vector2(7, 7);
            cross.color = tc && tc.focusCar ? CWater : Color.white;

            // bölme kartı
            Bay bay = null;
            if (pc) foreach (var b in gm.bays) if (b.car && b.car.state == CarAgent.State.InBay && Mathf.Abs(pc.transform.position.x - b.transform.position.x) < 3.5f && pc.transform.position.z < 9.5f && pc.transform.position.z > -8.5f) bay = b;
            if (!bay && tc && tc.focusCar && tc.focusCar.state == CarAgent.State.InBay && tc.focusCar.bay && tc.focusCar.bay.car == tc.focusCar) bay = tc.focusCar.bay;
            if (bay && !bay.car) bay = null;
            bayCard.SetActive(playing && bay);
            if (bay && playing)
            {
                var c = bay.car; var o = Defs.Services[c.service]; var m = c.wash.metrics;
                bayTitle.text = o.name;
                bayWho.text = $"Bölme {bay.index + 1} · {c.customer} · {c.typeName}{(c.sizeClass != 1 ? $" ({c.sizeName})" : "")} · {Defs.TL(c.price)}\n<i>“{c.quote}”</i>";
                SetBar(bayTimeFill, c.timeLeft / Mathf.Max(1f, c.time0)); bayTimeFill.color = c.timeLeft < 0 ? CBad : CWater;
                bayTime.text = (c.timeLeft < 0 ? "+" : "") + Defs.MinSec(Mathf.Abs(c.timeLeft)); bayTime.color = c.timeLeft < 0 ? CBad : CFg;
                float[] vals = { m.clean, m.foam, m.wet, Mathf.Clamp01(m.spots * 3), Mathf.Clamp01(m.scratch * 5), m.wax, m.stains, c.InteriorDone };
                float[] targets = { o.clean, 0, 0, 0, 0, o.wax, 0, o.interior ? 1f : 0 };
                bool anyStain = c.wash.HasStain(1) || c.wash.HasStain(2) || c.wash.HasStain(3);
                for (int i = 0; i < meters.Count; i++)
                {
                    bool show = i < 5 || (i == 5 && o.wax > 0) || (i == 6 && anyStain) || (i == 7 && o.interior);
                    meters[i].val.text = show ? $"%{Mathf.RoundToInt(vals[i] * 100)}" : "–";
                    SetBar(meters[i].fill, show ? vals[i] : 0);
                    meters[i].target.gameObject.SetActive(targets[i] > 0);
                    meters[i].target.anchorMin = new Vector2(targets[i], 0); meters[i].target.anchorMax = new Vector2(targets[i], 1);
                }
            }

            // seviye, tecrübe ve hedefler
            levelT.text = $"SEVİYE {s.level}";
            SetBar(xpFill, (float)s.xp / Kariyer.Need(s.level));
            xpT.text = $"{s.xp}/{Kariyer.Need(s.level)} TP";
            var sb = new System.Text.StringBuilder();
            foreach (var g in s.goals)
            {
                string mark = g.done ? "<color=#62d391>●</color>" : g.failed ? "<color=#ff5d5d>●</color>" : "<color=#93a8b1>○</color>";
                string txt = g.done ? $"<color=#93a8b1>{Kariyer.GoalText(g, false)}</color>" : Kariyer.GoalText(g);
                sb.Append(mark).Append(' ').Append(txt).Append(g.done || g.failed ? "" : $" <color=#f3c24b>{Defs.TL(g.money)}</color>").Append('\n');
            }
            if (s.contract >= 0) sb.Append("<color=#3fc3dc>■</color> ").Append(Kariyer.ContractText());
            goalsT.text = sb.ToString();
            if (levelTimer > 0) { levelTimer -= Time.deltaTime; if (levelTimer <= 0) levelGO.SetActive(false); }

            // bildirim ve sonuç
            if (toastTimer > 0) toastTimer -= Time.deltaTime;
            toastCG.alpha = Mathf.MoveTowards(toastCG.alpha, toastTimer > 0 ? 1 : 0, Time.deltaTime * 4);
            if (resultTimer > 0) { resultTimer -= Time.deltaTime; if (resultTimer <= 0) resultGO.SetActive(false); }

            // kuyruktaki müşteri etiketleri
            var cam = pc ? pc.cam : Camera.main;
            foreach (var car in gm.queue)
            {
                if (!carLabels.ContainsKey(car))
                {
                    var rt = Rect("Musteri", labels, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(300, 52));
                    Panel(rt, CPanel);
                    var t = LabelAt(rt, $"{car.customer} · {Defs.Services[car.service].name} · {Defs.TL(car.price)}", 16, CFg, new Vector2(10, -6), new Vector2(280, 22), TextAnchor.UpperCenter);
                    Fit(t, 11, 16);
                    var f = Bar(rt, new Vector2(60, -34), new Vector2(180, 6), CGood).fill;
                    carLabels[car] = (rt, t, f);
                }
            }
            var remove = new List<CarAgent>();
            foreach (var kv in carLabels)
            {
                var car = kv.Key;
                if (!car || !gm.queue.Contains(car)) { if (kv.Value.rt) Destroy(kv.Value.rt.gameObject); remove.Add(car); continue; }
                Vector3 wp = car.transform.position + Vector3.up * (car.height + 0.5f);
                Vector3 sp = cam.WorldToScreenPoint(wp);
                bool vis = playing && sp.z > 0 && sp.z < 45;
                kv.Value.rt.gameObject.SetActive(vis);
                if (!vis) continue;
                float scale = root.rect.width / Screen.width;
                kv.Value.rt.anchoredPosition = new Vector2(sp.x * scale, sp.y * scale);
                float pk = Mathf.Clamp01(car.patience / car.patience0);
                SetBar(kv.Value.fill, pk); kv.Value.fill.color = pk > 0.5f ? CGood : pk > 0.25f ? CWarn : CBad;
            }
            foreach (var c in remove) carLabels.Remove(c);
        }
    }
}
