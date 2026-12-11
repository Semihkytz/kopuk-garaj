using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KopukGaraj
{
    /// Kameraya sıçrayan su damlaları: ekranda belirir, büyükleri aşağı süzülür, sonra kurur.
    public class ScreenDrops : MonoBehaviour
    {
        static ScreenDrops inst;
        class Drop { public RectTransform rt; public Image img; public float life, life0, vy, size, wob, alpha; }
        readonly List<Drop> live = new List<Drop>();
        readonly Stack<Drop> free = new Stack<Drop>();
        RectTransform root; Sprite sprite; float acc;
        const int Max = 70;

        public static int Count => inst ? inst.live.Count : 0;
        public static void Add(float amount)
        {
            if (!inst) inst = new GameObject("EkranDamlalari").AddComponent<ScreenDrops>();
            inst.acc = Mathf.Min(20f, inst.acc + amount);
        }

        void Awake()
        {
            var cv = gameObject.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = -10;
            var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            root = (RectTransform)transform;
            sprite = MakeSprite();
        }

        /// Damla: kenarı koyu kırılma halkası, içi hafif açık, sol üstte parlak yansıma
        static Sprite MakeSprite()
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Damla" };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1;
                    float r = Mathf.Sqrt(u * u + v * v);
                    if (r >= 1) { px[y * N + x] = Color.clear; continue; }
                    float rim = Noise.Smooth(0.55f, 0.95f, r);
                    Color c = Color.Lerp(new Color(0.8f, 0.86f, 0.92f), new Color(0.08f, 0.1f, 0.12f), rim);
                    float a = Mathf.Lerp(0.1f, 0.5f, rim) * (1f - Noise.Smooth(0.93f, 1f, r));
                    // üstte gökyüzü yansıması, altta kırılmış ışık
                    float hl = Mathf.Clamp01(1 - Vector2.Distance(new Vector2(u, v), new Vector2(-0.32f, 0.38f)) / 0.2f);
                    float low = Mathf.Clamp01(1 - Mathf.Abs(r - 0.7f) / 0.12f) * Mathf.Clamp01(-v * 1.5f) * 0.6f;
                    c = Color.Lerp(c, Color.white, Mathf.Max(hl, low)); a = Mathf.Max(a, hl * 0.95f + low * 0.35f);
                    px[y * N + x] = new Color(c.r, c.g, c.b, a);
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        }

        void Spawn()
        {
            if (live.Count >= Max) return;
            Drop d;
            if (free.Count > 0) d = free.Pop();
            else
            {
                d = new Drop();
                var go = new GameObject("Damla", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(root, false);
                d.rt = (RectTransform)go.transform; d.img = go.GetComponent<Image>(); d.img.sprite = sprite; d.img.raycastTarget = false;
            }
            d.rt.gameObject.SetActive(true);
            Vector2 sz = root.rect.size;
            d.size = Random.value < 0.75f ? Random.Range(10f, 30f) : Random.Range(34f, 80f);
            d.rt.anchoredPosition = new Vector2(Random.Range(-0.48f, 0.48f) * sz.x, Random.Range(-0.45f, 0.45f) * sz.y);
            d.life0 = d.life = Random.Range(1.6f, 4.5f) * (d.size > 34 ? 1.3f : 1f);
            d.vy = d.size > 34 ? Random.Range(8f, 30f) : 0f;
            d.wob = Random.value * 10f; d.alpha = Random.Range(0.7f, 1f);
            live.Add(d);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            while (acc >= 1f) { acc -= 1f; Spawn(); }
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var d = live[i];
                d.life -= dt;
                if (d.life <= 0) { d.rt.gameObject.SetActive(false); live.RemoveAt(i); free.Push(d); continue; }
                // büyük damlalar hızlanarak süzülür, yolda kıvrılır
                if (d.vy > 0) d.vy += dt * 40f;
                var p = d.rt.anchoredPosition; p.y -= d.vy * dt; p.x += Mathf.Sin(Time.time * 2f + d.wob) * d.vy * 0.05f * dt; d.rt.anchoredPosition = p;
                float stretch = 1f + Mathf.Min(0.8f, d.vy * 0.008f);
                float dry = Mathf.Clamp01(d.life / (d.life0 * 0.45f));
                d.rt.sizeDelta = new Vector2(d.size, d.size * stretch) * Mathf.Lerp(0.75f, 1f, dry);
                d.img.color = new Color(1, 1, 1, d.alpha * dry);
            }
        }
    }
}
