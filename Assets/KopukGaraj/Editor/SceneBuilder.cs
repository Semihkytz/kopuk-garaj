using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace KopukGaraj.EditorTools
{
    /// "Köpük Garaj > Sahneyi Kur" menüsü: dokuları, malzemeleri ve tüm işletme sahnesini sıfırdan üretir.
    public static class SceneBuilder
    {
        const string Root = "Assets/KopukGaraj";
        const string TexDir = Root + "/Textures", MatDir = Root + "/Materials", SceneDir = Root + "/Scenes";
        const string ScenePath = SceneDir + "/KopukGaraj.unity";

        static readonly Dictionary<Material, float> tileOf = new Dictionary<Material, float>();
        static Transform world;
        static Font font;

        [MenuItem("Köpük Garaj/Sahneyi Kur", priority = 1)]
        public static void BuildMenu()
        {
            if (!EditorUtility.DisplayDialog("Köpük Garaj", "İşletme sahnesi, dokular ve malzemeler yeniden üretilecek. Açık sahnedeki kaydedilmemiş değişiklikler kaybolur. Devam edilsin mi?", "Kur", "Vazgeç")) return;
            Build();
        }

        [MenuItem("Köpük Garaj/Oyunu Başlat", priority = 2)]
        public static void PlayMenu()
        {
            if (!File.Exists(ScenePath)) Build();
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying = true;
        }

        /// Komut satırından: -executeMethod KopukGaraj.EditorTools.SceneBuilder.BuildBatch
        public static void BuildBatch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// Komut satırından Windows sürümü derler: -executeMethod KopukGaraj.EditorTools.SceneBuilder.BuildPlayerBatch
        public static void BuildPlayerBatch()
        {
            try
            {
                if (!File.Exists(ScenePath)) Build();
                ReleaseSettings.Apply();
                var opts = new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Builds/Windows/KopukGaraj.exe", target = BuildTarget.StandaloneWindows64, options = Environment.GetEnvironmentVariable("KG_DEV") == "1" ? BuildOptions.Development : BuildOptions.None };
                var rep = BuildPipeline.BuildPlayer(opts);
                Debug.Log("Köpük Garaj derleme sonucu: " + rep.summary.result);
                EditorApplication.Exit(rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// Hata ayıklama: KG_REMOVE ortam değişkenindeki nesneleri çıkarıp ayrı derler.
        public static void BuildBisect()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            foreach (var path in (Environment.GetEnvironmentVariable("KG_REMOVE") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var go = GameObject.Find(path);
                if (go) Object.DestroyImmediate(go); else Debug.Log("Bulunamadı: " + path);
            }
            string tmp = SceneDir + "/Bisect.unity";
            EditorSceneManager.SaveScene(scene, tmp);
            var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { tmp }, locationPathName = "Builds/Bisect/KopukGaraj.exe", target = BuildTarget.StandaloneWindows64 });
            EditorApplication.Exit(rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }

        [MenuItem("Köpük Garaj/Windows Sürümünü Derle", priority = 3)]
        public static void BuildPlayerMenu()
        {
            if (!File.Exists(ScenePath)) Build();
            var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Builds/Windows/KopukGaraj.exe", target = BuildTarget.StandaloneWindows64 });
            if (rep.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorUtility.RevealInFinder("Builds/Windows/KopukGaraj.exe");
        }

        public static void Build()
        {
            foreach (var d in new[] { TexDir, MatDir, SceneDir, Root + "/Resources/Cars" }) Directory.CreateDirectory(d);
            tileOf.Clear();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            world = new GameObject("Dunya").transform;

            var T = MakeTextures();
            var M = MakeMaterials(T);
            BuildLighting(M);
            BuildGround(M);
            BuildBuilding(M);
            var bays = BuildBays(M);
            var (shelf, sign, delivery, billboard) = BuildOffice(M);
            BuildSurroundings(M);
            BuildGame(M, bays, shelf, sign, delivery, billboard);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Köpük Garaj: sahne kuruldu → " + ScenePath);
        }

        // ================= dokular =================
        class Tex { public Texture2D concrete, concreteN, tiles, tilesN, office, officeN, asphalt, asphaltN, clad, cladN, slats, slatsN, plaster, cardboard, grass, pavers, paversN, rim, soft, shadow, hatch, grate, wood; }

        static float H(int x, int y, int s) { unchecked { int h = x * 374761393 + y * 668265263 + s * 1442695041; h = (h ^ (int)((uint)h >> 13)) * 1274126177; return ((uint)(h ^ (int)((uint)h >> 16))) / 4294967296f; } }
        static float VN(float x, float y, int s, int period)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            int x0 = ((xi % period) + period) % period, y0 = ((yi % period) + period) % period, x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0, s), H(x1, y0, s), u), Mathf.Lerp(H(x0, y1, s), H(x1, y1, s), u), v);
        }
        /// Kenarları birleşen (tekrarlanabilir) fbm gürültü; u,v 0..1
        static float Fbm(float u, float v, int baseFreq, int oct, int seed)
        {
            float a = 0.5f, s = 0, n = 0; int f = baseFreq;
            for (int i = 0; i < oct; i++) { s += a * VN(u * f, v * f, seed + i * 17, f); n += a; a *= 0.5f; f *= 2; }
            return s / n;
        }

        static Texture2D Save(string name, int size, Color[] px, bool normal = false, bool linear = false, bool alpha = false)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false, linear || normal);
            t.SetPixels(px); t.Apply();
            string path = $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = !(normal || linear);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 8;
            imp.mipmapEnabled = true;
            imp.alphaIsTransparency = alpha;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Color[] NormalFromHeight(float[] h, int s, float strength)
        {
            var px = new Color[s * s];
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float l = h[y * s + (x - 1 + s) % s], r = h[y * s + (x + 1) % s], d = h[((y - 1 + s) % s) * s + x], u = h[((y + 1) % s) * s + x];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1).normalized;
                px[y * s + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1);
            }
            return px;
        }

        static (Texture2D albedo, Texture2D normal) Gen(string name, int s, Func<float, float, (Color c, float h)> f, float nStrength)
        {
            var px = new Color[s * s]; var h = new float[s * s];
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                var (c, hh) = f(x / (float)s, y / (float)s);
                px[y * s + x] = c; h[y * s + x] = hh;
            }
            var a = Save(name, s, px);
            var n = nStrength > 0 ? Save(name + "_N", s, NormalFromHeight(h, s, nStrength), true) : null;
            return (a, n);
        }

        static Tex MakeTextures()
        {
            EditorUtility.DisplayProgressBar("Köpük Garaj", "Dokular üretiliyor", 0.1f);
            var T = new Tex();
            // beton (4 m)
            (T.concrete, T.concreteN) = Gen("Beton", 1024, (u, v) =>
            {
                float n = Fbm(u, v, 8, 6, 1), st = Fbm(u, v, 3, 4, 9), sp = H((int)(u * 1024), (int)(v * 1024), 3);
                float g = 0.5f + (n - 0.5f) * 0.18f - Mathf.Max(0, st - 0.55f) * 0.35f + (sp > 0.985f ? -0.12f : 0) + (sp < 0.01f ? 0.08f : 0);
                bool joint = Mathf.Abs(u - 0.5f) < 0.0018f || Mathf.Abs(v - 0.5f) < 0.0018f || u < 0.0018f || v < 0.0018f;
                if (joint) g *= 0.55f;
                return (new Color(g * 0.98f, g, g * 1.01f), (joint ? -1f : 0) + n * 0.3f + sp * 0.05f);
            }, 2.5f);
            // duvar fayansı (1 m = 5x5 fayans)
            (T.tiles, T.tilesN) = Gen("Fayans", 512, (u, v) =>
            {
                float tu = (u * 5) % 1, tv = (v * 5) % 1;
                bool grout = tu < 0.03f || tu > 0.97f || tv < 0.03f || tv > 0.97f;
                float n = Fbm(u, v, 16, 3, 5);
                var c = grout ? new Color(0.62f, 0.63f, 0.62f) : new Color(0.9f, 0.92f, 0.92f) * (0.97f + n * 0.05f);
                float edge = Mathf.Min(Mathf.Min(tu, 1 - tu), Mathf.Min(tv, 1 - tv));
                return (c, grout ? -1f : Mathf.Clamp01(edge * 12f) * 0.4f);
            }, 3f);
            // ofis seramiği (1.2 m = 2x2)
            (T.office, T.officeN) = Gen("OfisSeramik", 512, (u, v) =>
            {
                float tu = (u * 2) % 1, tv = (v * 2) % 1;
                bool grout = tu < 0.01f || tu > 0.99f || tv < 0.01f || tv > 0.99f;
                float n = Fbm(u, v, 8, 5, 21);
                var c = grout ? new Color(0.45f, 0.43f, 0.4f) : new Color(0.74f, 0.71f, 0.66f) * (0.93f + n * 0.12f);
                return (c, grout ? -1f : n * 0.1f);
            }, 2f);
            // asfalt (4 m)
            (T.asphalt, T.asphaltN) = Gen("Asfalt", 1024, (u, v) =>
            {
                float n = Fbm(u, v, 16, 5, 31), a = H((int)(u * 1024), (int)(v * 1024), 7), st = Fbm(u, v, 2, 4, 33);
                float g = 0.17f + n * 0.08f + (a > 0.9f ? (a - 0.9f) * 1.6f : 0) - Mathf.Max(0, st - 0.6f) * 0.12f;
                return (new Color(g, g, g * 1.03f), a * 0.6f + n * 0.4f);
            }, 3.5f);
            // dış cephe sacı (1 m genişlik)
            (T.clad, T.cladN) = Gen("CepheSaci", 512, (u, v) =>
            {
                float w = Mathf.Sin(u * Mathf.PI * 2 * 6);
                float n = Fbm(u, v, 8, 4, 41);
                float g = 0.44f + w * 0.05f + (n - 0.5f) * 0.06f - Mathf.Max(0, 0.2f - v) * 0.4f * n;
                return (new Color(g * 0.92f, g, g * 1.06f), w * 0.5f);
            }, 4f);
            // panjur kapı lamelleri
            (T.slats, T.slatsN) = Gen("Panjur", 512, (u, v) =>
            {
                float s = (v * 10) % 1; float p = Mathf.Sin(s * Mathf.PI);
                float n = Fbm(u, v, 8, 3, 51);
                float g = 0.72f + p * 0.12f + (n - 0.5f) * 0.05f;
                return (new Color(g, g * 1.01f, g * 1.02f), p);
            }, 4f);
            // sıva
            T.plaster = Gen("Siva", 512, (u, v) =>
            {
                float n = Fbm(u, v, 8, 5, 61);
                float g = 0.82f + (n - 0.5f) * 0.08f;
                return (new Color(g * 0.98f, g, g), 0f);
            }, 0).albedo;
            // karton
            T.cardboard = Gen("Karton", 256, (u, v) =>
            {
                float n = Fbm(u, v, 16, 4, 71);
                var c = new Color(0.66f, 0.5f, 0.32f) * (0.9f + n * 0.2f);
                if (Mathf.Abs(v - 0.5f) < 0.06f) c *= 0.85f;
                return (c, 0f);
            }, 0).albedo;
            // çim
            T.grass = Gen("Cim", 512, (u, v) =>
            {
                float n = Fbm(u, v, 16, 5, 81), d = Fbm(u, v, 3, 3, 83);
                var c = Color.Lerp(new Color(0.24f, 0.33f, 0.15f), new Color(0.4f, 0.42f, 0.24f), d) * (0.85f + n * 0.3f);
                return (c, 0f);
            }, 0).albedo;
            // kaldırım taşı (1 m = 5x5)
            (T.pavers, T.paversN) = Gen("KaldirimTasi", 512, (u, v) =>
            {
                float tu = (u * 5) % 1, tv = (v * 5 + ((int)(u * 5) % 2) * 0.5f) % 1;
                bool j = tu < 0.03f || tu > 0.97f || tv < 0.03f || tv > 0.97f;
                float n = Fbm(u, v, 16, 4, 91);
                var c = j ? new Color(0.35f, 0.34f, 0.32f) : new Color(0.62f, 0.6f, 0.57f) * (0.9f + n * 0.2f);
                return (c, j ? -1f : n * 0.2f);
            }, 2.5f);
            // jant (alfa ile delikli)
            {
                int s = 512; var px = new Color[s * s];
                for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                {
                    float u = (x + 0.5f) / s - 0.5f, v = (y + 0.5f) / s - 0.5f;
                    float rr = Mathf.Sqrt(u * u + v * v) * 2f, ang = Mathf.Atan2(v, u);
                    float sp = Mathf.Cos(ang * 5f);
                    bool hole = sp < -0.08f && rr > 0.4f && rr < 0.83f;
                    float shade = 0.72f + 0.18f * Mathf.Cos(ang * 5f) * Mathf.Clamp01((rr - 0.3f) * 3f);
                    var c = new Color(shade, shade * 1.01f, shade * 1.03f, hole ? 0 : 1);
                    if (rr < 0.15f) c = new Color(0.08f, 0.08f, 0.09f, 1);
                    float na = Mathf.Repeat(ang + Mathf.PI / 5f, Mathf.PI * 2f / 5f) - Mathf.PI / 5f;
                    float nd = new Vector2(Mathf.Cos(na) * rr - 0.27f, Mathf.Sin(na) * rr).magnitude;
                    if (nd < 0.045f) c = new Color(0.45f, 0.45f, 0.47f, 1);
                    if (rr > 0.93f) c = new Color(0.9f, 0.9f, 0.92f, 1);
                    px[y * s + x] = c;
                }
                T.rim = Save("Jant", s, px, alpha: true);
            }
            // yumuşak parçacık
            {
                int s = 128; var px = new Color[s * s];
                for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) { float d = new Vector2(x - s / 2f + 0.5f, y - s / 2f + 0.5f).magnitude / (s / 2f); float a = Mathf.Clamp01(1 - d); px[y * s + x] = new Color(1, 1, 1, a * a * (3 - 2 * a)); }
                T.soft = Save("YumusakParcacik", s, px, alpha: true);
            }
            // temas gölgesi
            {
                int s = 256; var px = new Color[s * s];
                for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                {
                    float u = Mathf.Abs(x - s / 2f + 0.5f) / (s / 2f), v = Mathf.Abs(y - s / 2f + 0.5f) / (s / 2f);
                    float d = Mathf.Pow(Mathf.Pow(u, 4) + Mathf.Pow(v, 4), 0.25f);
                    float a = Mathf.Clamp01((1 - d) * 2.2f); px[y * s + x] = new Color(0, 0, 0, a * 0.75f);
                }
                T.shadow = Save("TemasGolgesi", s, px, alpha: true);
            }
            // teslimat alanı taraması
            T.hatch = Gen("Tarama", 256, (u, v) => { bool s = ((u + v) * 8) % 1 < 0.45f; return (s ? new Color(0.85f, 0.7f, 0.18f) : new Color(0.15f, 0.15f, 0.15f), 0f); }, 0).albedo;
            // ızgara
            T.grate = Gen("Izgara", 256, (u, v) => { bool bar = (v * 16) % 1 < 0.5f; return (bar ? new Color(0.42f, 0.44f, 0.45f) : new Color(0.04f, 0.04f, 0.04f), 0f); }, 0).albedo;
            // ahşap
            T.wood = Gen("Ahsap", 512, (u, v) => { float n = Fbm(u * 0.2f, v * 3f, 8, 4, 101); var c = new Color(0.45f, 0.32f, 0.2f) * (0.8f + n * 0.4f); return (c, 0f); }, 0).albedo;
            EditorUtility.ClearProgressBar();
            return T;
        }

        // ================= malzemeler =================
        class Mats
        {
            public Material concrete, office, asphalt, street, tiles, plaster, clad, slats, steel, steelDark, roof, led, yellow, white, grate, hatch, grass, pavers, curb, wood,
                deskTop, black, glassPanel, signPanel, leaf, trunk, bucketBlue, bucketRed, soapWater, rinseWater, machine, screen, neighbor1, neighbor2, billboard;
            public Material overlay, water, foam, mist, paint, glass, trim, chrome, rubber, rim, headlamp, taillamp, plate, disc, cardboard, toolYellow, toolDark, toolMetal, mitt, towel, wax, bottle, shadow;
        }

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        static Material Mat(string name, Color c, float smooth, float metal = 0, Texture2D tex = null, Texture2D nrm = null, float tile = 1, Shader sh = null)
        {
            var m = new Material(sh ? sh : Lit) { name = name };
            m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (tex) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(1 / tile, 1 / tile)); }
            if (nrm) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
            m.enableInstancing = true;
            string path = $"{MatDir}/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            tileOf[m] = tex ? tile : 1;
            return m;
        }
        static void Emissive(Material m, Color c) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
        static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) { m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha); }
            m.SetFloat("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
        }
        static void Cutout(Material m) { m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = (int)RenderQueue.AlphaTest; }
        static void TwoSided(Material m) { if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0); }

        // ---------- Poly Haven (CC0) fotoğraf dokuları ----------
        const string PHDir = Root + "/PolyHaven";

        static TextureImporter Imp(string path, bool normal = false, bool linear = false, bool readable = false)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp == null) return null;
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = !(normal || linear);
            imp.isReadable = readable;
            imp.textureCompression = readable ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            imp.anisoLevel = 8; imp.wrapMode = TextureWrapMode.Repeat; imp.maxTextureSize = 2048;
            imp.SaveAndReimport();
            return imp;
        }

        /// Poly Haven dokusundan URP malzemesi kurar. puddles: zemine su birikintisi ekler (koyu ve parlak lekeler).
        static Material PH(string key, string matName, float tile, Color tint, float smoothScale, bool puddles, float metal = 0f)
        {
            string diff = $"{PHDir}/{key}_diff.jpg", nor = $"{PHDir}/{key}_nor.jpg", rough = $"{PHDir}/{key}_rough.jpg";
            if (!File.Exists(diff) || !File.Exists(nor) || !File.Exists(rough)) return null;
            EditorUtility.DisplayProgressBar("Köpük Garaj", "Fotoğraf dokusu hazırlanıyor: " + key, 0.5f);
            Imp(nor, normal: true); Imp(rough, linear: true, readable: true); Imp(diff, readable: puddles);
            var dT = AssetDatabase.LoadAssetAtPath<Texture2D>(diff);
            var nT = AssetDatabase.LoadAssetAtPath<Texture2D>(nor);
            var rT = AssetDatabase.LoadAssetAtPath<Texture2D>(rough);
            int w = rT.width, h = rT.height;
            var rp = rT.GetPixels32();
            Color32[] dp = puddles && dT.width == w ? dT.GetPixels32() : null;
            var ms = new Color[rp.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float s = (1f - rp[i].r / 255f) * smoothScale + 0.06f;
                if (dp != null)
                {
                    float n = Fbm(x / (float)w, y / (float)h, 3, 4, 77) + (Fbm(x / (float)w, y / (float)h, 24, 2, 78) - 0.5f) * 0.06f;
                    float pud = Mathf.Clamp01((n - 0.6f) / 0.09f); pud = pud * pud * (3 - 2 * pud);
                    float damp = Mathf.Clamp01((n - 0.48f) / 0.08f);
                    s = Mathf.Lerp(s, 0.6f, damp * 0.5f);
                    s = Mathf.Lerp(s, 0.9f, pud);
                    float k = 1f - 0.15f * damp - 0.35f * pud;
                    var c = dp[i]; dp[i] = new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), 255);
                }
                ms[i] = new Color(metal, 0, 0, Mathf.Clamp01(s));
            }
            var msPath = $"{PHDir}/{key}_{matName}_ms.png";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true); t.SetPixels(ms); t.Apply();
            File.WriteAllBytes(msPath, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(msPath, ImportAssetOptions.ForceUpdate); Imp(msPath, linear: true);
            Texture2D baseTex = dT;
            if (dp != null)
            {
                var wetPath = $"{PHDir}/{key}_{matName}_islak.png";
                var t2 = new Texture2D(w, h, TextureFormat.RGBA32, false); t2.SetPixels32(dp); t2.Apply();
                File.WriteAllBytes(wetPath, t2.EncodeToPNG()); Object.DestroyImmediate(t2);
                AssetDatabase.ImportAsset(wetPath, ImportAssetOptions.ForceUpdate); Imp(wetPath);
                baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(wetPath);
                Imp(diff); // artık okunması gerekmiyor
            }
            Imp(rough, linear: true); // yalnızca üretimde kullanıldı
            var m = new Material(Lit) { name = matName };
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BaseMap", baseTex);
            m.SetTexture("_BumpMap", nT); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f);
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(msPath)); m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_SmoothnessTextureChannel", 0); m.SetFloat("_Smoothness", 0.9f); m.SetFloat("_Metallic", 1f);
            m.SetTextureScale("_BaseMap", new Vector2(1 / tile, 1 / tile));
            m.enableInstancing = true;
            string path = $"{MatDir}/{matName}.mat";
            AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path);
            tileOf[m] = tile;
            EditorUtility.ClearProgressBar();
            return m;
        }

        static Mats MakeMaterials(Tex T)
        {
            var M = new Mats();
            M.concrete = Mat("Beton", Color.white, 0.32f, 0, T.concrete, T.concreteN, 4);
            M.office = Mat("OfisZemin", Color.white, 0.55f, 0, T.office, T.officeN, 1.2f);
            M.asphalt = Mat("Asfalt", Color.white, 0.18f, 0, T.asphalt, T.asphaltN, 4);
            M.street = Mat("Yol", new Color(0.8f, 0.8f, 0.82f), 0.2f, 0, T.asphalt, T.asphaltN, 4);
            M.tiles = Mat("DuvarFayansi", Color.white, 0.82f, 0, T.tiles, T.tilesN, 1);
            M.plaster = Mat("Siva", new Color(0.86f, 0.9f, 0.92f), 0.15f, 0, T.plaster, null, 3);
            M.clad = Mat("CepheSaci", new Color(0.55f, 0.66f, 0.74f), 0.45f, 0.6f, T.clad, T.cladN, 1);
            M.slats = Mat("Panjur", Color.white, 0.55f, 0.55f, T.slats, T.slatsN, 3.3f);
            M.steel = Mat("Celik", new Color(0.62f, 0.66f, 0.69f), 0.6f, 0.85f);
            M.steelDark = Mat("KoyuCelik", new Color(0.18f, 0.26f, 0.3f), 0.5f, 0.6f);
            M.roof = Mat("Tavan", new Color(0.78f, 0.8f, 0.82f), 0.2f, 0.2f);
            M.led = Mat("LedPanel", Color.white, 0.5f); Emissive(M.led, Color.white * 4f);
            M.yellow = Mat("SariBoya", new Color(0.92f, 0.72f, 0.12f), 0.35f);
            M.white = Mat("BeyazBoya", new Color(0.92f, 0.92f, 0.9f), 0.35f);
            M.grate = Mat("Izgara", Color.white, 0.5f, 0.6f, T.grate, null, 0.25f);
            M.hatch = Mat("TeslimatAlani", Color.white, 0.3f, 0, T.hatch, null, 0.8f);
            M.grass = Mat("Cim", Color.white, 0.05f, 0, T.grass, null, 3);
            M.pavers = Mat("KaldirimTasi", Color.white, 0.25f, 0, T.pavers, T.paversN, 1);
            M.curb = Mat("Bordur", new Color(0.72f, 0.72f, 0.7f), 0.2f, 0, T.concrete, T.concreteN, 2);
            M.wood = Mat("Ahsap", Color.white, 0.45f, 0, T.wood, null, 1);
            M.deskTop = M.wood;
            M.black = Mat("SiyahPlastik", new Color(0.03f, 0.03f, 0.035f), 0.4f);
            M.glassPanel = Mat("Cam", new Color(0.02f, 0.03f, 0.035f), 0.95f, 0.2f);
            M.signPanel = Mat("TabelaPanel", new Color(0.06f, 0.1f, 0.12f), 0.6f); Emissive(M.signPanel, new Color(0.05f, 0.25f, 0.3f));
            M.leaf = Mat("Yaprak", new Color(0.27f, 0.38f, 0.19f), 0.1f);
            M.trunk = Mat("Govde", new Color(0.32f, 0.25f, 0.18f), 0.1f);
            M.bucketBlue = Mat("KovaMavi", new Color(0.13f, 0.4f, 0.77f), 0.55f); TwoSided(M.bucketBlue);
            M.bucketRed = Mat("KovaKirmizi", new Color(0.77f, 0.2f, 0.17f), 0.55f); TwoSided(M.bucketRed);
            M.soapWater = Mat("SabunluSu", new Color(0.92f, 0.94f, 0.95f), 0.3f);
            M.rinseWater = Mat("DurulamaSuyu", new Color(0.3f, 0.42f, 0.45f), 0.95f);
            M.machine = Mat("Makine", new Color(0.88f, 0.7f, 0.15f), 0.45f);
            M.screen = Mat("Ekran", new Color(0.02f, 0.03f, 0.04f), 0.9f); Emissive(M.screen, new Color(0.02f, 0.06f, 0.08f));
            M.neighbor1 = Mat("KomsuBina1", new Color(0.72f, 0.66f, 0.56f), 0.1f, 0, T.plaster, null, 3);
            M.neighbor2 = Mat("KomsuBina2", new Color(0.6f, 0.66f, 0.68f), 0.1f, 0, T.plaster, null, 3);
            M.billboard = Mat("Pano", new Color(0.12f, 0.45f, 0.62f), 0.4f); Emissive(M.billboard, new Color(0.05f, 0.2f, 0.28f));

            var partSh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            M.water = Mat("SuParcacik", new Color(0.85f, 0.92f, 1f, 0.5f), 0, 0, T.soft, null, 1, partSh); Transparent(M.water);
            M.foam = Mat("KopukParcacik", new Color(1, 1, 1, 0.95f), 0, 0, T.soft, null, 1, partSh); Transparent(M.foam);
            M.mist = Mat("SisParcacik", new Color(1, 1, 1, 0.35f), 0, 0, T.soft, null, 1, partSh); Transparent(M.mist);
            M.overlay = new Material(Shader.Find("KopukGaraj/WashOverlay")) { name = "YikamaKatmani" };
            AssetDatabase.DeleteAsset($"{MatDir}/YikamaKatmani.mat"); AssetDatabase.CreateAsset(M.overlay, $"{MatDir}/YikamaKatmani.mat");

            var complex = Shader.Find("Universal Render Pipeline/Complex Lit");
            M.paint = Mat("AracBoyasi", new Color(0.11f, 0.22f, 0.4f), 0.72f, 0.55f, null, null, 1, complex ? complex : Lit);
            if (M.paint.HasProperty("_ClearCoatMask")) { M.paint.EnableKeyword("_CLEARCOAT"); M.paint.SetFloat("_ClearCoat", 1); M.paint.SetFloat("_ClearCoatMask", 1); M.paint.SetFloat("_ClearCoatSmoothness", 0.95f); }
            M.glass = Mat("AracCami", new Color(0.015f, 0.02f, 0.025f), 0.97f, 0.1f);
            M.trim = Mat("AracTrim", new Color(0.02f, 0.02f, 0.022f), 0.5f);
            M.chrome = Mat("Krom", new Color(0.92f, 0.92f, 0.93f), 0.93f, 1f);
            M.rubber = Mat("Lastik", new Color(0.035f, 0.035f, 0.037f), 0.28f); TwoSided(M.rubber);
            M.rim = Mat("Jant", Color.white, 0.82f, 0.95f, T.rim, null, 1); Cutout(M.rim); TwoSided(M.rim);
            M.headlamp = Mat("Far", new Color(0.75f, 0.77f, 0.8f), 0.96f, 0.7f); Emissive(M.headlamp, new Color(1f, 0.97f, 0.9f) * 0.9f);
            M.taillamp = Mat("Stop", new Color(0.4f, 0.01f, 0.015f), 0.92f, 0.1f); Emissive(M.taillamp, new Color(0.9f, 0.02f, 0.02f) * 0.7f);
            M.plate = Mat("Plaka", new Color(0.95f, 0.95f, 0.93f), 0.4f);
            M.disc = Mat("FrenDiski", new Color(0.45f, 0.46f, 0.47f), 0.55f, 0.9f);
            M.cardboard = Mat("Karton", Color.white, 0.15f, 0, T.cardboard, null, 0.5f);
            M.toolYellow = Mat("AletSari", new Color(0.88f, 0.7f, 0.15f), 0.5f);
            M.toolDark = Mat("AletKoyu", new Color(0.06f, 0.07f, 0.08f), 0.45f);
            M.toolMetal = Mat("AletMetal", new Color(0.7f, 0.72f, 0.74f), 0.8f, 1f);
            M.mitt = Mat("Eldiven", new Color(0.18f, 0.43f, 0.84f), 0.0f);
            M.towel = Mat("Havlu", new Color(0.55f, 0.63f, 0.72f), 0.0f);
            M.wax = Mat("CilaPedi", new Color(0.94f, 0.65f, 0.25f), 0.1f);
            M.bottle = Mat("Sise", Color.white, 0.6f);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            M.shadow = Mat("TemasGolgesiMat", new Color(0, 0, 0, 0.85f), 0, 0, T.shadow, null, 1, unlit); Transparent(M.shadow);
            // Poly Haven fotoğraf dokuları varsa üretilen dokuların yerine geçer
            M.concrete = PH("BolmeZemini", "BolmeZemini_PH", 3f, new Color(0.92f, 0.94f, 0.96f), 0.55f, true) ?? M.concrete;
            M.tiles = PH("DuvarFayansi", "DuvarFayansi_PH", 1.2f, Color.white, 0.95f, false) ?? M.tiles;
            M.plaster = PH("DuvarBeton", "DuvarBeton_PH", 3f, new Color(0.95f, 0.98f, 1.0f), 0.45f, false) ?? M.plaster;
            M.clad = PH("CepheSaci", "CepheSaci_PH", 2f, new Color(0.95f, 0.97f, 1.0f), 0.6f, false, 0.35f) ?? M.clad;
            M.asphalt = PH("Asfalt", "Asfalt_PH", 4f, Color.white, 0.4f, true) ?? M.asphalt;
            M.street = PH("Asfalt", "Yol_PH", 4f, new Color(0.82f, 0.82f, 0.85f), 0.35f, false) ?? M.street;
            M.office = PH("OfisZemini", "OfisZemini_PH", 1.2f, new Color(0.95f, 0.93f, 0.9f), 0.75f, false) ?? M.office;
            M.pavers = PH("Kaldirim", "Kaldirim_PH", 2f, new Color(0.78f, 0.78f, 0.8f), 0.35f, false) ?? M.pavers;
            M.curb = PH("DuvarBeton", "Bordur_PH", 1.5f, new Color(0.85f, 0.85f, 0.83f), 0.3f, false) ?? M.curb;
            foreach (var m in new[] { M.water, M.foam, M.mist, M.shadow, M.rim, M.rubber, M.bucketBlue, M.bucketRed }) EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return M;
        }

        // ================= geometri yardımcıları =================
        static Mesh BoxMesh(Vector3 s, float tile)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3 h = s * 0.5f;
            void Face(Vector3 c, Vector3 r, Vector3 u, float w, float hh)
            {
                int b = v.Count; Vector3 nn = Vector3.Cross(u, r).normalized;
                v.Add(c - r * w / 2 - u * hh / 2); v.Add(c - r * w / 2 + u * hh / 2); v.Add(c + r * w / 2 + u * hh / 2); v.Add(c + r * w / 2 - u * hh / 2);
                for (int i = 0; i < 4; i++) n.Add(nn);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, hh / tile)); uv.Add(new Vector2(w / tile, hh / tile)); uv.Add(new Vector2(w / tile, 0));
                t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
            }
            Face(new Vector3(0, 0, h.z), Vector3.left, Vector3.up, s.x, s.y);
            Face(new Vector3(0, 0, -h.z), Vector3.right, Vector3.up, s.x, s.y);
            Face(new Vector3(h.x, 0, 0), Vector3.forward, Vector3.up, s.z, s.y);
            Face(new Vector3(-h.x, 0, 0), Vector3.back, Vector3.up, s.z, s.y);
            Face(new Vector3(0, h.y, 0), Vector3.right, Vector3.forward, s.x, s.z);
            Face(new Vector3(0, -h.y, 0), Vector3.right, Vector3.back, s.x, s.z);
            var m = new Mesh { name = "Kutu" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        static GameObject Box(string name, Vector3 center, Vector3 size, Material m, Transform parent = null, bool collider = true, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent ? parent : world, false);
            go.transform.localPosition = center;
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, 1f);
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }
        static GameObject BoxMM(string name, float x0, float x1, float y0, float y1, float z0, float z1, Material m, Transform parent = null, bool collider = true)
            => Box(name, new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), new Vector3(x1 - x0, y1 - y0, z1 - z0), m, parent, collider);

        static GameObject Prim(PrimitiveType p, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material m, Transform parent = null, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(p); go.name = name;
            go.transform.SetParent(parent ? parent : world, false);
            go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static TextMesh Text3D(string name, string text, Vector3 pos, Vector3 euler, float height, Color c, Transform parent = null, TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle st = FontStyle.Bold)
        {
            var go = new GameObject(name); go.transform.SetParent(parent ? parent : world, false);
            go.transform.localPosition = pos; go.transform.localEulerAngles = euler;
            var tm = go.AddComponent<TextMesh>(); tm.font = font; tm.text = text; tm.fontSize = 96; tm.characterSize = height / 9.6f * 1.0f;
            tm.anchor = anchor; tm.alignment = TextAlignment.Center; tm.color = c; tm.fontStyle = st;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }

        static BoxCollider Trigger(string name, Vector3 center, Vector3 size, Transform parent = null)
        {
            var go = new GameObject(name); go.transform.SetParent(parent ? parent : world, false); go.transform.localPosition = center;
            var bc = go.AddComponent<BoxCollider>(); bc.size = size; bc.isTrigger = true;
            return bc;
        }

        // ================= ışık =================
        static void BuildLighting(Mats M)
        {
            var sunGO = new GameObject("Gunes"); sunGO.transform.SetParent(world, false);
            var sun = sunGO.AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 2.2f; sun.color = new Color(1f, 0.96f, 0.9f);
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 1f; sun.shadowBias = 0.05f; sun.shadowNormalBias = 0.4f;
            sunGO.transform.rotation = Quaternion.Euler(48, 210, 0);
            sun.GetUniversalAdditionalLightData();
            RenderSettings.sun = sun;

            Material sky;
            string hdr = $"{PHDir}/Gokyuzu_learner_park.hdr";
            var hdrImp = File.Exists(hdr) ? (TextureImporter)AssetImporter.GetAtPath(hdr) : null;
            if (hdrImp != null)
            {
                // gerçek gökyüzü fotoğrafı (HDRI): ortam ışığı ve yansımalar buradan gelir
                hdrImp.textureShape = TextureImporterShape.TextureCube; hdrImp.sRGBTexture = false; hdrImp.maxTextureSize = 2048; hdrImp.mipmapEnabled = true;
                hdrImp.SaveAndReimport();
                sky = new Material(Shader.Find("Skybox/Cubemap")) { name = "Gokyuzu" };
                sky.SetTexture("_Tex", AssetDatabase.LoadAssetAtPath<Cubemap>(hdr));
                sky.SetFloat("_Exposure", 1.0f); sky.SetFloat("_Rotation", 40f);
                RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.ambientIntensity = 1f;
            }
            else
            {
                sky = new Material(Shader.Find("Skybox/Procedural")) { name = "Gokyuzu" };
                sky.SetFloat("_SunSize", 0.035f); sky.SetFloat("_AtmosphereThickness", 0.9f); sky.SetFloat("_Exposure", 1.2f);
                RenderSettings.ambientMode = AmbientMode.Trilight;
            }
            AssetDatabase.DeleteAsset($"{MatDir}/Gokyuzu.mat"); AssetDatabase.CreateAsset(sky, $"{MatDir}/Gokyuzu.mat");
            RenderSettings.skybox = sky;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.74f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.56f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.19f, 0.17f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 60; RenderSettings.fogEndDistance = 260;
            RenderSettings.fogColor = new Color(0.68f, 0.74f, 0.8f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            // iç aydınlatma: LED panellerin altında spot ışıklar
            var lights = new GameObject("IcAydinlatma").transform; lights.SetParent(world, false);
            void Spot(Vector3 p, float intensity, float range, bool shadow)
            {
                var g = new GameObject("Spot"); g.transform.SetParent(lights, false); g.transform.localPosition = p; g.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var l = g.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 135; l.innerSpotAngle = 60; l.intensity = intensity; l.range = range; l.color = new Color(1f, 0.98f, 0.95f);
                l.shadows = shadow ? LightShadows.Soft : LightShadows.None;
                l.GetUniversalAdditionalLightData();
            }
            foreach (var bx in Layout.BayX) { Spot(new Vector3(bx - 1.6f, 4.05f, -2.5f), 22, 11, true); Spot(new Vector3(bx + 1.6f, 4.05f, 2.5f), 22, 11, true); Spot(new Vector3(bx + 1.6f, 4.05f, -2.5f), 18, 11, false); Spot(new Vector3(bx - 1.6f, 4.05f, 2.5f), 18, 11, false); }
            Spot(new Vector3(8, 4.05f, -4), 16, 10, false); Spot(new Vector3(8, 4.05f, 3), 16, 10, false);

            // yansıma sondaları
            var p1 = new GameObject("YansimaIc").AddComponent<ReflectionProbe>(); p1.transform.SetParent(world, false);
            p1.transform.localPosition = new Vector3(0, 2.2f, 0); p1.size = new Vector3(24, 4.6f, 16); p1.boxProjection = true;
            p1.mode = ReflectionProbeMode.Realtime; p1.refreshMode = ReflectionProbeRefreshMode.OnAwake; p1.resolution = 256; p1.importance = 2;
            var p2 = new GameObject("YansimaDis").AddComponent<ReflectionProbe>(); p2.transform.SetParent(world, false);
            p2.transform.localPosition = new Vector3(0, 3f, 20); p2.size = new Vector3(120, 30, 30);
            p2.mode = ReflectionProbeMode.Realtime; p2.refreshMode = ReflectionProbeRefreshMode.OnAwake; p2.resolution = 128;

            // post-process
            var vol = new GameObject("PostProcess").AddComponent<Volume>(); vol.transform.SetParent(world, false); vol.isGlobal = true;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = prof.Add<Tonemapping>(true); tm.mode.overrideState = true; tm.mode.value = TonemappingMode.ACES;
            var bl = prof.Add<Bloom>(true); bl.threshold.Override(1.0f); bl.intensity.Override(0.45f); bl.scatter.Override(0.6f);
            var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.Override(0.25f); ca.contrast.Override(10f); ca.saturation.Override(6f);
            var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.18f);
            AssetDatabase.DeleteAsset($"{Root}/Settings_PostProcess.asset");
            AssetDatabase.CreateAsset(prof, $"{Root}/Settings_PostProcess.asset");
            foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
            vol.sharedProfile = prof;
        }

        // ================= zemin ve çevre =================
        static void BuildGround(Mats M)
        {
            BoxMM("IcZemin", -12, 3.75f, -0.1f, 0, -8, 8, M.concrete);
            BoxMM("OfisZemini", 3.75f, 12, -0.1f, 0.005f, -8, 8, M.office);
            BoxMM("OnAvlu", -60, 60, -0.1f, -0.002f, 8, 27.8f, M.asphalt);
            BoxMM("Bordur", -60, 60, -0.1f, 0.13f, 27.8f, 28.1f, M.curb);
            BoxMM("Yol", -60, 60, -0.12f, -0.01f, 28.1f, 34.6f, M.street);
            BoxMM("Kaldirim", -60, 60, -0.1f, 0.12f, 34.6f, 37.4f, M.pavers);
            BoxMM("ArkaSokak", -60, 60, -0.1f, -0.002f, -22, -8, M.asphalt);
            BoxMM("Cim", -120, 120, -0.2f, -0.03f, -80, 120, M.grass, null, true);
            // yol çizgileri
            for (float x = -58; x < 60; x += 6) Box("SeritCizgisi", new Vector3(x, -0.006f, 31.35f), new Vector3(2.8f, 0.01f, 0.14f), M.white, null, false, false);
            Box("KenarCizgisi", new Vector3(0, -0.006f, 28.4f), new Vector3(120, 0.01f, 0.12f), M.white, null, false, false);
            Box("KenarCizgisi", new Vector3(0, -0.006f, 34.3f), new Vector3(120, 0.01f, 0.12f), M.white, null, false, false);
            // bekleme kutuları ve yön okları
            for (int i = 0; i < 3; i++)
            {
                var q = Layout.QueueSpot(i);
                Box("Bekleme", q + new Vector3(-1.25f, 0.002f, 0), new Vector3(0.1f, 0.006f, 4.8f), M.white, null, false, false);
                Box("Bekleme", q + new Vector3(1.25f, 0.002f, 0), new Vector3(0.1f, 0.006f, 4.8f), M.white, null, false, false);
                Box("Bekleme", q + new Vector3(0, 0.002f, -2.4f), new Vector3(2.6f, 0.006f, 0.1f), M.white, null, false, false);
            }
            Text3D("BeklemeYazisi", "BEKLEME", new Vector3(-3.4f, 0.01f, 26.8f), new Vector3(90, 180, 0), 0.7f, new Color(0.92f, 0.92f, 0.9f));
            foreach (var bx in Layout.BayX)
            {
                Text3D("GirisOku", "▼ GİRİŞ", new Vector3(bx, 0.01f, 10.2f), new Vector3(90, 180, 0), 0.6f, new Color(0.92f, 0.92f, 0.9f));
                Text3D("CikisYazisi", "ÇIKIŞ ▼", new Vector3(bx, 0.01f, -10.2f), new Vector3(90, 180, 0), 0.6f, new Color(0.92f, 0.92f, 0.9f));
            }
        }

        static void BuildBuilding(Mats M)
        {
            var b = new GameObject("Bina").transform; b.SetParent(world, false);
            float H = Layout.WallH, t = 0.25f;
            // dış kabuk (cephe sacı) + iç sıva + alt fayans
            void WallX(float x0, float x1, float z, float y0, float y1, float inward)
            {
                BoxMM("Duvar", x0, x1, y0, y1, z - t / 2, z + t / 2, M.plaster, b);
                BoxMM("Cephe", x0, x1, y0, y1, z + (inward > 0 ? -t / 2 - 0.02f : t / 2), z + (inward > 0 ? -t / 2 : t / 2 + 0.02f), M.clad, b, false);
                if (y0 < 1.6f) BoxMM("Fayans", x0, x1, y0, Mathf.Min(1.6f, y1), z + (inward > 0 ? t / 2 : -t / 2 - 0.015f), z + (inward > 0 ? t / 2 + 0.015f : -t / 2), M.tiles, b, false);
            }
            void WallZ(float z0, float z1, float x, float y0, float y1, float inward)
            {
                BoxMM("Duvar", x - t / 2, x + t / 2, y0, y1, z0, z1, M.plaster, b);
                BoxMM("Cephe", x + (inward > 0 ? -t / 2 - 0.02f : t / 2), x + (inward > 0 ? -t / 2 : t / 2 + 0.02f), y0, y1, z0, z1, M.clad, b, false);
                if (y0 < 1.6f) BoxMM("Fayans", x + (inward > 0 ? t / 2 : -t / 2 - 0.015f), x + (inward > 0 ? t / 2 + 0.015f : -t / 2), y0, Mathf.Min(1.6f, y1), z0, z1, M.tiles, b, false);
            }
            // ön duvar (z=8), iç taraf -z → inward<0
            foreach (var (x0, x1) in new[] { (-12f, -9.3f), (-5.7f, -2.3f), (1.3f, 9.4f), (10.6f, 12f) }) WallX(x0, x1, 8, 0, H, -1);
            WallX(-9.3f, -5.7f, 8, 3.3f, H, -1); WallX(-2.3f, 1.3f, 8, 3.3f, H, -1); WallX(9.4f, 10.6f, 8, 2.3f, H, -1);
            // arka duvar (z=-8), iç taraf +z
            foreach (var (x0, x1) in new[] { (-12f, -9.3f), (-5.7f, -2.3f), (1.3f, 12f) }) WallX(x0, x1, -8, 0, H, 1);
            WallX(-9.3f, -5.7f, -8, 3.3f, H, 1); WallX(-2.3f, 1.3f, -8, 3.3f, H, 1);
            WallZ(-8.12f, 8.12f, -12, 0, H, 1);
            WallZ(-8.12f, 8.12f, 12, 0, H, -1);
            // bölme duvarları
            BoxMM("BolmeDuvari", -3.7f, -3.5f, 0, 3, -5, 5, M.tiles, b);
            BoxMM("OfisDuvari", 3.65f, 3.85f, 0, 3, -8, 1.2f, M.plaster, b);
            BoxMM("OfisDuvariFayans", 3.85f, 3.86f, 0, 1.2f, -8, 1.2f, M.tiles, b, false);
            BoxMM("OfisCami", 3.7f, 3.8f, 1.2f, 2.6f, -6f, -1f, M.glassPanel, b, false);
            // çatı ve tavan
            BoxMM("Cati", -12.3f, 12.3f, H, H + 0.3f, -8.3f, 8.3f, M.roof, b);
            BoxMM("Tavan", -12, 12, H - 0.02f, H, -8, 8, M.roof, b, false);
            for (float x = -10; x <= 10; x += 4) BoxMM("Kiris", x - 0.08f, x + 0.08f, H - 0.45f, H - 0.02f, -8, 8, M.steel, b, false);
            // bölme boyunca uzanan LED şeritler (konseptteki gibi)
            foreach (var bx in Layout.BayX) foreach (var dx in new[] { -1.8f, 0f, 1.8f })
            {
                Box("LedSerit", new Vector3(bx + dx, H - 0.5f, 0), new Vector3(0.1f, 0.04f, 13f), M.led, b, false, false);
                Box("LedKasa", new Vector3(bx + dx, H - 0.47f, 0), new Vector3(0.14f, 0.03f, 13.1f), M.steel, b, false, false);
            }
            foreach (var z in new[] { -5f, -1.5f, 2.5f, 6f }) Box("Led", new Vector3(8, H - 0.5f, z), new Vector3(1.2f, 0.05f, 0.6f), M.led, b, false, false);
            // cephe tabelası
            var sg = Box("CepheTabelasi", new Vector3(5.4f, 3.75f, 8.2f), new Vector3(8.4f, 1.1f, 0.12f), M.signPanel, b, false);
            Text3D("TabelaYazi", "KÖPÜK GARAJ", new Vector3(5.4f, 3.95f, 8.28f), new Vector3(0, 180, 0), 0.5f, Color.white, b);
            Text3D("TabelaAlt", "OTO YIKAMA · DETAY · CİLA", new Vector3(5.4f, 3.45f, 8.28f), new Vector3(0, 180, 0), 0.2f, new Color(0.62f, 0.85f, 0.9f), b);
        }

        static Bay[] BuildBays(Mats M)
        {
            var list = new List<Bay>();
            for (int i = 0; i < Layout.BayX.Length; i++)
            {
                float bx = Layout.BayX[i];
                var bt = new GameObject($"Bolme{i + 1}").transform; bt.SetParent(world, false); bt.localPosition = new Vector3(bx, 0, 0);
                var bay = bt.gameObject.AddComponent<Bay>(); bay.index = i;
                // zemin çizgileri, kanal ızgarası, durma çizgisi
                Box("SariCizgi", new Vector3(-3.1f, 0.003f, 0), new Vector3(0.1f, 0.006f, 15.2f), M.yellow, bt, false, false);
                Box("SariCizgi", new Vector3(3.1f, 0.003f, 0), new Vector3(0.1f, 0.006f, 15.2f), M.yellow, bt, false, false);
                Box("Kanal", new Vector3(0, 0.003f, 0), new Vector3(0.3f, 0.006f, 12f), M.grate, bt, false, false);
                // kapılar
                bay.front = MakeDoor(M, bt, 8f);
                bay.back = MakeDoor(M, bt, -8f);
                // ekran
                var scr = Box("BolmeEkrani", new Vector3(2.5f, 1.65f, 7.84f), new Vector3(0.9f, 0.58f, 0.04f), M.screen, bt, false);
                var term = scr.AddComponent<BayTerminal>(); term.bay = bay;
                var tc = scr.AddComponent<BoxCollider>(); tc.isTrigger = true; tc.size = new Vector3(1.1f, 1.0f, 0.5f);
                term.screen = Text3D("EkranYazi", "", new Vector3(2.5f, 1.65f, 7.81f), new Vector3(0, 0, 0), 0.055f, new Color(0.85f, 0.95f, 1f), bt, TextAnchor.MiddleCenter, FontStyle.Normal);
                bay.terminal = term;
                // kovalar
                var kv = new GameObject("Kovalar").transform; kv.SetParent(bt, false); kv.localPosition = new Vector3(2.65f, 0, 5.6f);
                MakeBucket(M.bucketBlue, M.soapWater, kv, 0); MakeBucket(M.bucketRed, M.rinseWater, kv, 0.45f);
                kv.gameObject.AddComponent<BucketStation>();
                var kc = kv.gameObject.AddComponent<BoxCollider>(); kc.center = new Vector3(0.22f, 0.25f, 0); kc.size = new Vector3(1f, 0.5f, 0.5f);
                // basınçlı yıkama makinesi
                Box("YikamaMakinesi", new Vector3(-2.85f, 0.42f, 6.6f), new Vector3(0.6f, 0.84f, 0.45f), M.machine, bt, true);
                Prim(PrimitiveType.Cylinder, "HortumMakarasi", new Vector3(-2.85f, 1.15f, 6.6f), new Vector3(0.55f, 0.06f, 0.55f), new Vector3(90, 0, 0), M.black, bt);
                // kimyasal rafı: renkli sprey şişeleri ve bidonlar (konseptteki gibi)
                {
                    float sx = i == 0 ? -3.6f : -2.75f;
                    var sh = new GameObject("KimyasalRafi").transform; sh.SetParent(bt, false); sh.localPosition = new Vector3(sx, 0, 2.6f);
                    foreach (var y in new[] { 0.35f, 0.95f, 1.55f }) Box("Raf", new Vector3(0, y, 0), new Vector3(0.4f, 0.03f, 1.8f), M.steel, sh, false);
                    foreach (var zz in new[] { -0.88f, 0.88f }) foreach (var xx in new[] { -0.18f, 0.18f }) Box("Dikme", new Vector3(xx, 0.85f, zz), new Vector3(0.035f, 1.7f, 0.035f), M.steel, sh, false);
                    var col = sh.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.85f, 0); col.size = new Vector3(0.45f, 1.7f, 1.85f);
                    var mats = BottleMats();
                    var r = new System.Random(11 + i);
                    for (int row = 0; row < 3; row++)
                        for (int k = 0; k < 8; k++)
                        {
                            float y = new[] { 0.365f, 0.965f, 1.565f }[row];
                            bool can = row == 0 && k % 2 == 0;
                            float hh = can ? 0.32f : 0.26f + (float)r.NextDouble() * 0.04f, rad = can ? 0.2f : 0.085f;
                            var m = mats[r.Next(mats.Length)];
                            var bot = Prim(can ? PrimitiveType.Cube : PrimitiveType.Cylinder, "Sise", new Vector3(((k % 2) - 0.5f) * 0.14f, y + hh / 2, -0.78f + k * 0.21f), can ? new Vector3(0.18f, hh, 0.2f) : new Vector3(rad, hh / 2, rad), Vector3.zero, m, sh);
                            if (!can)
                            {
                                Prim(PrimitiveType.Cube, "Tetik", new Vector3(((k % 2) - 0.5f) * 0.14f, y + hh + 0.03f, -0.78f + k * 0.21f + 0.02f), new Vector3(0.035f, 0.06f, 0.07f), Vector3.zero, M.black, sh);
                            }
                        }
                }
                // 2. bölme kilit bandı
                if (i == 1)
                {
                    var tape = new GameObject("KilitBandi").transform; tape.SetParent(bt, false);
                    Box("Bant", new Vector3(0, 1.0f, 6.5f), new Vector3(6.4f, 0.12f, 0.03f), M.yellow, tape, true);
                    Box("Bant", new Vector3(0, 1.0f, -6.5f), new Vector3(6.4f, 0.12f, 0.03f), M.yellow, tape, true);
                    var pl = Box("KilitTabela", new Vector3(0, 1.5f, 6.48f), new Vector3(1.8f, 0.9f, 0.03f), M.white, tape, false);
                    Text3D("KilitYazi", "KAPALI BÖLME\nYönetim panelinden\nsatın al: 6.000 ₺", new Vector3(0, 1.5f, 6.51f), new Vector3(0, 180, 0), 0.12f, new Color(0.7f, 0.12f, 0.1f), tape);
                    // bandın geçilmesini engelleyen görünmez duvar
                    var blk = new GameObject("BantEngeli"); blk.transform.SetParent(tape, false); blk.transform.localPosition = new Vector3(0, 1, 6.5f);
                    blk.AddComponent<BoxCollider>().size = new Vector3(6.4f, 2, 0.2f);
                    bay.lockedTape = tape.gameObject;
                }
                list.Add(bay);
            }
            return list.ToArray();
        }

        static Material[] bottleMats;
        static Material[] BottleMats()
        {
            if (bottleMats != null && bottleMats[0]) return bottleMats;
            var cols = new[] { new Color(0.95f, 0.55f, 0.65f), new Color(0.95f, 0.85f, 0.2f), new Color(0.45f, 0.8f, 0.3f), new Color(0.25f, 0.5f, 0.9f), new Color(0.95f, 0.95f, 0.93f), new Color(0.9f, 0.4f, 0.15f), new Color(0.6f, 0.3f, 0.75f) };
            bottleMats = new Material[cols.Length];
            for (int i = 0; i < cols.Length; i++) bottleMats[i] = Mat("KimyasalSise" + i, cols[i], 0.75f);
            return bottleMats;
        }

        static RollDoor MakeDoor(Mats M, Transform bay, float z)
        {
            var d = new GameObject(z > 0 ? "OnKapi" : "ArkaKapi").transform; d.SetParent(bay, false); d.localPosition = new Vector3(0, 0, z);
            var rd = d.gameObject.AddComponent<RollDoor>();
            var panel = Box("Panjur", new Vector3(0, 1.65f, 0), new Vector3(3.6f, 1f, 0.06f), M.slats, d, false);
            panel.transform.localScale = new Vector3(1, 3.3f, 1);
            panel.isStatic = false;
            rd.panel = panel.transform;
            Prim(PrimitiveType.Cylinder, "Silindir", new Vector3(0, 3.58f, z > 0 ? -0.35f : 0.35f), new Vector3(0.52f, 1.9f, 0.52f), new Vector3(0, 0, 90), M.steel, d);
            var blk = new GameObject("KapiEngeli"); blk.transform.SetParent(d, false); blk.transform.localPosition = new Vector3(0, 1.65f, 0);
            var bc = blk.AddComponent<BoxCollider>(); bc.size = new Vector3(3.6f, 3.3f, 0.2f);
            rd.blocker = bc;
            return rd;
        }

        static void MakeBucket(Material body, Material water, Transform parent, float x)
        {
            Prim(PrimitiveType.Cylinder, "Kova", new Vector3(x, 0.18f, 0), new Vector3(0.32f, 0.18f, 0.32f), Vector3.zero, body, parent);
            Prim(PrimitiveType.Cylinder, "Su", new Vector3(x, 0.33f, 0), new Vector3(0.3f, 0.01f, 0.3f), Vector3.zero, water, parent);
        }

        static (SupplyShelf, OpenSign, Transform, GameObject) BuildOffice(Mats M)
        {
            var o = new GameObject("Ofis").transform; o.SetParent(world, false);
            // masa ve bilgisayar
            BoxMM("Masa", 7.3f, 9.5f, 0.72f, 0.77f, -7.65f, -6.8f, M.deskTop, o);
            BoxMM("MasaAyak", 7.32f, 7.38f, 0, 0.72f, -7.6f, -6.85f, M.steel, o); BoxMM("MasaAyak", 9.42f, 9.48f, 0, 0.72f, -7.6f, -6.85f, M.steel, o);
            var mon = Box("Monitor", new Vector3(8.4f, 1.08f, -7.45f), new Vector3(0.72f, 0.44f, 0.04f), M.screen, o, false);
            Box("MonitorAyak", new Vector3(8.4f, 0.88f, -7.48f), new Vector3(0.06f, 0.2f, 0.06f), M.steel, o, false);
            Box("Klavye", new Vector3(8.4f, 0.785f, -7.1f), new Vector3(0.46f, 0.02f, 0.15f), M.black, o, false);
            Text3D("MonitorYazi", "KÖPÜK GARAJ\nYÖNETİM PANELİ\n\n[E] ile kullan", new Vector3(8.4f, 1.08f, -7.42f), new Vector3(0, 180, 0), 0.05f, new Color(0.5f, 0.85f, 0.95f), o);
            var pc = new GameObject("Bilgisayar"); pc.transform.SetParent(o, false); pc.transform.localPosition = new Vector3(8.4f, 1.0f, -7.2f);
            var pcc = pc.AddComponent<BoxCollider>(); pcc.isTrigger = true; pcc.size = new Vector3(1.0f, 0.8f, 0.8f);
            pc.AddComponent<PCTerminal>();
            Box("Sandalye", new Vector3(8.4f, 0.48f, -6.25f), new Vector3(0.5f, 0.08f, 0.5f), M.black, o, true);
            Box("SandalyeArka", new Vector3(8.4f, 0.85f, -6.02f), new Vector3(0.5f, 0.6f, 0.06f), M.black, o, false);
            Prim(PrimitiveType.Cylinder, "SandalyeAyak", new Vector3(8.4f, 0.22f, -6.25f), new Vector3(0.06f, 0.22f, 0.06f), Vector3.zero, M.steel, o);

            // müşteri bekleme alanı: bölme duvarı boyunca ahşap bank, levha, su sebili
            {
                float x0 = Layout.BenchX0, x1 = Layout.BenchX1, z0 = Layout.BenchZ0, z1 = Layout.BenchZ1, h = Layout.BenchH;
                for (int k = 0; k < 4; k++)   // oturak çıtaları
                {
                    float a = x0 + 0.02f + k * (x1 - x0 - 0.04f) / 4f;
                    BoxMM("BankCitasi", a + 0.005f, a + (x1 - x0 - 0.04f) / 4f - 0.01f, h - 0.035f, h, z0, z1, M.wood, o, k == 0);
                }
                BoxMM("BankSirti", x0, x0 + 0.05f, h + 0.08f, h + 0.22f, z0, z1, M.wood, o, false);
                BoxMM("BankSirti", x0, x0 + 0.05f, h + 0.3f, h + 0.44f, z0, z1, M.wood, o, false);
                foreach (float z in new[] { z0 + 0.12f, (z0 + z1) / 2f, z1 - 0.12f })
                {
                    BoxMM("BankAyak", x0 + 0.06f, x1 - 0.04f, 0, h - 0.035f, z - 0.025f, z + 0.025f, M.steel, o, false);
                    BoxMM("BankAyakSirt", x0 + 0.04f, x0 + 0.08f, h, h + 0.46f, z - 0.02f, z + 0.02f, M.steel, o, false);
                }
                Box("BeklemeLevhasi", new Vector3(3.88f, 1.78f, (z0 + z1) / 2f), new Vector3(0.025f, 0.34f, 2.1f), M.signPanel, o, false, false);
                Text3D("BeklemeLevhaYazi", "MÜŞTERİ BEKLEME", new Vector3(3.9f, 1.79f, (z0 + z1) / 2f), new Vector3(0, -90, 0), 0.15f, Color.white, o);
                // su sebili
                Box("SuSebili", new Vector3(4.18f, 0.5f, -7.55f), new Vector3(0.32f, 1.0f, 0.32f), M.white, o, true);
                Prim(PrimitiveType.Cylinder, "SebilDamacana", new Vector3(4.18f, 1.2f, -7.55f), new Vector3(0.27f, 0.2f, 0.27f), Vector3.zero, M.bucketBlue, o);
                Box("SebilMusluk", new Vector3(4.36f, 0.82f, -7.55f), new Vector3(0.05f, 0.06f, 0.08f), M.black, o, false, false);
            }

            // malzeme rafı
            var sh = new GameObject("MalzemeRafi").transform; sh.SetParent(o, false); sh.localPosition = new Vector3(11.5f, 0, -3.6f);
            var rows = new Transform[3];
            float[] ys = { 0.15f, 0.85f, 1.55f, 2.25f };
            for (int i = 0; i < 4; i++) { Box("RafTahtasi", new Vector3(0, ys[i], 0), new Vector3(0.55f, 0.04f, 4.2f), M.steel, sh, false); }
            foreach (var z in new[] { -2.05f, 2.05f }) foreach (var x in new[] { -0.25f, 0.25f }) Box("RafDikme", new Vector3(x, 1.2f, z), new Vector3(0.05f, 2.4f, 0.05f), M.steel, sh, false);
            for (int i = 0; i < 3; i++) { rows[i] = new GameObject("Raf" + i).transform; rows[i].SetParent(sh, false); rows[i].localPosition = new Vector3(0, ys[i] + 0.02f, 0); }
            var shelf = sh.gameObject.AddComponent<SupplyShelf>(); shelf.rows = rows;
            var sbc = sh.gameObject.AddComponent<BoxCollider>(); sbc.center = new Vector3(0, 1.2f, 0); sbc.size = new Vector3(0.7f, 2.4f, 4.3f);
            Text3D("RafEtiket", "ŞAMPUAN", new Vector3(-0.29f, 0.32f, 0), new Vector3(0, 90, 0), 0.07f, Color.white, sh);
            Text3D("RafEtiket", "JANT / BÖCEK", new Vector3(-0.29f, 1.02f, 0), new Vector3(0, 90, 0), 0.07f, Color.white, sh);
            Text3D("RafEtiket", "CİLA", new Vector3(-0.29f, 1.72f, 0), new Vector3(0, 90, 0), 0.07f, Color.white, sh);

            // teslimat alanı
            var del = new GameObject("TeslimatAlani").transform; del.SetParent(o, false); del.localPosition = Layout.Delivery;
            Box("Tarama", new Vector3(0, 0.008f, 0), new Vector3(2.8f, 0.006f, 3f), M.hatch, del, false, false);
            Text3D("TeslimatYazi", "TESLİMAT", new Vector3(0, 0.02f, -1.75f), new Vector3(90, 180, 0), 0.35f, new Color(0.9f, 0.75f, 0.2f), del);

            // açık / kapalı tabelası (kapının iç tarafı)
            var sgn = new GameObject("AcikKapaliTabela").transform; sgn.SetParent(o, false); sgn.localPosition = new Vector3(8.6f, 1.75f, 7.82f);
            var panel = Box("Panel", Vector3.zero, new Vector3(0.95f, 0.48f, 0.04f), M.signPanel, sgn, false);
            var sign = sgn.gameObject.AddComponent<OpenSign>(); sign.panel = panel.GetComponent<Renderer>();
            sign.text = Text3D("Yazi", "KAPALI", new Vector3(0, 0.02f, -0.03f), Vector3.zero, 0.22f, new Color(1, 0.36f, 0.36f), sgn);
            Text3D("Saat", "08:00 – 20:00", new Vector3(0, -0.17f, -0.03f), Vector3.zero, 0.06f, new Color(0.6f, 0.7f, 0.72f), sgn);
            var sc = sgn.gameObject.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = new Vector3(1.2f, 0.8f, 0.6f);

            // yol kenarı direk tabela
            var py = new GameObject("DirekTabela").transform; py.SetParent(world, false); py.localPosition = new Vector3(15, 0, 26.5f);
            Box("Direk", new Vector3(0, 2.6f, 0), new Vector3(0.25f, 5.2f, 0.25f), M.steel, py, true);
            Box("Kutu", new Vector3(0, 5.6f, 0), new Vector3(2.4f, 2.9f, 0.4f), M.signPanel, py, false);
            Text3D("Ust", "KÖPÜK\nGARAJ", new Vector3(0, 6.35f, 0.21f), new Vector3(0, 180, 0), 0.5f, Color.white, py);
            Text3D("Ust", "KÖPÜK\nGARAJ", new Vector3(0, 6.35f, -0.21f), Vector3.zero, 0.5f, Color.white, py);
            Text3D("Alt", "OTO YIKAMA", new Vector3(0, 5.35f, -0.21f), Vector3.zero, 0.22f, new Color(0.62f, 0.85f, 0.9f), py);
            sign.pylonText = Text3D("Durum", "KAPALI", new Vector3(0, 4.6f, -0.21f), Vector3.zero, 0.4f, new Color(1, 0.36f, 0.36f), py);

            // reklam panosu (geliştirme)
            var bb = new GameObject("ReklamPanosu").transform; bb.SetParent(world, false); bb.localPosition = new Vector3(-24, 0, 38.5f);
            Box("Pano", new Vector3(0, 4.5f, 0), new Vector3(6, 3, 0.2f), M.billboard, bb, false);
            foreach (var x in new[] { -2f, 2f }) Box("Ayak", new Vector3(x, 1.6f, 0.2f), new Vector3(0.2f, 3.2f, 0.2f), M.steel, bb, true);
            Text3D("PanoYazi", "KÖPÜK GARAJ\nElde yıkama · Cila\n200 m ileride", new Vector3(0, 4.5f, -0.12f), Vector3.zero, 0.42f, Color.white, bb);
            bb.gameObject.SetActive(false);
            return (shelf, sign, del, bb.gameObject);
        }

        /// 6 m x 6 m'lik (2 kat, 2 pencere) apartman cephesi dokusu; bazı pencereler perdeli ya da ışıklı.
        static Material ApartmentMat(string name, Color wall, int seed)
        {
            var (a, n) = Gen(name, 1024, (u, v) =>
            {
                float fx = (u * 2f) % 1f, fy = (v * 2f) % 1f;
                int wx = (int)(u * 2f), wy = (int)(v * 2f);
                float noise = Fbm(u, v, 16, 4, 300 + seed);
                Color c = wall * (0.9f + noise * 0.15f);
                float h = 0;
                bool slab = fy < 0.04f;
                if (slab) { c = wall * 0.75f; h = 0.6f; }
                bool frame = fx > 0.24f && fx < 0.76f && fy > 0.28f && fy < 0.8f;
                bool glass = fx > 0.26f && fx < 0.74f && fy > 0.3f && fy < 0.78f;
                if (frame) { c = new Color(0.9f, 0.9f, 0.88f); h = -0.3f; }
                if (glass)
                {
                    float r = H(wx, wy, seed) ;
                    Color g = Color.Lerp(new Color(0.12f, 0.16f, 0.2f), new Color(0.35f, 0.42f, 0.5f), Mathf.Clamp01(fy * 1.2f - 0.2f));
                    if (r > 0.7f) g = Color.Lerp(g, new Color(0.8f, 0.75f, 0.6f), 0.6f);           // perde
                    if (Mathf.Abs(fx - 0.5f) < 0.01f) g = new Color(0.85f, 0.85f, 0.83f);              // kayıt
                    c = g; h = -1f;
                }
                bool sill = fx > 0.22f && fx < 0.78f && fy > 0.25f && fy < 0.28f;
                if (sill) { c = new Color(0.8f, 0.8f, 0.78f); h = 0.4f; }
                return (c, h);
            }, 3f);
            var m = Mat(name + "_Mat", Color.white, 0.25f, 0, a, n, 6f);
            return m;
        }

        static void BuildSurroundings(Mats M)
        {
            var s = new GameObject("Cevre").transform; s.SetParent(world, false);
            var rnd = new System.Random(5);
            for (float x = -50; x <= 50; x += 9)
            {
                if (Mathf.Abs(x - 15) < 3) continue;
                Prim(PrimitiveType.Cylinder, "AgacGovde", new Vector3(x, 1.2f, 38.6f), new Vector3(0.28f, 1.2f, 0.28f), Vector3.zero, M.trunk, s, true);
                float r = 2.4f + (float)rnd.NextDouble() * 0.8f;
                Prim(PrimitiveType.Sphere, "AgacTac", new Vector3(x, 3.4f, 38.6f), new Vector3(r, r * 1.1f, r), Vector3.zero, M.leaf, s);
            }
            for (float x = -40; x <= 40; x += 20)
            {
                Box("SokakLambasi", new Vector3(x, 3, 35.2f), new Vector3(0.12f, 6, 0.12f), M.steel, s, true);
                Box("Lamba", new Vector3(x, 6, 34.8f), new Vector3(0.3f, 0.12f, 1.0f), M.led, s, false, false);
            }
            // apartmanlar: pencereli cephe dokusu, 5-8 kat
            var facades = new[] { ApartmentMat("Apartman1", new Color(0.86f, 0.8f, 0.7f), 1), ApartmentMat("Apartman2", new Color(0.9f, 0.88f, 0.84f), 2), ApartmentMat("Apartman3", new Color(0.78f, 0.6f, 0.5f), 3) };
            for (int i = 0; i < 7; i++)
            {
                float w = 14 + (float)rnd.NextDouble() * 6, floors = 5 + rnd.Next(4), h = floors * 3f;
                var bld = Box("Apartman", new Vector3(-60 + i * 21, h / 2, 50), new Vector3(w, h, 12), facades[i % 3], s, true);
                Box("Cati", new Vector3(-60 + i * 21, h + 0.3f, 50), new Vector3(w + 0.4f, 0.6f, 12.4f), M.roof, s, false);
            }
            for (int i = 0; i < 4; i++)
            {
                float floors = 4 + rnd.Next(3), h = floors * 3f;
                Box("Apartman", new Vector3(-30 + i * 22, h / 2, -32), new Vector3(16, h, 12), facades[(i + 1) % 3], s, true);
            }
            Box("KomsuBina", new Vector3(-28, 3.5f, 0), new Vector3(14, 7, 18), M.neighbor2, s, true);
            Box("KomsuBina", new Vector3(28, 3f, 0), new Vector3(14, 6, 18), M.neighbor1, s, true);
            Box("ArkaDuvar", new Vector3(0, 1.2f, -22.5f), new Vector3(120, 2.4f, 0.3f), M.plaster, s, true);
            // avlu sınırı (oyuncu dışarı taşmasın)
            var lim = new GameObject("Sinirlar").transform; lim.SetParent(s, false);
            foreach (var (c, z) in new[] { (new Vector3(-45, 1.5f, 8), new Vector3(0.2f, 3, 70)), (new Vector3(45, 1.5f, 8), new Vector3(0.2f, 3, 70)), (new Vector3(0, 1.5f, 37.5f), new Vector3(90, 3, 0.2f)) })
            { var g = new GameObject("Sinir"); g.transform.SetParent(lim, false); g.transform.localPosition = c; g.AddComponent<BoxCollider>().size = z; }
        }

        static void BuildGame(Mats M, Bay[] bays, SupplyShelf shelf, OpenSign sign, Transform delivery, GameObject billboard)
        {
            var gmGO = new GameObject("Oyun");
            var A = gmGO.AddComponent<GameAssets>();
            A.washOverlay = M.overlay; A.waterParticle = M.water; A.foamParticle = M.foam; A.mistParticle = M.mist;
            A.carPaint = M.paint; A.carGlass = M.glass; A.carTrim = M.trim; A.carChrome = M.chrome; A.carRubber = M.rubber; A.carRim = M.rim;
            A.carHeadlamp = M.headlamp; A.carTaillamp = M.taillamp; A.carPlate = M.plate; A.carDisc = M.disc;
            A.cardboard = M.cardboard; A.toolYellow = M.toolYellow; A.toolDark = M.toolDark; A.toolMetal = M.toolMetal;
            A.mitt = M.mitt; A.towel = M.towel; A.waxPad = M.wax; A.bottle = M.bottle; A.contactShadow = M.shadow; A.font = font;
            var gm = gmGO.AddComponent<GameManager>();
            gm.bays = bays; gm.shelf = shelf; gm.sign = sign; gm.deliveryArea = delivery; gm.billboard = billboard;
            gm.sun = RenderSettings.sun; gm.skybox = RenderSettings.skybox;
            gmGO.AddComponent<UIManager>();

            var player = new GameObject("Oyuncu");
            player.transform.position = Layout.PlayerSpawn;
            player.transform.rotation = Quaternion.Euler(0, -90, 0);
            var cc = player.AddComponent<CharacterController>(); cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.3f; cc.skinWidth = 0.03f;
            var camGO = new GameObject("Kamera"); camGO.tag = "MainCamera";
            camGO.transform.SetParent(player.transform, false); camGO.transform.localPosition = new Vector3(0, 1.65f, 0);
            var cam = camGO.AddComponent<Camera>(); cam.fieldOfView = 70; cam.nearClipPlane = 0.03f; cam.farClipPlane = 420;
            camGO.AddComponent<AudioListener>();
            var cd = cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = true; cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; cd.antialiasingQuality = AntialiasingQuality.High; cd.renderShadows = true;
            var hold = new GameObject("TasimaNoktasi"); hold.transform.SetParent(camGO.transform, false); hold.transform.localPosition = new Vector3(0, -0.35f, 0.75f);
            var pc = player.AddComponent<PlayerController>(); pc.cam = cam; pc.holdPoint = hold.transform;
            player.AddComponent<ToolController>();
        }
    }

    /// Modellerin köşe verisi okunabilsin (kir ızgarası ve çarpışma için gerekli).
    public class ReadableModels : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            var mi = (ModelImporter)assetImporter;
            if (!mi.isReadable) mi.isReadable = true;
        }
    }
}
