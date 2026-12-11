using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    /// Dünyadaki TextMesh yazılarına derinliğe bakan malzemeyi verir; yazılar duvarların arkasından görünmez.
    public static class Text3DMaterials
    {
        static readonly Dictionary<Font, Material> mats = new Dictionary<Font, Material>();
        static bool hooked;

        public static Material For(Font font)
        {
            if (!font) return null;
            if (mats.TryGetValue(font, out var m) && m) return m;
            var sh = Shader.Find("KopukGaraj/Text3D");
            if (!sh) return font.material;
            m = new Material(sh) { name = "Yazi3B_" + font.name, mainTexture = font.material.mainTexture };
            mats[font] = m;
            if (!hooked)
            {
                hooked = true;
                // dinamik yazı tipi dokusu yeni harf eklenince yeniden kurulur: malzemeyi güncel tut
                Font.textureRebuilt += f => { if (mats.TryGetValue(f, out var mm) && mm) mm.mainTexture = f.material.mainTexture; };
            }
            return m;
        }

        /// Sahnedeki bütün TextMesh yazılarını düzeltir
        public static void FixScene()
        {
            foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
            {
                var r = tm.GetComponent<MeshRenderer>();
                var m = For(tm.font);
                if (r && m) r.sharedMaterial = m;
            }
        }
    }
}
