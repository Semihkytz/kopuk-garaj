using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace KopukGaraj.EditorTools
{
    /// Assets/KopukGaraj/Models altındaki araba modellerini (GLB, FBX, OBJ) oyuna uygun prefablara çevirir:
    /// ön tarafı +Z'ye döndürür, gerekirse ölçekler, tabanı zemine oturtur ve mesh'leri okunabilir kopyalar.
    public static class CarModelTool
    {
        const string ModelsDir = "Assets/KopukGaraj/Models";
        const string OutDir = "Assets/KopukGaraj/Resources/Cars";
        const string MeshDir = "Assets/KopukGaraj/Models/_Hazirlanan";

        /// Modelin ön tarafı +Z'ye bakmıyorsa buraya derece cinsinden ek dönüş yazılır.
        static readonly Dictionary<string, float> YawFix = new Dictionary<string, float>
        {
            { "CarConcept", 0f },
        };
        /// Modelden atılacak parça adları (sahne dekoru, zemin vb.)
        static readonly string[] Skip = { "ground", "floor", "plane", "backdrop", "ball", "sphere", "turntable", "zemin" };

        [MenuItem("Köpük Garaj/Araba Modellerini Hazırla", priority = 10)]
        public static void MakeMenu() { int n = MakeCarPrefabs(); EditorUtility.DisplayDialog("Köpük Garaj", $"{n} araba modeli hazırlandı ve Resources/Cars klasörüne eklendi.", "Tamam"); }

        public static void MakeBatch() { try { MakeCarPrefabs(); EditorApplication.Exit(0); } catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); } }

        public static void DumpBatch()
        {
            var sb = new StringBuilder();
            foreach (var path in FindModels())
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                sb.AppendLine($"== {path} : {(go ? "OK" : "YUKLENEMEDI")}");
                if (!go) continue;
                var inst = (GameObject)Object.Instantiate(go);
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                {
                    var r = t.GetComponent<Renderer>(); var mf = t.GetComponent<MeshFilter>();
                    string depth = new string(' ', Depth(t, inst.transform) * 2);
                    sb.Append($"{depth}{t.name}");
                    if (r) sb.Append($"  [b={r.bounds.center:F2} s={r.bounds.size:F2} mats={string.Join(",", System.Array.ConvertAll(r.sharedMaterials, m => m ? m.name + "/" + (m.shader ? m.shader.name : "?") : "null"))}]");
                    if (mf && mf.sharedMesh) sb.Append($" tris={mf.sharedMesh.triangles.Length / 3} readable={mf.sharedMesh.isReadable}");
                    sb.AppendLine();
                }
                var b = Bounds(inst); sb.AppendLine($"TOPLAM: center={b.center:F2} size={b.size:F2}");
                Object.DestroyImmediate(inst);
            }
            File.WriteAllText("Logs/model-dump.txt", sb.ToString());
            EditorApplication.Exit(0);
        }

        static int Depth(Transform t, Transform root) { int d = 0; while (t && t != root) { d++; t = t.parent; } return d; }

        /// KG_PARCA ortam değişkenindeki prefabı, ön camın çevresindeki parçaları birer birer gizleyerek çeker (Logs/parca-testi).
        public static void PartTestBatch()
        {
            try
            {
                string name = System.Environment.GetEnvironmentVariable("KG_PARCA") ?? "Ace11";
                string outDir = "Logs/parca-testi"; Directory.CreateDirectory(outDir);
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
                var lgo = new GameObject("Isik"); var l = lgo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; lgo.transform.rotation = Quaternion.Euler(45, -35, 0);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
                var cgo = new GameObject("Kamera"); var cam = cgo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.22f, 0.25f); cam.fieldOfView = 22;
                var rt = new RenderTexture(480, 300, 24); cam.targetTexture = rt;
                var tex = new Texture2D(480, 300, TextureFormat.RGB24, false);
                var go = (GameObject)Object.Instantiate(Resources.Load<GameObject>("Cars/" + name));
                var b = Bounds(go);
                cgo.transform.position = b.center + new Vector3(0.6f, 0.45f, 1f).normalized * 7f; cgo.transform.LookAt(b.center + Vector3.up * 0.3f);
                var rs = go.GetComponentsInChildren<Renderer>();
                for (int i = -1; i < rs.Length; i++)
                {
                    if (i >= 0) { var c = rs[i].bounds.center - b.center; if (c.y < 0.1f || c.z < -0.6f) continue; rs[i].enabled = false; }
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 480, 300), 0, 0); tex.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes($"{outDir}/{name}_{(i < 0 ? "tam" : rs[i].name)}.png", tex.EncodeToPNG());
                    if (i >= 0) rs[i].enabled = true;
                }
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// Resources/Cars içindeki her prefabın önden ve yandan görüntüsünü Logs/araba-onizleme klasörüne yazar.
        public static void PreviewBatch()
        {
            try
            {
                string outDir = "Logs/araba-onizleme"; Directory.CreateDirectory(outDir);
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
                var lgo = new GameObject("Isik"); var l = lgo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; lgo.transform.rotation = Quaternion.Euler(45, -35, 0);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 3;
                var cgo = new GameObject("Kamera"); var cam = cgo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.2f, 0.22f, 0.25f); cam.fieldOfView = 32;
                var rt = new RenderTexture(640, 400, 24); cam.targetTexture = rt;
                var tex = new Texture2D(640, 400, TextureFormat.RGB24, false);
                var log = new StringBuilder();
                foreach (var pf in Resources.LoadAll<GameObject>("Cars"))
                {
                    var go = (GameObject)Object.Instantiate(pf);
                    var b = Bounds(go);
                    log.AppendLine($"{pf.name}: boyut {b.size:F2} merkez {b.center:F2} alt {b.min.y:F3}");
                    int k = 0;
                    foreach (var dir in new[] { new Vector3(0.75f, 0.35f, 1f), new Vector3(1f, 0.15f, 0f) })
                    {
                        cgo.transform.position = b.center + dir.normalized * 9.5f;
                        cgo.transform.LookAt(b.center);
                        cam.Render();
                        RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 640, 400), 0, 0); tex.Apply(); RenderTexture.active = null;
                        File.WriteAllBytes($"{outDir}/{pf.name}_{(k++ == 0 ? "on" : "yan")}.png", tex.EncodeToPNG());
                    }
                    Object.DestroyImmediate(go);
                }
                File.WriteAllText($"{outDir}/boyutlar.txt", log.ToString());
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        static IEnumerable<string> FindModels()
        {
            if (!Directory.Exists(ModelsDir)) yield break;
            foreach (var f in Directory.GetFiles(ModelsDir, "*.*", SearchOption.AllDirectories))
            {
                if (f.Replace('\\', '/').Contains("/Insanlar/")) continue;   // insan modelleri InsanTool ile hazırlanır
                string e = Path.GetExtension(f).ToLowerInvariant();
                if (e == ".glb" || e == ".gltf" || e == ".fbx" || e == ".obj") yield return f.Replace('\\', '/');
            }
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        public static int MakeCarPrefabs()
        {
            Directory.CreateDirectory(OutDir); Directory.CreateDirectory(MeshDir);
            int count = 0;
            foreach (var path in FindModels())
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!src) { Debug.LogWarning("Model yüklenemedi: " + path); continue; }
                string name = Path.GetFileNameWithoutExtension(path);
                var model = (GameObject)Object.Instantiate(src);
                model.name = "Model";
                // dekor parçalarını at
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                {
                    if (!t || t == model.transform) continue;
                    string n = t.name.ToLowerInvariant();
                    foreach (var s in Skip) if (n.Contains(s)) { Object.DestroyImmediate(t.gameObject); break; }
                }
                // köşeleri araçtan metrelerce uzağa taşan rozet/çıkartma parçalarını at (boyutu ve kir ızgarasını bozuyor)
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    string rn = r.name.ToLowerInvariant();
                    if ((rn.Contains("badge") || rn.Contains("decal")) && r.bounds.size.y > 1.2f) { Debug.Log("Başıboş parça atıldı: " + r.name); Object.DestroyImmediate(r.gameObject); }
                }
                foreach (var c in model.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c.gameObject);
                foreach (var l in model.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l.gameObject);

                // direksiyonu kırık ön tekerleri arka tekerlerin açısına getir
                var all = model.GetComponentsInChildren<Transform>(true);
                foreach (var t in all)
                {
                    string n = t.name.ToLowerInvariant();
                    if (!n.StartsWith("wheelfront") || n.Length > "wheelfront".Length + 1) continue;
                    string side = n.Substring("wheelfront".Length);
                    foreach (var r in all) if (r.name.ToLowerInvariant() == "wheelrear" + side) t.localRotation = r.localRotation;
                }

                var root = new GameObject(name);
                model.transform.SetParent(root.transform, false);
                var b = Bounds(model);
                float yaw = YawFix.TryGetValue(name, out var y) ? y : (b.size.x > b.size.z ? 90f : 0f);
                model.transform.localRotation = Quaternion.Euler(0, yaw, 0) * model.transform.localRotation;
                b = Bounds(model);
                // ön far arkada kaldıysa aracı 180° çevir
                if (!YawFix.ContainsKey(name))
                {
                    float front = 0; int n = 0;
                    foreach (var r in model.GetComponentsInChildren<Renderer>())
                    {
                        string rn = r.name.ToLowerInvariant();
                        if (rn.Contains("headlight") || rn.Contains("bumper_front") || rn.Contains("numberplates_front")) { front += r.bounds.center.z - b.center.z; n++; }
                        else if (rn.Contains("taillight") || rn.Contains("brakelight") || rn.Contains("bumper_rear") || rn.Contains("numberplates_rear")) { front -= r.bounds.center.z - b.center.z; n++; }
                    }
                    if (n > 0 && front < 0) { yaw += 180f; model.transform.localRotation = Quaternion.Euler(0, 180f, 0) * model.transform.localRotation; b = Bounds(model); }
                }
                float len = Mathf.Max(b.size.x, b.size.z);
                if (len < 2.5f || len > 7f) { float k = 4.5f / len; model.transform.localScale *= k; b = Bounds(model); }
                model.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);

                // okunabilir mesh kopyaları (kir ızgarası ve çarpışma için)
                string meshAsset = $"{MeshDir}/{name}_meshes.asset";
                AssetDatabase.DeleteAsset(meshAsset);
                Object container = null;
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh) continue;
                    var copy = Object.Instantiate(mf.sharedMesh); copy.name = mf.sharedMesh.name;
                    if (container == null) { AssetDatabase.CreateAsset(copy, meshAsset); container = copy; }
                    else AssetDatabase.AddObjectToAsset(copy, container);
                    mf.sharedMesh = copy;
                }
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!smr.sharedMesh) continue;
                    var copy = Object.Instantiate(smr.sharedMesh); copy.name = smr.sharedMesh.name;
                    if (container == null) { AssetDatabase.CreateAsset(copy, meshAsset); container = copy; }
                    else AssetDatabase.AddObjectToAsset(copy, container);
                    smr.sharedMesh = copy;
                }
                string outPath = $"{OutDir}/{name}.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, outPath);
                Object.DestroyImmediate(root);
                Debug.Log($"Köpük Garaj: araba hazır → {outPath} (boyut {b.size:F2}, dönüş {yaw})");
                count++;
            }
            AssetDatabase.SaveAssets();
            return count;
        }
    }
}
