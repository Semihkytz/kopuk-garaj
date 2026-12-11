using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KopukGaraj
{
    /// Oyuncu ayarları: PlayerPrefs'te saklanır, açılışta ve her değişiklikte uygulanır.
    public static class GameSettings
    {
        public static readonly string[] QualityNames = { "Düşük", "Orta", "Yüksek" };

        public static int Quality { get => PlayerPrefs.GetInt("ayar.kalite", 2); set => PlayerPrefs.SetInt("ayar.kalite", Mathf.Clamp(value, 0, 2)); }
        public static bool Fullscreen { get => PlayerPrefs.GetInt("ayar.tamekran", 1) == 1; set => PlayerPrefs.SetInt("ayar.tamekran", value ? 1 : 0); }
        public static int ResW { get => PlayerPrefs.GetInt("ayar.genislik", 0); set => PlayerPrefs.SetInt("ayar.genislik", value); }
        public static int ResH { get => PlayerPrefs.GetInt("ayar.yukseklik", 0); set => PlayerPrefs.SetInt("ayar.yukseklik", value); }
        public static bool VSync { get => PlayerPrefs.GetInt("ayar.vsync", 1) == 1; set => PlayerPrefs.SetInt("ayar.vsync", value ? 1 : 0); }
        public static float Sensitivity { get => PlayerPrefs.GetFloat("ayar.hassasiyet", 0.11f); set => PlayerPrefs.SetFloat("ayar.hassasiyet", Mathf.Clamp(value, 0.02f, 0.4f)); }
        public static bool InvertY { get => PlayerPrefs.GetInt("ayar.tersy", 0) == 1; set => PlayerPrefs.SetInt("ayar.tersy", value ? 1 : 0); }
        public static float Fov { get => PlayerPrefs.GetFloat("ayar.gorus", 70f); set => PlayerPrefs.SetFloat("ayar.gorus", Mathf.Clamp(value, 55f, 95f)); }
        public static bool CameraSway { get => PlayerPrefs.GetInt("ayar.sallanma", 1) == 1; set => PlayerPrefs.SetInt("ayar.sallanma", value ? 1 : 0); }
        public static float Master { get => PlayerPrefs.GetFloat("ayar.ses", 0.9f); set => PlayerPrefs.SetFloat("ayar.ses", Mathf.Clamp01(value)); }
        public static float Ambient { get => PlayerPrefs.GetFloat("ayar.ortam", 1f); set => PlayerPrefs.SetFloat("ayar.ortam", Mathf.Clamp01(value)); }

        static bool NoDisplay
        {
            get
            {
                foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-autotest" || a == "-steamshots" || a == "-arabaturu" || a == "-kimliktest" || a == "-insantest" || a == "-hortumtest" || a == "-coophost" || a == "-coopjoin" || a == "-batchmode") return true;
                return false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { Apply(true); }

        /// Ekrandaki farklı çözünürlükler, küçükten büyüğe
        public static List<Vector2Int> Resolutions()
        {
            var list = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (v.x >= 1024 && !list.Contains(v)) list.Add(v);
            }
            if (list.Count == 0) list.Add(new Vector2Int(Screen.width, Screen.height));
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        public static void Apply(bool display)
        {
            // ses
            AudioListener.volume = Master;

            // kalite: çözünürlük ölçeği, gölge mesafesi ve ayrıntısı, kenar yumuşatma, yansımalar
            int q = Quality;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = q == 0 ? 0.8f : 1f;
                urp.shadowDistance = q == 0 ? 35f : q == 1 ? 60f : 90f;
                urp.shadowCascadeCount = q == 0 ? 1 : q == 1 ? 2 : 4;
            }
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = VSync ? -1 : 144;
            var pc = PlayerController.I;
            if (pc && pc.cam)
            {
                pc.cam.fieldOfView = Fov;
                var cd = pc.cam.GetUniversalAdditionalCameraData();
                cd.antialiasing = q == 0 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cd.antialiasingQuality = q == 2 ? AntialiasingQuality.High : AntialiasingQuality.Medium;
            }
            foreach (var probe in Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Exclude))
            {
                int r = q == 0 ? 64 : q == 1 ? 128 : (probe.name == "YansimaIc" ? 256 : 128);
                if (probe.resolution != r) { probe.resolution = r; probe.RenderProbe(); }
            }

            // ekran
            if (display && !NoDisplay)
            {
                var mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                int w = ResW, h = ResH;
                if (w <= 0 || h <= 0) { var cur = Screen.currentResolution; w = cur.width; h = cur.height; }
                if (Screen.width != w || Screen.height != h || Screen.fullScreenMode != mode) Screen.SetResolution(w, h, mode);
            }
            PlayerPrefs.Save();
        }
    }
}
