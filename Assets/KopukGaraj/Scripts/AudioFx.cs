using System;
using System.Collections.Generic;
using UnityEngine;

namespace KopukGaraj
{
    /// Ses dosyası gerektirmeyen, kodla sentezlenen sesler.
    /// Döngüler dikişsiz (uçları çapraz geçişli), tek seferlik sesler birkaç farklı varyasyonla üretilir.
    public static class AudioFx
    {
        const int SR = 44100;
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        static readonly System.Random rng = new System.Random(1234);
        static float R() => (float)rng.NextDouble();
        static float RS() => (float)rng.NextDouble() * 2f - 1f;

        static AudioClip Get(string key, Func<float[]> make)
        {
            if (cache.TryGetValue(key, out var c) && c) return c;
            var d = make();
            c = AudioClip.Create(key, d.Length, 1, SR, false);
            c.SetData(d, 0);
            cache[key] = c;
            return c;
        }

        // ---------- DSP yardımcıları ----------
        static void LowPass(float[] d, float hz) { float a = 1f - Mathf.Exp(-2f * Mathf.PI * hz / SR), y = 0; for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] = y; } }
        static void HighPass(float[] d, float hz) { float a = 1f - Mathf.Exp(-2f * Mathf.PI * hz / SR), y = 0; for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] -= y; } }
        static void Band(float[] d, float lo, float hi) { HighPass(d, lo); HighPass(d, lo); LowPass(d, hi); LowPass(d, hi); }
        static float[] Normalize(float[] d, float peak)
        {
            float m = 1e-6f; foreach (var v in d) m = Mathf.Max(m, Mathf.Abs(v));
            for (int i = 0; i < d.Length; i++) d[i] *= peak / m;
            return d;
        }
        /// Sonu başına çapraz geçirerek dikişsiz döngü yapar.
        static float[] Loopify(float[] d, float fadeSec = 0.15f)
        {
            int f = (int)(fadeSec * SR), n = d.Length - f;
            var o = new float[n];
            for (int i = 0; i < n; i++) o[i] = d[i];
            for (int i = 0; i < f; i++) { float t = i / (float)f; o[i] = d[i] * t + d[n + i] * (1 - t); }
            return o;
        }
        static float[] WhiteN(float sec) { var d = new float[(int)(sec * SR)]; for (int i = 0; i < d.Length; i++) d[i] = RS(); return d; }
        static float[] PinkN(float sec)
        {
            var d = new float[(int)(sec * SR)]; float b0 = 0, b1 = 0, b2 = 0;
            for (int i = 0; i < d.Length; i++) { float w = RS(); b0 = 0.99765f * b0 + w * 0.099046f; b1 = 0.963f * b1 + w * 0.2965164f; b2 = 0.57f * b2 + w * 1.0526913f; d[i] = (b0 + b1 + b2 + w * 0.1848f) * 0.2f; }
            return d;
        }
        /// Kısa, sönümlenen sinüs (damla, metal tık, kabarcık)
        static void Ping(float[] d, int start, float hz, float decay, float amp, float sweep = 0)
        {
            int len = Mathf.Min(d.Length - start, (int)(SR * decay * 6));
            float ph = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float f = hz * (1 + sweep * t / (decay * 6));
                ph += 2 * Mathf.PI * f / SR;
                d[start + i] += Mathf.Sin(ph) * Mathf.Exp(-t / decay) * amp * Mathf.Min(1, i / 40f);
            }
        }
        static void Burst(float[] d, int start, float sec, float decay, float amp, float lp, float hp)
        {
            int len = Mathf.Min(d.Length - start, (int)(sec * SR));
            var b = new float[len]; for (int i = 0; i < len; i++) b[i] = RS() * Mathf.Exp(-i / (float)SR / decay);
            if (hp > 0) HighPass(b, hp); if (lp > 0) LowPass(b, lp);
            for (int i = 0; i < len; i++) d[start + i] += b[i] * amp;
        }

        // ---------- döngüler ----------
        public static AudioClip Noise => Get("Gurultu", () => WhiteN(2f));
        public static AudioClip Engine => Get("Motor", () =>
        {
            var d = new float[(int)(SR * 3.15f)];
            float ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SR; float f = 36f + Mathf.Sin(t * 2.3f) * 1.5f;
                ph += f / SR;
                float saw = 2f * (ph % 1f) - 1f;
                d[i] = saw * 0.5f + Mathf.Sin(ph * 2 * Mathf.PI * 2) * 0.3f + RS() * 0.15f;
            }
            LowPass(d, 400); return Loopify(Normalize(d, 0.7f));
        });
        /// Basınçlı yıkama makinesinin pompası: elektrik motoru uğultusu + piston darbeleri
        public static AudioClip Pump => Get("Pompa", () =>
        {
            var d = new float[(int)(SR * 3.15f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SR;
                d[i] = Mathf.Sin(2 * Mathf.PI * 49f * t) * 0.35f + Mathf.Sin(2 * Mathf.PI * 98f * t) * 0.2f + Mathf.Sin(2 * Mathf.PI * 147f * t) * 0.08f;
            }
            for (float t = 0; t < 3.15f; t += 1f / 72f) Ping(d, (int)(t * SR), 170f + R() * 20f, 0.006f, 0.5f + R() * 0.15f);
            var mech = WhiteN(3.15f); LowPass(mech, 900);
            for (int i = 0; i < d.Length; i++) { float t = i / (float)SR; d[i] += mech[i] * 0.25f * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * 72f * t)); }
            return Loopify(Normalize(d, 0.8f));
        });
        public static AudioClip Motor => Pump;
        /// Lanstan çıkan su jetinin tıslaması
        public static AudioClip Spray => Get("Jet", () =>
        {
            var d = WhiteN(3.2f); Band(d, 1700, 9500);
            float m = 1; for (int i = 0; i < d.Length; i++) { if (i % 1100 == 0) m = 0.85f + R() * 0.3f; d[i] *= m; }
            return Loopify(Normalize(d, 0.8f));
        });
        /// Suyun boyaya çarpıp sıçraması: yoğun damla çıtırtısı
        public static AudioClip Splatter => Get("Sicrama", () =>
        {
            var d = WhiteN(3.2f); Band(d, 700, 5000);
            for (int i = 0; i < d.Length; i++) d[i] *= 0.35f;
            for (int k = 0; k < 3.2f * 700; k++) Ping(d, (int)(R() * (d.Length - 2000)), 1800 + R() * 4200, 0.0018f + R() * 0.002f, 0.15f + R() * 0.25f);
            return Loopify(Normalize(d, 0.8f));
        });
        /// Köpük lansı: yumuşak tıslama + kabarcık patlamaları
        public static AudioClip Foam => Get("Kopuk", () =>
        {
            var d = WhiteN(3.2f); Band(d, 150, 1400);
            for (int k = 0; k < 3.2f * 55; k++) Ping(d, (int)(R() * (d.Length - 3000)), 350 + R() * 800, 0.012f + R() * 0.01f, 0.25f + R() * 0.3f, 0.8f);
            return Loopify(Normalize(d, 0.7f));
        });
        /// Islak eldiven / havlu sürtünmesi
        public static AudioClip Rub => Get("Ovma", () =>
        {
            var d = WhiteN(3.2f); Band(d, 250, 2200);
            for (int i = 0; i < d.Length; i++) { float t = i / (float)SR; d[i] *= 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(2 * Mathf.PI * 2.6f * t)); }
            for (int k = 0; k < 6; k++) Ping(d, (int)(R() * (d.Length - 20000)), 950 + R() * 500, 0.05f, 0.12f, 0.15f);
            return Loopify(Normalize(d, 0.6f));
        });
        public static AudioClip Vacuum => Get("Supurge", () =>
        {
            var d = new float[(int)(SR * 3.15f)]; float ph = 0;
            for (int i = 0; i < d.Length; i++) { ph += 185f / SR; d[i] = (2f * (ph % 1f) - 1f) * 0.4f + Mathf.Sin(2 * Mathf.PI * 2150f * i / SR) * 0.06f; }
            LowPass(d, 1500);
            var n = WhiteN(3.15f); HighPass(n, 2500); for (int i = 0; i < d.Length; i++) d[i] += n[i] * 0.35f;
            return Loopify(Normalize(d, 0.6f));
        });
        public static AudioClip Rain => Get("Yagmur", () =>
        {
            var d = PinkN(4f); HighPass(d, 300); LowPass(d, 6000);
            for (int k = 0; k < 4 * 250; k++) Ping(d, (int)(R() * (d.Length - 2000)), 2500 + R() * 3500, 0.002f, 0.1f + R() * 0.15f);
            return Loopify(Normalize(d, 0.6f));
        });
        public static AudioClip City => Get("Sehir", () =>
        {
            var d = PinkN(8f); LowPass(d, 380); LowPass(d, 380);
            for (int i = 0; i < d.Length; i++) { float t = i / (float)SR; d[i] *= 0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 0.11f * t); }
            return Loopify(Normalize(d, 0.6f), 0.6f);
        });
        public static AudioClip Hum => Get("Ugultu", () =>
        {
            var d = new float[(int)(SR * 2.05f)];
            for (int i = 0; i < d.Length; i++) { float t = i / (float)SR; d[i] = Mathf.Sin(2 * Mathf.PI * 100 * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 200 * t) * 0.25f + Mathf.Sin(2 * Mathf.PI * 300 * t) * 0.1f + RS() * 0.05f; }
            return Loopify(Normalize(d, 0.4f));
        });

        // ---------- tek seferlik sesler ----------
        static float[] Buf(float sec) => new float[(int)(sec * SR)];
        public static AudioClip Footstep(bool wet, int v) => Get($"Adim{(wet ? "Islak" : "")}{v}", () =>
        {
            var d = Buf(0.35f);
            Ping(d, 0, 75 + R() * 25, 0.02f, 0.9f);
            Burst(d, 0, 0.12f, 0.025f + R() * 0.01f, 0.6f, 2600, 120);
            if (wet)
            {
                Burst(d, (int)(0.01f * SR), 0.3f, 0.06f, 0.55f, 7000, 1400);
                for (int k = 0; k < 10; k++) Ping(d, (int)((0.02f + R() * 0.18f) * SR), 2200 + R() * 3500, 0.003f, 0.18f);
            }
            return Normalize(d, 0.9f);
        });
        static AudioClip Slosh => Get("Kova", () =>
        {
            var d = Buf(1.3f);
            var n = WhiteN(1.3f); LowPass(n, 700);
            for (int i = 0; i < d.Length; i++) { float t = i / (float)SR; d[i] = n[i] * Mathf.Abs(Mathf.Sin(Mathf.PI * t * 2.4f)) * Mathf.Exp(-t * 1.6f); }
            for (int k = 0; k < 7; k++) Ping(d, (int)(R() * 0.9f * SR), 140 + R() * 160, 0.05f, 0.5f, -0.4f);
            for (int k = 0; k < 25; k++) Ping(d, (int)(R() * 1.1f * SR), 1500 + R() * 3000, 0.004f, 0.15f);
            return Normalize(d, 0.9f);
        });
        public static AudioClip DoorRoll => Get("Panjur", () =>
        {
            var d = Buf(2.1f);
            var r = WhiteN(2.1f); LowPass(r, 250);
            for (int i = 0; i < d.Length; i++) d[i] = r[i] * 0.6f * Mathf.Clamp01((1.7f - i / (float)SR) * 6f);
            for (float t = 0; t < 1.6f; t += 0.018f + R() * 0.02f)
            {
                int s = (int)(t * SR); float a = 0.3f + R() * 0.3f;
                Ping(d, s, 1150 + R() * 200, 0.01f, a); Ping(d, s, 2350 + R() * 300, 0.006f, a * 0.6f); Ping(d, s, 3700 + R() * 400, 0.004f, a * 0.4f);
            }
            Ping(d, (int)(1.66f * SR), 90, 0.06f, 1.2f); Burst(d, (int)(1.66f * SR), 0.2f, 0.04f, 0.8f, 1500, 60);
            return Normalize(d, 0.9f);
        });
        static AudioClip Register => Get("Kasa", () =>
        {
            var d = Buf(1.4f);
            Burst(d, 0, 0.08f, 0.02f, 0.5f, 6000, 800);
            for (int k = 0; k < 14; k++) Ping(d, (int)((0.05f + R() * 0.3f) * SR), 4000 + R() * 3000, 0.01f, 0.2f);
            foreach (var f in new[] { 2093f, 2637f, 3136f, 4186f }) Ping(d, (int)(0.12f * SR), f, 0.28f, 0.35f);
            return Normalize(d, 0.8f);
        });
        public static AudioClip CarDoor => Get("AracKapisi", () =>
        {
            var d = Buf(0.6f);
            Ping(d, 0, 58, 0.06f, 1.2f); Burst(d, 0, 0.25f, 0.035f, 0.7f, 900, 40);
            Ping(d, (int)(0.025f * SR), 2100, 0.006f, 0.35f); Ping(d, (int)(0.03f * SR), 3400, 0.004f, 0.2f);
            return Normalize(d, 0.9f);
        });
        public static AudioClip Plink(int v) => Get("Damla" + v, () => { var d = Buf(0.25f); Ping(d, 0, 1700 + v * 450 + R() * 300, 0.025f, 0.8f, -0.25f); return Normalize(d, 0.7f); });
        public static AudioClip Chirp(int v) => Get("Kus" + v, () =>
        {
            var d = Buf(0.9f); int n = 3 + v % 3;
            for (int k = 0; k < n; k++) Ping(d, (int)(k * 0.13f * SR), 3200 + R() * 1800, 0.03f, 0.6f, 0.6f + R() * 0.4f);
            return Normalize(d, 0.6f);
        });
        static AudioClip Horn => Get("Korna", () =>
        {
            var d = Buf(0.8f); float p1 = 0, p2 = 0;
            for (int i = 0; i < d.Length; i++) { float t = i / (float)SR; p1 += 410f / SR; p2 += 515f / SR; float env = Mathf.Clamp01(t * 30) * Mathf.Clamp01((0.6f - t) * 20); d[i] = (Mathf.Sign(Mathf.Sin(2 * Mathf.PI * p1)) + Mathf.Sign(Mathf.Sin(2 * Mathf.PI * p2))) * 0.3f * env; }
            LowPass(d, 900); LowPass(d, 900); return Normalize(d, 0.6f);
        });
        static AudioClip Tones(string key, float[] freqs, float[] starts, float dur, float vol) => Get(key, () =>
        {
            var d = Buf(starts[starts.Length - 1] + dur);
            for (int k = 0; k < freqs.Length; k++) Ping(d, (int)(starts[k] * SR), freqs[k], dur / 5f, vol);
            return d;
        });
        static AudioClip Thud => Get("Gum", () => { var d = Buf(0.4f); Ping(d, 0, 85, 0.05f, 1f); Burst(d, 0, 0.2f, 0.03f, 0.6f, 1200, 50); return Normalize(d, 0.8f); });

        /// Bütün sesleri baştan üretir ki oyun içinde ilk çalışta takılma olmasın.
        public static void Warm()
        {
            var all = new[] { Noise, Engine, Pump, Spray, Splatter, Foam, Rub, Vacuum, Rain, City, Hum, Slosh, DoorRoll, Register, CarDoor, Horn, Thud };
            for (int v = 0; v < 4; v++) { Footstep(false, v); Footstep(true, v); Plink(v); }
            for (int v = 0; v < 6; v++) Chirp(v);
        }

        // ---------- çalma ----------
        static AudioSource ui;
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static int poolIdx;

        /// 2B arayüz ve genel sesler (eski çağrılarla uyumlu)
        public static void Play(string what, float vol = 1f)
        {
            if (!ui) { var go = new GameObject("ArayuzSesi"); UnityEngine.Object.DontDestroyOnLoad(go); ui = go.AddComponent<AudioSource>(); ui.spatialBlend = 0; ui.reverbZoneMix = 0; ui.ignoreListenerPause = true; }
            AudioClip c = what switch
            {
                "chime" => Register,
                "kasa" => Register,
                "click" => Tones("Tik", new[] { 1400f }, new[] { 0f }, 0.06f, 0.15f),
                "bell" => Tones("Zil", new[] { 740f, 988f }, new[] { 0f, 0.15f }, 0.8f, 0.22f),
                "bad" => Tones("Kotu", new[] { 330f, 262f }, new[] { 0f, 0.15f }, 0.5f, 0.22f),
                "slosh" => Slosh,
                _ => Thud,
            };
            ui.PlayOneShot(c, vol);
        }

        /// Dünyada bir noktadan gelen tek seferlik ses (3B, yankı alanından etkilenir)
        public static void PlayAt(AudioClip c, Vector3 pos, float vol = 1f, float pitch = 1f, float minDist = 1.5f, float maxDist = 30f)
        {
            if (pool.Count == 0)
            {
                var root = new GameObject("SesHavuzu"); UnityEngine.Object.DontDestroyOnLoad(root);
                for (int i = 0; i < 24; i++)
                {
                    var g = new GameObject("Ses" + i); g.transform.SetParent(root.transform);
                    var a = g.AddComponent<AudioSource>(); a.spatialBlend = 1; a.rolloffMode = AudioRolloffMode.Logarithmic; a.dopplerLevel = 0; a.playOnAwake = false;
                    pool.Add(a);
                }
            }
            var s = pool[poolIdx++ % pool.Count];
            s.transform.position = pos; s.clip = c; s.volume = vol; s.pitch = pitch; s.minDistance = minDist; s.maxDistance = maxDist;
            s.Play();
        }
        public static void PlaySloshAt(Vector3 p) => PlayAt(Slosh, p, 0.8f, 0.95f + R() * 0.1f);
        public static void PlayHornAt(Vector3 p) => PlayAt(Horn, p, 0.5f, 0.9f + R() * 0.2f, 8f, 120f);

        /// Sürekli çalan 2B ses kaynağı
        public static AudioSource Loop(GameObject host, AudioClip clip, float lowpass, float highpass)
        {
            var go = new GameObject("Ses_" + clip.name); go.transform.SetParent(host.transform, false);
            var a = go.AddComponent<AudioSource>(); a.clip = clip; a.loop = true; a.volume = 0; a.spatialBlend = 0; a.Play();
            a.time = UnityEngine.Random.value * clip.length * 0.9f;
            if (lowpass > 0) go.AddComponent<AudioLowPassFilter>().cutoffFrequency = lowpass;
            if (highpass > 0) go.AddComponent<AudioHighPassFilter>().cutoffFrequency = highpass;
            return a;
        }
        /// Sürekli çalan 3B ses kaynağı (konumu sonradan taşınabilir)
        public static AudioSource Loop3D(GameObject host, AudioClip clip, float minDist, float maxDist)
        {
            var go = new GameObject("Ses3B_" + clip.name); go.transform.SetParent(host ? host.transform : null, false);
            var a = go.AddComponent<AudioSource>(); a.clip = clip; a.loop = true; a.volume = 0; a.spatialBlend = 1;
            a.minDistance = minDist; a.maxDistance = maxDist; a.rolloffMode = AudioRolloffMode.Logarithmic; a.dopplerLevel = 0; a.Play();
            a.time = UnityEngine.Random.value * clip.length * 0.9f;
            return a;
        }
    }
}
