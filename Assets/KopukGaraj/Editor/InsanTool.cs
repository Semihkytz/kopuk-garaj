using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace KopukGaraj.EditorTools
{
    /// Models/Insanlar klasöründeki Mixamo karakterlerini oyuna hazırlar: Humanoid iskelet, 1K dokular,
    /// URP malzemeleri, ortak animasyon denetleyicisi ve Resources/Insanlar prefabları.
    public static class InsanTool
    {
        const string Dir = "Assets/KopukGaraj/Models/Insanlar";
        const string AnimDir = Dir + "/Animasyon";
        const string TexRoot = Dir + "/Doku";
        const string MatRoot = Dir + "/Malzeme";
        const string OutDir = "Assets/KopukGaraj/Resources/Insanlar";
        const string ControllerPath = OutDir + "/Insan.controller";
        /// Denetleyicideki durumlar (animasyon dosya adlarıyla aynı)
        public static readonly string[] States = { "Bekle", "Yuru", "Mesaj", "Puskurt", "Otur" };
        const string AnimSource = "Kate";

        [MenuItem("Köpük Garaj/İnsan Modellerini Hazırla", priority = 11)]
        public static void Menu() { int n = Make(); EditorUtility.DisplayDialog("Köpük Garaj", $"{n} insan modeli hazırlandı ve Resources/Insanlar klasörüne eklendi.", "Tamam"); }

        public static void MakeBatch() { try { Make(); EditorApplication.Exit(0); } catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); } }

        static string[] Files(string dir) => Directory.Exists(dir) ? Directory.GetFiles(dir, "*.fbx", SearchOption.TopDirectoryOnly).Select(f => f.Replace('\\', '/')).OrderBy(f => f).ToArray() : new string[0];

        static string HipsName(GameObject go)
        {
            if (!go) return null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("Hips")) return t.name;
            return null;
        }

        public static int Make()
        {
            foreach (var d in new[] { OutDir, TexRoot, MatRoot }) Directory.CreateDirectory(d);
            var log = new StringBuilder();
            var avatars = new Dictionary<string, Avatar>();
            var hips = new Dictionary<string, string>();

            // ---------- karakterler ----------
            foreach (var path in Files(Dir))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                bool dirty = false;
                if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; dirty = true; }
                if (mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; dirty = true; }
                if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
                if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; dirty = true; }
                if (mi.importBlendShapes) { mi.importBlendShapes = false; dirty = true; }
                if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription) { mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; dirty = true; }
                if (mi.materialSearch != ModelImporterMaterialSearch.Everywhere) { mi.materialSearch = ModelImporterMaterialSearch.Everywhere; dirty = true; }
                if (mi.meshCompression != ModelImporterMeshCompression.Medium) { mi.meshCompression = ModelImporterMeshCompression.Medium; dirty = true; }
                if (dirty) mi.SaveAndReimport();

                // gömülü dokuları dışarı al (boyutlarını küçültebilmek için)
                string td = $"{TexRoot}/{name}";
                if (!Directory.Exists(td) || Directory.GetFiles(td).Length == 0)
                {
                    Directory.CreateDirectory(td);
                    bool ok = mi.ExtractTextures(td);
                    AssetDatabase.Refresh();
                    log.AppendLine($"{name}: dokular çıkarıldı ({ok})");
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
                foreach (var tp in Directory.GetFiles(td).Where(f => !f.EndsWith(".meta"))) FixTexture(tp.Replace('\\', '/'));

                var av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                avatars[name] = av;
                hips[name] = HipsName(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                log.AppendLine($"{name}: avatar={(av ? av.name : "YOK")} gecerli={(av && av.isValid)} insan={(av && av.isHuman)} kalca={hips[name]}");
            }
            if (avatars.Count == 0) { Debug.LogWarning("İnsan modeli bulunamadı: " + Dir); return 0; }

            // ---------- animasyonlar ----------
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var path in Files(AnimDir))
            {
                string clipName = Path.GetFileNameWithoutExtension(path);
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                string h = HipsName(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                // animasyonlar Mixamo'da Kate üzerinde indirildi: iskeleti birebir aynı olduğu için önce o denenir
                string srcName = hips.Keys.OrderBy(k => k == AnimSource ? 0 : 1).FirstOrDefault(k => hips[k] == h && avatars[k] && avatars[k].isValid) ?? avatars.First(kv => kv.Value && kv.Value.isValid).Key;
                var src = avatars[srcName];
                bool dirty = false;
                if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; dirty = true; }
                if (mi.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || mi.sourceAvatar != src) { mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; mi.sourceAvatar = src; dirty = true; }
                if (!mi.importAnimation) { mi.importAnimation = true; dirty = true; }
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (dirty) mi.SaveAndReimport();
                var defs = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
                if (defs.Length == 0) { log.AppendLine($"{clipName}: KLIP YOK"); continue; }
                var c = defs[0];
                bool want = c.name != clipName || !c.loopTime || !c.lockRootRotation || !c.lockRootHeightY || !c.lockRootPositionXZ || !c.keepOriginalPositionY || !c.keepOriginalOrientation || !c.keepOriginalPositionXZ;
                if (want)
                {
                    c.name = clipName; c.loopTime = true; c.loopPose = clipName != "Mesaj";
                    c.lockRootRotation = true; c.keepOriginalOrientation = true;
                    c.lockRootHeightY = true; c.keepOriginalPositionY = true;
                    c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
                    mi.clipAnimations = new[] { c };
                    mi.SaveAndReimport();
                }
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(x => !x.name.StartsWith("__preview__"));
                clips[clipName] = clip;
                log.AppendLine($"{clipName}: kaynak={srcName} kalca={h} klip={(clip ? $"{clip.name} {clip.length:F2}s insan={clip.humanMotion}" : "YOK")}");
            }

            // ---------- denetleyici ----------
            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var layers = ctrl.layers; layers[0].iKPass = true; ctrl.layers = layers;
            var sm = ctrl.layers[0].stateMachine;
            foreach (var s in States)
            {
                if (!clips.TryGetValue(s, out var clip) || !clip) { log.AppendLine($"Durum atlandı: {s}"); continue; }
                var st = sm.AddState(s); st.motion = clip; st.writeDefaultValues = true;
                if (s == "Bekle") sm.defaultState = st;
            }
            // üst gövde katmanı: çırak yürürken de lansı iki eliyle tutsun (ağırlığı betikten açılır)
            if (clips.TryGetValue("Puskurt", out var pc) && pc)
            {
                string maskPath = OutDir + "/UstGovde.mask";
                AssetDatabase.DeleteAsset(maskPath);
                var mask = new AvatarMask();
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
                foreach (var part in new[] { AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers })
                    mask.SetHumanoidBodyPartActive(part, true);
                AssetDatabase.CreateAsset(mask, maskPath);
                ctrl.AddLayer("UstGovde");
                var ls = ctrl.layers;
                ls[1].avatarMask = mask; ls[1].defaultWeight = 0f; ls[1].blendingMode = AnimatorLayerBlendingMode.Override;
                ctrl.layers = ls;
                var ust = ctrl.layers[1].stateMachine.AddState("Puskurt"); ust.motion = pc; ust.writeDefaultValues = true;
                ctrl.layers[1].stateMachine.defaultState = ust;
            }

            // ---------- prefablar ----------
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            int count = 0;
            foreach (var path in Files(Dir))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                var av = avatars[name];
                if (!av || !av.isValid) { log.AppendLine($"{name}: geçersiz avatar, atlandı"); continue; }
                var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                go.name = name;
                var an = go.GetComponent<Animator>(); if (!an) an = go.AddComponent<Animator>();
                an.avatar = av; an.runtimeAnimatorController = ctrl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                string md = $"{MatRoot}/{name}";
                if (AssetDatabase.IsValidFolder(md)) AssetDatabase.DeleteAsset(md);
                Directory.CreateDirectory(md); AssetDatabase.Refresh();
                var map = new Dictionary<Material, Material>();
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i]; if (!m) continue;
                        if (!map.TryGetValue(m, out var nm))
                        {
                            nm = Convert(m, lit, log, name);
                            string safe = string.Concat(m.name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) || ch == ':' ? '_' : ch));
                            AssetDatabase.CreateAsset(nm, AssetDatabase.GenerateUniqueAssetPath($"{md}/{safe}.mat"));
                            map[m] = nm;
                        }
                        mats[i] = nm;
                    }
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    if (r is SkinnedMeshRenderer smr) { smr.updateWhenOffscreen = false; smr.skinnedMotionVectors = false; }
                }
                // boy: baş kemiği yüksekliğine göre (Remy farklı birimle dışa aktarılmış, iki kat büyük geliyor)
                var head = an.GetBoneTransform(HumanBodyBones.Head);
                float headY = head ? head.position.y - go.transform.position.y : 1.55f;
                if (headY > 1.8f || headY < 1.3f) { go.transform.localScale *= 1.57f / headY; log.AppendLine($"{name}: ölçek {1.57f / headY:F3} (baş {headY:F2} m)"); }
                var rs = go.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                foreach (var r in rs) log.AppendLine($"   parça {r.name} [{string.Join(",", r.sharedMaterials.Select(x => x ? x.name : "null"))}] {(r is SkinnedMeshRenderer sk && sk.sharedMesh ? sk.sharedMesh.vertexCount + " köşe" : "")}");
                log.AppendLine($"{name}: boy {b.size.y:F2} m, alt {b.min.y:F2}, {rs.Length} parça, {map.Count} malzeme");
                PrefabUtility.SaveAsPrefabAsset(go, $"{OutDir}/{name}.prefab");
                Object.DestroyImmediate(go);
                count++;
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/insan-hazirlik.txt", log.ToString());
            Debug.Log("Köpük Garaj insanlar:\n" + log);
            return count;
        }

        static void FixTexture(string p)
        {
            var ti = AssetImporter.GetAtPath(p) as TextureImporter; if (!ti) return;
            string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
            bool normal = n.Contains("normal");
            int max = n.Contains("diffuse") || n.Contains("basecolor") || normal ? 1024 : 512;
            bool dirty = false;
            if (ti.maxTextureSize != max) { ti.maxTextureSize = max; dirty = true; }
            if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.Compressed) { ti.textureCompression = TextureImporterCompression.Compressed; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }

        /// Mixamo doku adı: "Ch21_body" → Ch21_1001, "Ch21_hair" → Ch21_1002; "Hairmat" → Remy_Hair. Kirpik gövde dokusundadır.
        static string TexPrefix(string who, string mat)
        {
            string td = $"{TexRoot}/{who}";
            if (!Directory.Exists(td)) return null;
            var files = Directory.GetFiles(td, "*.png").Select(Path.GetFileNameWithoutExtension).ToArray();
            var mm = System.Text.RegularExpressions.Regex.Match(mat, @"^(Ch\d+)_(\w+)$");
            if (mm.Success)
            {
                string ch = mm.Groups[1].Value, part = mm.Groups[2].Value.ToLowerInvariant();
                string p = $"{ch}_{(part == "hair" ? "1002" : "1001")}";
                if (!files.Any(f => f.StartsWith(p + "_Diffuse"))) p = $"{ch}_1001";
                return files.Any(f => f.StartsWith(p + "_Diffuse")) ? p : null;
            }
            string partName = System.Text.RegularExpressions.Regex.Replace(mat, "mat$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (partName.ToLowerInvariant().Contains("lash")) partName = "Body";
            string pre = $"{who}_{partName}";
            return files.FirstOrDefault(f => f.Equals(pre + "_Diffuse", System.StringComparison.OrdinalIgnoreCase)) != null ? files.First(f => f.Equals(pre + "_Diffuse", System.StringComparison.OrdinalIgnoreCase)).Replace("_Diffuse", "") : null;
        }

        /// Ayrı saydamlık dokusu varsa (Remy'nin saçı) renk dokusunun alfa kanalına yazar.
        static Texture2D BaseWithAlpha(string who, string prefix)
        {
            string td = $"{TexRoot}/{who}";
            string diff = $"{td}/{prefix}_Diffuse.png", op = $"{td}/{prefix}_Opacity.png", outp = $"{td}/{prefix}_DiffuseA.png";
            if (!File.Exists(op)) return AssetDatabase.LoadAssetAtPath<Texture2D>(diff);
            if (!File.Exists(outp))
            {
                var a = new Texture2D(2, 2); a.LoadImage(File.ReadAllBytes(diff));
                var o = new Texture2D(2, 2); o.LoadImage(File.ReadAllBytes(op));
                var px = a.GetPixels32();
                for (int y = 0; y < a.height; y++)
                    for (int x = 0; x < a.width; x++)
                    {
                        var c = o.GetPixelBilinear((x + 0.5f) / a.width, (y + 0.5f) / a.height);
                        px[y * a.width + x].a = (byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255);
                    }
                var r = new Texture2D(a.width, a.height, TextureFormat.RGBA32, false); r.SetPixels32(px); r.Apply();
                File.WriteAllBytes(outp, r.EncodeToPNG());
                Object.DestroyImmediate(a); Object.DestroyImmediate(o); Object.DestroyImmediate(r);
                AssetDatabase.ImportAsset(outp);
                var ti = (TextureImporter)AssetImporter.GetAtPath(outp);
                ti.alphaIsTransparency = true; ti.maxTextureSize = 1024; ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outp);
        }

        /// İçe aktarılan malzemeyi temiz bir URP Lit malzemesine çevirir. Saç ve kirpik kesik saydam (alpha clip) olur.
        static Material Convert(Material m, Shader lit, StringBuilder log, string who)
        {
            Texture baseTex = null, bump = null;
            Color col = Color.white;
            foreach (var p in m.GetTexturePropertyNames())
            {
                var t = m.GetTexture(p); if (!t) continue;
                string pl = p.ToLowerInvariant();
                if (pl == "_basemap" || pl == "_maintex") baseTex = t;
                else if (pl == "_bumpmap" || pl.Contains("normal")) bump = t;
            }
            // FBX malzemesi dokuyu bulamadıysa Mixamo'nun adlandırmasından eşle
            string prefix = TexPrefix(who, m.name);
            if (!baseTex && prefix != null) baseTex = BaseWithAlpha(who, prefix);
            if (!bump && prefix != null) bump = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/{who}/{prefix}_Normal.png");
            if (m.HasProperty("_BaseColor")) col = m.GetColor("_BaseColor"); else if (m.HasProperty("_Color")) col = m.GetColor("_Color");
            bool wasTransparent = m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f;
            string n = m.name.ToLowerInvariant();
            bool cut = n.Contains("hair") || n.Contains("lash") || n.Contains("brow") || n.Contains("beard") || n.Contains("sac");
            log.AppendLine($"   malzeme {m.name} saydam={wasTransparent} kesik={cut} doku={(baseTex ? baseTex.name : "YOK")} normal={(bump ? bump.name : "yok")}");

            var nm = new Material(lit) { name = m.name };
            col.a = 1;
            nm.SetColor("_BaseColor", baseTex ? Color.white : col);
            if (baseTex) nm.SetTexture("_BaseMap", baseTex);
            if (bump) { nm.SetTexture("_BumpMap", bump); nm.SetFloat("_BumpScale", 1f); nm.EnableKeyword("_NORMALMAP"); }
            nm.SetFloat("_Metallic", 0f);
            nm.SetFloat("_Smoothness", n.Contains("eye") && !n.Contains("lash") && !n.Contains("brow") ? 0.8f : cut ? 0.35f : 0.22f);
            if (cut)
            {
                nm.SetFloat("_AlphaClip", 1f); nm.SetFloat("_Cutoff", 0.4f); nm.EnableKeyword("_ALPHATEST_ON");
                nm.SetFloat("_Cull", 0f); nm.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            return nm;
        }

        /// Hata ayıklama: KG_INSAN karakterini düz ışıkta, dokusuz ve normal haritasız malzemelerle yan yana çizer.
        public static void MatDebugBatch()
        {
            try
            {
                string who = System.Environment.GetEnvironmentVariable("KG_INSAN") ?? "Brian";
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
                var lgo = new GameObject("Isik"); var l = lgo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.5f; lgo.transform.rotation = Quaternion.Euler(40, 160, 0);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.5f, 0.52f, 0.56f);
                var cgo = new GameObject("Kamera"); var cam = cgo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.22f, 0.24f, 0.27f); cam.fieldOfView = 30;
                cgo.transform.position = new Vector3(1.1f, 1.1f, 5.5f); cgo.transform.LookAt(new Vector3(1.1f, 0.95f, 0));
                var rt = new RenderTexture(900, 500, 24); cam.targetTexture = rt;
                var pf = Resources.Load<GameObject>("Insanlar/" + who);
                var log = new StringBuilder();
                for (int i = 0; i < 3; i++)
                {
                    var go = (GameObject)Object.Instantiate(pf); go.transform.position = new Vector3(i * 1.1f, 0, 0);
                    foreach (var r in go.GetComponentsInChildren<Renderer>())
                    {
                        var ms = r.sharedMaterials;
                        for (int k = 0; k < ms.Length; k++)
                        {
                            var m = new Material(ms[k]);
                            if (i >= 1) { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
                            if (i == 2) m.SetTexture("_BaseMap", null);
                            ms[k] = m;
                        }
                        r.sharedMaterials = ms;
                        if (i == 0 && r is SkinnedMeshRenderer sk && sk.sharedMesh)
                        {
                            var mesh = sk.sharedMesh; var n = mesh.normals; var uv = mesh.uv;
                            log.AppendLine($"{r.name}: normal {n.Length} uv {uv.Length} tangent {mesh.tangents.Length} ilkNormal {(n.Length > 0 ? n[0] : Vector3.zero)} ilkUV {(uv.Length > 0 ? uv[0] : Vector2.zero)} alt-mesh {mesh.subMeshCount}");
                        }
                    }
                }
                var bt = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexRoot}/{who}/" + (who == "Brian" ? "Ch01_1001_Diffuse.png" : "Ch21_1001_Diffuse.png"));
                if (bt) log.AppendLine($"doku {bt.name} {bt.width}x{bt.height} {bt.format} mip {bt.mipmapCount}");
                cam.Render();
                var tex = new Texture2D(900, 500, TextureFormat.RGB24, false);
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 900, 500), 0, 0); tex.Apply(); RenderTexture.active = null;
                Directory.CreateDirectory("Logs/insan-onizleme");
                File.WriteAllBytes($"Logs/insan-onizleme/malzeme_{who}.png", tex.EncodeToPNG());
                File.WriteAllText($"Logs/insan-onizleme/malzeme_{who}.txt", log.ToString());
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// Her karakteri her animasyonun ortasında çizer: Logs/insan-onizleme/<ad>.png
        public static void PreviewBatch()
        {
            try
            {
                string outDir = "Logs/insan-onizleme"; Directory.CreateDirectory(outDir);
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
                var lgo = new GameObject("Isik"); var l = lgo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.5f; lgo.transform.rotation = Quaternion.Euler(40, 150, 0);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.5f, 0.52f, 0.56f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 3;
                var bench = GameObject.CreatePrimitive(PrimitiveType.Cube); bench.transform.position = new Vector3(4 * 1.1f, 0.225f, -0.1f); bench.transform.localScale = new Vector3(0.6f, 0.45f, 0.45f);
                var cgo = new GameObject("Kamera"); var cam = cgo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.22f, 0.24f, 0.27f); cam.fieldOfView = 30;
                cgo.transform.position = new Vector3(2.2f, 1.3f, 7.2f); cgo.transform.LookAt(new Vector3(2.2f, 0.85f, 0));
                var rt = new RenderTexture(1280, 560, 24); cam.targetTexture = rt;
                var tex = new Texture2D(1280, 560, TextureFormat.RGB24, false);
                var graphs = new List<PlayableGraph>();
                var log = new StringBuilder();
                foreach (var pf in Resources.LoadAll<GameObject>("Insanlar"))
                {
                    var made = new List<GameObject>();
                    for (int i = 0; i < States.Length; i++)
                    {
                        var go = (GameObject)Object.Instantiate(pf);
                        go.transform.position = new Vector3(i * 1.1f, 0, 0);
                        go.transform.rotation = Quaternion.Euler(0, States[i] == "Otur" ? 0 : 20, 0);
                        if (States[i] == "Otur") go.transform.position += new Vector3(0, 0, -0.1f);
                        made.Add(go);
                        var an = go.GetComponent<Animator>();
                        var clip = System.Array.Find(AnimationUtility.GetAnimationClips(go), c => c && c.name == States[i]);
                        if (!clip) { log.AppendLine($"{pf.name}: klip yok {States[i]}"); continue; }
                        if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
                        if (i == 0) AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(go, clip, clip.length * 0.4f);
                        if (i == 0)
                        {
                            var rh = an.GetBoneTransform(HumanBodyBones.RightHand); var head = an.GetBoneTransform(HumanBodyBones.Head); var hipsT = an.GetBoneTransform(HumanBodyBones.Hips);
                            log.AppendLine($"{pf.name}: bas {(head ? head.position.y : -1):F2} kalca {(hipsT ? hipsT.position.y : -1):F2} sagEl {(rh ? rh.position : Vector3.zero)}");
                        }
                        if (States[i] == "Otur") { var hipsT = an.GetBoneTransform(HumanBodyBones.Hips); var foot = an.GetBoneTransform(HumanBodyBones.LeftFoot); log.AppendLine($"{pf.name} oturma: kalca {hipsT.position - go.transform.position:F2} ayak {foot.position - go.transform.position:F2}"); }
                        if (States[i] == "Puskurt")
                        {
                            var rh = an.GetBoneTransform(HumanBodyBones.RightHand); var lh = an.GetBoneTransform(HumanBodyBones.LeftHand);
                            log.AppendLine($"{pf.name} puskurt: sagEl {go.transform.InverseTransformPoint(rh.position):F2} solEl {go.transform.InverseTransformPoint(lh.position):F2}");
                        }
                    }
                    if (AnimationMode.InAnimationMode()) AnimationMode.EndSampling();
                    cam.Render(); cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 560), 0, 0); tex.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes($"{outDir}/{pf.name}.png", tex.EncodeToPNG());
                    if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                    foreach (var g in graphs) g.Destroy(); graphs.Clear();
                    foreach (var go in made) Object.DestroyImmediate(go);
                }
                File.WriteAllText($"{outDir}/bilgi.txt", log.ToString());
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
