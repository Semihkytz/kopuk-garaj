using UnityEngine;

namespace KopukGaraj
{
    /// Ortam sesleri: şehir uğultusu, floresan vızıltısı, kuşlar, uzaktan korna ve bina içindeki yankı.
    public class Ambience : MonoBehaviour
    {
        AudioSource city; AudioLowPassFilter cityLP; AudioReverbZone zone;
        readonly System.Collections.Generic.List<AudioSource> hums = new System.Collections.Generic.List<AudioSource>();
        float birdT = 4f, hornT = 25f;
        public float Inside { get; private set; }

        void Start()
        {
            city = AudioFx.Loop(gameObject, AudioFx.City, 0, 0);
            city.reverbZoneMix = 0;
            cityLP = city.gameObject.AddComponent<AudioLowPassFilter>(); cityLP.cutoffFrequency = 22000;
            foreach (float x in Layout.BayX)
            {
                var h = AudioFx.Loop3D(gameObject, AudioFx.Hum, 0.6f, 6f);
                h.transform.position = new Vector3(x, 4.2f, 0); h.volume = 0.05f;
                hums.Add(h);
            }
            var zgo = new GameObject("BinaYankisi"); zgo.transform.SetParent(transform, false);
            zone = zgo.AddComponent<AudioReverbZone>();
            zone.reverbPreset = AudioReverbPreset.User;
            zone.minDistance = 500; zone.maxDistance = 600;
            // fayans duvarlı, beton zeminli geniş oda: kısa ama parlak yankı
            zone.room = -10000; zone.roomHF = -350; zone.roomLF = 0;
            zone.decayTime = 1.6f; zone.decayHFRatio = 0.65f;
            zone.reflections = -250; zone.reflectionsDelay = 0.012f;
            zone.reverb = 100; zone.reverbDelay = 0.025f;
            zone.HFReference = 5000; zone.LFReference = 250; zone.diffusion = 90; zone.density = 100;
        }

        void Update()
        {
            var pc = PlayerController.I; var gm = GameManager.I;
            if (!pc || !gm) return;
            float dt = Time.deltaTime;
            Vector3 p = pc.transform.position;
            float edge = Mathf.Min(Layout.HalfX - Mathf.Abs(p.x), Layout.HalfZ - Mathf.Abs(p.z));
            Inside = Mathf.Clamp01((edge + 0.5f) / 2.5f);

            // yankı oyuncuyu izler, içeri girdikçe açılır
            zone.transform.position = p;
            zone.room = Inside < 0.01f ? -10000 : Mathf.Max(-10000, Mathf.RoundToInt(-900 + 2000 * Mathf.Log10(Inside)));

            // şehir: dışarıda açık, içeride duvarların arkasından boğuk
            bool night = gm.clock > 20 * 60 || gm.clock < 6.5f * 60;
            float amb = GameSettings.Ambient;
            float cityV = Mathf.Lerp(0.2f, 0.08f, Inside) * (night ? 0.6f : 1f) * (gm.Weather.rain ? 0.7f : 1f) * amb;
            foreach (var h in hums) if (h) h.volume = 0.05f * amb;
            city.volume = Mathf.MoveTowards(city.volume, cityV, dt * 0.3f);
            cityLP.cutoffFrequency = Mathf.Lerp(22000f, 700f, Inside);

            // kuşlar: güneşli ya da bulutlu gündüz
            birdT -= dt;
            if (birdT <= 0)
            {
                birdT = Random.Range(3f, 10f);
                if (!gm.Weather.rain && !night)
                {
                    Vector2 r = Random.insideUnitCircle.normalized * Random.Range(12f, 28f);
                    AudioFx.PlayAt(AudioFx.Chirp(Random.Range(0, 6)), p + new Vector3(r.x, Random.Range(5f, 9f), r.y), 0.3f * (1f - Inside * 0.6f) * amb, Random.Range(0.9f, 1.15f), 4f, 60f);
                }
            }
            // sokaktan geçen araçların arada bir kornası
            hornT -= dt;
            if (hornT <= 0)
            {
                hornT = Random.Range(35f, 90f);
                if (gm.traffic.Count > 0) { var t = gm.traffic[Random.Range(0, gm.traffic.Count)]; if (t) AudioFx.PlayHornAt(t.transform.position + Vector3.up); }
            }
            // dışarıda yağmurda yukarı bakınca ekrana damla düşer
            if (gm.Weather.rain && gm.started && Inside < 0.5f && pc.cam.transform.forward.y > 0.2f) ScreenDrops.Add(dt * 6f * pc.cam.transform.forward.y);
        }
    }
}
