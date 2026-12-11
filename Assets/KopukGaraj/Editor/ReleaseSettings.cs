using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace KopukGaraj.EditorTools
{
    /// Yayın ayarları: oyun adı, sürüm ve pencere davranışı. Her derlemeden önce uygulanır.
    /// Simge Unity ayarlarından değil, derleme sonrası ExeIconPatcher ile exe'ye yazılır
    /// (Unity'nin kendi simge yazma adımı bu makinede derlemeyi çökertiyor).
    public static class ReleaseSettings
    {
        public const string Version = "1.0.0";

        [MenuItem("Köpük Garaj/Yayın Ayarlarını Uygula")]
        public static void Apply()
        {
            PlayerSettings.companyName = "KopukGaraj";
            PlayerSettings.productName = "Köpük Garaj";
            PlayerSettings.bundleVersion = Version;

            // pencere: açılışta ekranın kendi çözünürlüğünde tam ekran, pencere modunda boyutlandırılabilir
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            // tek kişilikte pencere arkaya alınınca oyun durur; ortak oyun açılınca Net arka planda çalışmayı açar
            PlayerSettings.runInBackground = false;
            PlayerSettings.visibleInBackground = true;
            // ortak oyunu tek bilgisayarda iki pencereyle denemek için ikinci kopya açılabilmeli
            PlayerSettings.forceSingleInstance = false;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.04f, 0.07f, 0.09f);

            // Unity simgesi boş kalır; gerçek simge derleme sonrası yazılır
            int n = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any).Length;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new Texture2D[0], IconKind.Any);
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, new Texture2D[n], IconKind.Any);
            AssetDatabase.SaveAssets();
            Debug.Log($"Yayın ayarları uygulandı: {PlayerSettings.productName} {PlayerSettings.bundleVersion}");
        }
    }
}
