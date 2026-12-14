using System;
using UnityEngine;

namespace Oncologie.Hospital
{
    /// <summary>
    /// Procedurele geluiden voor de ziekenhuiskamer: regen tegen het raam, de piep van de hartmonitor,
    /// het zoemen van de ventilatie en een vlakke lijn. Deterministisch, zodat de editor-knop
    /// (Oncologie → Bouw ziekenhuiskamer) exact dezelfde WAV's schrijft als de runtime-fallback maakt.
    /// Vervang de WAV's in Assets/Audio/Hospital gerust door echte opnames (zelfde naam).
    /// </summary>
    public static class HospitalSynth
    {
        public const int Rate = Oncologie.Timeline.Synth.Rate;
        private const double TwoPi = Math.PI * 2.0;

        public enum Sound
        {
            Rain,       // regen + druppels tegen het raam (loop 14 s)
            Hum,        // ventilatie / ziekenhuiszoem (loop 10 s)
            Beep,       // één piep van de hartmonitor
            Flatline    // aanhoudende toon (vlakke lijn)
        }

        public static bool IsLoop(Sound s) => s == Sound.Rain || s == Sound.Hum;

        public static float[] Generate(Sound s)
        {
            switch (s)
            {
                case Sound.Rain: return Rain();
                case Sound.Hum: return Hum();
                case Sound.Beep: return Beep();
                default: return Flatline();
            }
        }

        public static AudioClip CreateClip(Sound s)
        {
            var d = Generate(s);
            var clip = AudioClip.Create("Hospital_" + s, d.Length, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        public static byte[] ToWav(float[] d) => Oncologie.Timeline.Synth.ToWav(d);

        // =====================================================================

        private struct Rng
        {
            private uint _s;
            public Rng(uint seed) { _s = seed == 0 ? 1u : seed; }
            public float Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return (_s & 0xFFFFFF) / 8388608f - 1f; }
            public float Range01() => (Next() + 1f) * 0.5f;
        }

        private static void Normalize(float[] d, float peak)
        {
            float m = 0f;
            for (int i = 0; i < d.Length; i++) m = Math.Max(m, Math.Abs(d[i]));
            if (m < 1e-6f) return;
            float k = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        /// <summary>Maakt een naadloze loop: het staartstuk wordt over het begin gemengd.</summary>
        private static float[] Loop(float[] raw, int n, int xf)
        {
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float a = i < xf ? i / (float)xf : 1f;
                d[i] = i < xf ? raw[i] * a + raw[n + i] * (1f - a) : raw[i];
            }
            return d;
        }

        /// <summary>Gestage regen: gefilterde ruis (gedruis), traag golvend, met losse tikjes van druppels op het glas.</summary>
        private static float[] Rain()
        {
            int n = 14 * Rate, xf = 2 * Rate;
            var raw = new float[n + xf];
            var r = new Rng(9137);
            float lp1 = 0f, lp2 = 0f, hpPrev = 0f, hp = 0f, low = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                double t = i / (double)Rate;
                float w = r.Next();
                lp1 += (w - lp1) * 0.35f;                // zacht "sssh"
                hp = 0.97f * (hp + lp1 - hpPrev); hpPrev = lp1; // laag eruit
                lp2 += (w - lp2) * 0.02f;                // dof gerommel van regen op het dak
                low += (lp2 - low) * 0.2f;
                float swell = 0.8f + 0.2f * (float)Math.Sin(TwoPi * 0.07 * t) + 0.08f * (float)Math.Sin(TwoPi * 0.19 * t + 1.3);
                raw[i] = (hp * 0.55f + low * 2.2f) * swell;
            }
            // druppels: korte, heldere tikjes met een kleine resonantie
            var dr = new Rng(424242);
            int drops = 14 * 22;
            for (int k = 0; k < drops; k++)
            {
                int start = (int)(dr.Range01() * (raw.Length - Rate / 10));
                float freq = 1800f + dr.Range01() * 3200f;
                float amp = 0.08f + dr.Range01() * 0.22f;
                int len = Rate / 25;
                for (int j = 0; j < len && start + j < raw.Length; j++)
                {
                    float tt = j / (float)Rate;
                    raw[start + j] += amp * (float)Math.Sin(TwoPi * freq * tt) * (float)Math.Exp(-tt * 140f);
                }
            }
            var d = Loop(raw, n, xf);
            Normalize(d, 0.55f);
            return d;
        }

        /// <summary>Ventilatie: lage ruis met een zachte netbrom (50 Hz + boventonen).</summary>
        private static float[] Hum()
        {
            int n = 10 * Rate, xf = 2 * Rate;
            var raw = new float[n + xf];
            var r = new Rng(777);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                double t = i / (double)Rate;
                lp += (r.Next() - lp) * 0.03f;
                lp2 += (lp - lp2) * 0.1f;
                float hum = 0.12f * (float)Math.Sin(TwoPi * 50 * t) + 0.06f * (float)Math.Sin(TwoPi * 100 * t) + 0.025f * (float)Math.Sin(TwoPi * 150 * t);
                raw[i] = lp2 * 3f + hum * (0.9f + 0.1f * (float)Math.Sin(TwoPi * 0.13 * t));
            }
            var d = Loop(raw, n, xf);
            Normalize(d, 0.4f);
            return d;
        }

        /// <summary>De bekende monitorpiep: korte, zuivere toon (± 1 kHz) met zachte flanken.</summary>
        private static float[] Beep()
        {
            int len = (int)(0.16f * Rate);
            var d = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / 0.004f) * Mathf.Clamp01((0.11f - t) / 0.03f);
                d[i] = env * ((float)Math.Sin(TwoPi * 988 * t) * 0.85f + (float)Math.Sin(TwoPi * 1976 * t) * 0.08f);
            }
            Normalize(d, 0.6f);
            return d;
        }

        /// <summary>Vlakke lijn: dezelfde toon, aangehouden (6 s) met een trage uitfade.</summary>
        private static float[] Flatline()
        {
            int len = 6 * Rate;
            var d = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / 0.01f) * Mathf.Clamp01((6f - t) / 1.5f);
                d[i] = env * ((float)Math.Sin(TwoPi * 988 * t) * 0.85f + (float)Math.Sin(TwoPi * 1976 * t) * 0.08f);
            }
            Normalize(d, 0.5f);
            return d;
        }
    }
}
