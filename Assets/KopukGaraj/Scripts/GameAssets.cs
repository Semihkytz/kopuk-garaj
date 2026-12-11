using UnityEngine;

namespace KopukGaraj
{
    /// Sahne kurucunun oluşturduğu malzemeler. Derlenmiş oyunda shader'ların pakete girmesi için
    /// tüm malzemeler buradan referanslanır.
    [DefaultExecutionOrder(-300)]
    public class GameAssets : MonoBehaviour
    {
        public static GameAssets I;

        [Header("Yıkama")]
        public Material washOverlay;
        public Material waterParticle;
        public Material foamParticle;
        public Material mistParticle;

        [Header("Yedek araç (model yoksa)")]
        public Material carPaint;
        public Material carGlass;
        public Material carTrim;
        public Material carChrome;
        public Material carRubber;
        public Material carRim;
        public Material carHeadlamp;
        public Material carTaillamp;
        public Material carPlate;
        public Material carDisc;

        [Header("Eşyalar")]
        public Material cardboard;
        public Material toolYellow;
        public Material toolDark;
        public Material toolMetal;
        public Material mitt;
        public Material towel;
        public Material waxPad;
        public Material bottle;
        public Material contactShadow;
        public Font font;

        void Awake() { I = this; }
    }
}
