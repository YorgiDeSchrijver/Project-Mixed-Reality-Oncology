using System;
using UnityEngine;

namespace Oncologie.Timeline
{
    /// <summary>
    /// Procedurele geluiden voor de zwarte kamer ("De Draad"): etherische muziek, donder, de knal van de draad,
    /// een feestelijke fanfare, hartslag, belletjes... Geen audio-assets nodig.
    /// Alles is deterministisch: de editor-knop schrijft exact dezelfde WAV's als de runtime-fallback maakt,
    /// zodat het team later gerust echte opnames in de plaats kan zetten (zelfde bestandsnaam).
    /// </summary>
    public static class Synth
    {
        public const int Rate = 32000;
        private const double TwoPi = Math.PI * 2.0;

        public enum Sound
        {
            Pad,        // etherisch, mineur, loop 16 s
            PadBright,  // etherisch, majeur, loop 16 s
            Air,        // zacht ruisend "luchtig" bed, loop 10 s
            Drone,      // donker dreunend (slecht einde), loop 12 s
            Thunder,    // donderslag + rommelen
            Snap,       // de draad knapt
            Fanfare,    // feestelijk-dramatisch (goed einde)
            Heartbeat,  // één hartslag (lub-dub)
            Chime,      // helder klokje (poliep weg / kaars)
            Pop,        // poliep wordt weggenomen
            Crumble,    // gouden silhouet valt uiteen tot stof
            Whoosh,     // luchtverplaatsing
            Riser,      // spanning die opbouwt vóór de breuk
            Bell1, Bell2, Bell3, Bell4, Bell5, Bell6, // pentatonische tikjes per jaar
            Tick,       // tik van de grote klok
            FridgeHum,  // keuken: zoemende koelkast (loop 8 s)
            Birds,      // keuken: vogeltjes buiten (loop 16 s)
            Street      // keuken: verre straat/auto's (loop 12 s)
        }

        public static bool IsLoop(Sound s) => s == Sound.Pad || s == Sound.PadBright || s == Sound.Air || s == Sound.Drone
                                               || s == Sound.FridgeHum || s == Sound.Birds || s == Sound.Street;

        public static float[] Generate(Sound s)
        {
            switch (s)
            {
                case Sound.Pad: return Pad(false);
                case Sound.PadBright: return Pad(true);
                case Sound.Air: return Air();
                case Sound.Drone: return Drone();
                case Sound.Thunder: return Thunder();
                case Sound.Snap: return Snap();
                case Sound.Fanfare: return Fanfare();
                case Sound.Heartbeat: return Heartbeat();
                case Sound.Chime: return Chime();
                case Sound.Pop: return Pop();
                case Sound.Crumble: return Crumble();
                case Sound.Whoosh: return Whoosh();
                case Sound.Riser: return Riser();
                case Sound.Tick: return Tick();
                case Sound.FridgeHum: return FridgeHum();
                case Sound.Birds: return Birds();
                case Sound.Street: return Street();
                default:
                    int n = s - Sound.Bell1;
                    float[] notes = { 587.33f, 659.26f, 739.99f, 880f, 987.77f, 1174.66f };
                    return BellNote(notes[Mathf.Clamp(n, 0, notes.Length - 1)]);
            }
        }

        public static AudioClip CreateClip(Sound s)
        {
            var d = Generate(s);
            var clip = AudioClip.Create(s.ToString(), d.Length, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        // =====================================================================
        // Hulpjes
        // =====================================================================

        private struct Rng
        {
            private uint _s;
            public Rng(uint seed) { _s = seed == 0 ? 1u : seed; }
            /// <summary>-1..1</summary>
            public float Next()
            {
                _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
                return (_s & 0xFFFFFF) / 8388608f - 1f;
            }
            public float Range01() => (Next() + 1f) * 0.5f;
        }

        private static float[] New(float seconds) => new float[(int)(seconds * Rate)];
        private static float Sin(double freq, double t) => (float)Math.Sin(TwoPi * freq * t);

        private static void Normalize(float[] d, float peak)
        {
            float m = 0f;
            for (int i = 0; i < d.Length; i++) m = Math.Max(m, Math.Abs(d[i]));
            if (m < 1e-6f) return;
            float k = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        private static void FadeOut(float[] d, float seconds)
        {
            int n = Math.Min(d.Length, (int)(seconds * Rate));
            for (int i = 0; i < n; i++) d[d.Length - 1 - i] *= i / (float)n;
        }

        /// <summary>Koper-achtige toon (zaagtand uit boventonen) met aanzet, vibrato en uitklinken.</summary>
        private static void Brass(float[] d, float start, float dur, float freq, float amp, float bright = 1f)
        {
            int i0 = (int)(start * Rate), n = (int)((dur + 0.35f) * Rate);
            double phase = 0;
            for (int k = 0; k < n && i0 + k < d.Length; k++)
            {
                float t = k / (float)Rate;
                float env = Mathf.Clamp01(t / 0.07f) * (t < dur ? 1f : Mathf.Exp(-(t - dur) * 12f));
                float vib = t > 0.3f ? 1f + 0.004f * Mathf.Sin(2f * Mathf.PI * 5.5f * t) : 1f;
                phase += TwoPi * freq * vib / Rate;
                float s = 0f;
                for (int h = 1; h <= 8; h++)
                    s += (float)Math.Sin(phase * h) / h * Mathf.Pow(bright * Mathf.Clamp01(0.4f + t * 3f), (h - 1) * 0.35f);
                d[i0 + k] += s * env * amp;
            }
        }

        private static void Bell(float[] d, float start, float freq, float amp, float decay = 1.6f)
        {
            float[] partials = { 1f, 2.76f, 5.40f, 8.93f };
            float[] amps = { 1f, 0.45f, 0.22f, 0.1f };
            int i0 = (int)(start * Rate), n = (int)(decay * 3f * Rate);
            for (int k = 0; k < n && i0 + k < d.Length; k++)
            {
                float t = k / (float)Rate;
                float s = 0f;
                for (int p = 0; p < partials.Length; p++)
                    s += Sin(freq * partials[p], t) * amps[p] * Mathf.Exp(-t * (1f + p * 1.5f) / decay);
                d[i0 + k] += s * amp * Mathf.Clamp01(t / 0.002f);
            }
        }

        private static void Timpani(float[] d, float start, float amp, uint seed)
        {
            var r = new Rng(seed);
            int i0 = (int)(start * Rate), n = (int)(1.4f * Rate);
            double phase = 0;
            float lp = 0f;
            for (int k = 0; k < n && i0 + k < d.Length; k++)
            {
                float t = k / (float)Rate;
                float f = 73.4f * (1f + 0.25f * Mathf.Exp(-t * 25f));
                phase += TwoPi * f / Rate;
                lp += (r.Next() - lp) * 0.08f;
                float body = (float)Math.Sin(phase) * Mathf.Exp(-t * 2.8f);
                float hit = lp * Mathf.Exp(-t * 40f) * 2f;
                d[i0 + k] += (body + hit) * amp;
            }
        }

        private static void Crash(float[] d, float start, float amp, float decay, uint seed)
        {
            var r = new Rng(seed);
            int i0 = (int)(start * Rate), n = (int)(decay * 4f * Rate);
            float prev = 0f;
            for (int k = 0; k < n && i0 + k < d.Length; k++)
            {
                float t = k / (float)Rate;
                float w = r.Next();
                float hp = w - prev; prev = w; // hoogdoorlaat → sissend metaal
                d[i0 + k] += hp * amp * Mathf.Exp(-t / decay) * Mathf.Clamp01(t / 0.004f);
            }
        }

        // =====================================================================
        // Klanken
        // =====================================================================

        /// <summary>Etherische pad. Alle frequenties zijn veelvouden van 1/16 Hz → naadloze loop van 16 s.</summary>
        private static float[] Pad(bool bright)
        {
            const float L = 16f;
            var d = New(L);
            float[] f = bright
                ? new[] { 73.375f, 110f, 146.8125f, 185f, 220f, 293.6875f, 369.9375f } // D-majeur add9
                : new[] { 55f, 110f, 164.8125f, 246.9375f, 261.625f, 329.625f, 440f }; // A-mineur add9
            for (int v = 0; v < f.Length; v++)
            {
                float amp = 1f / (1f + v * 0.35f);
                int lfoK = 1 + v % 3;
                float ph = v * 1.3f;
                for (int i = 0; i < d.Length; i++)
                {
                    double t = i / (double)Rate;
                    float env = 0.55f + 0.45f * Mathf.Sin((float)(TwoPi * lfoK * t / L) + ph);
                    float s = Sin(f[v], t) + 0.7f * Sin(f[v] + 0.125, t) + 0.5f * Sin(f[v] - 0.0625, t) + 0.12f * Sin(f[v] * 2, t);
                    if (v >= f.Length - 2) // glinstering bovenin
                        s += 0.18f * Sin(f[v] * 4, t) * (0.5f + 0.5f * Mathf.Sin((float)(TwoPi * 2 * t / L) + ph * 2f));
                    d[i] += s * amp * env;
                }
            }
            Normalize(d, 0.6f);
            return d;
        }

        private static float[] Air()
        {
            int n = 10 * Rate, xf = Rate;
            var raw = new float[n + xf];
            var r = new Rng(7);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                lp += (r.Next() - lp) * 0.025f;
                lp2 += (lp - lp2) * 0.04f;
                float swell = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / 10f);
                raw[i] = (lp - lp2 * 0.6f) * swell;
            }
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float a = i < xf ? i / (float)xf : 1f;
                d[i] = i < xf ? raw[i] * a + raw[n + i] * (1f - a) : raw[i];
            }
            Normalize(d, 0.5f);
            return d;
        }

        /// <summary>Lage, dissonante dreun (tritonus). Veelvouden van 1/12 Hz → loop van 12 s.</summary>
        private static float[] Drone()
        {
            const float L = 12f;
            var d = New(L);
            float[] f = { 41.25f, 58.25f };
            for (int v = 0; v < f.Length; v++)
                for (int det = 0; det < 2; det++)
                {
                    double fr = f[v] + det / 12.0;
                    for (int i = 0; i < d.Length; i++)
                    {
                        double t = i / (double)Rate;
                        float s = 0f;
                        for (int h = 1; h <= 9; h++) s += Sin(fr * h, t) / h;
                        float env = 0.6f + 0.4f * Mathf.Sin((float)(TwoPi * (v + 1) * t / L) + v);
                        d[i] += s * env * (v == 0 ? 1f : 0.7f);
                    }
                }
            Normalize(d, 0.6f);
            return d;
        }

        private static float[] Thunder()
        {
            var d = New(7.5f);
            var r = new Rng(11);
            float brown = 0f, lp = 0f;
            float[] cracks = { 0f, 0.55f, 1.35f, 2.6f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float w = r.Next();
                brown = brown * 0.996f + w * 0.06f;
                lp += (brown - lp) * 0.09f;
                float roll = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 1.3f * t + Mathf.Sin(2f * Mathf.PI * 0.37f * t) * 2f);
                float rumble = lp * 3.5f * (1f - Mathf.Exp(-t * 14f)) * Mathf.Exp(-t * 0.5f) * roll;
                float crack = 0f;
                for (int c = 0; c < cracks.Length; c++)
                {
                    float dt = t - cracks[c];
                    if (dt >= 0f && dt < 0.4f) crack += w * Mathf.Exp(-dt * (c == 0 ? 22f : 30f)) * (c == 0 ? 1.4f : 0.5f);
                }
                d[i] = rumble + crack;
            }
            FadeOut(d, 1.5f);
            Normalize(d, 0.95f);
            return d;
        }

        private static float[] Snap()
        {
            var d = New(1.8f);
            var r = new Rng(23);
            double phase = 0;
            float prev = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float w = r.Next();
                float click = i < 60 ? w * 1.2f : 0f;
                float f = 330f * Mathf.Exp(-t * 3f) + 95f;
                phase += TwoPi * f / Rate;
                float tw = 0f;
                for (int h = 1; h <= 5; h++) tw += (float)Math.Sin(phase * h) / h;
                tw *= Mathf.Exp(-t * 3.2f) * 0.55f;
                float hp = w - prev; prev = w;
                float whip = hp * Mathf.Exp(-t * 16f) * 0.8f;
                d[i] = click + tw + whip;
            }
            Normalize(d, 0.95f);
            return d;
        }

        /// <summary>Pauken-roffel → D – G – A – D in koper, melodie erboven, bekkens en een klokken-arpeggio.</summary>
        private static float[] Fanfare()
        {
            var d = New(13f);
            // roffel
            uint seed = 100;
            for (float t = 0f; t < 1.6f; t += 0.055f)
                Timpani(d, t, 0.12f + 0.55f * (t / 1.6f) * (t / 1.6f), seed++);
            Timpani(d, 1.6f, 1.0f, 300); Crash(d, 1.6f, 0.35f, 0.9f, 301);

            float[] D = { 146.83f, 185f, 220f, 293.66f };
            float[] G = { 196f, 246.94f, 293.66f, 392f };
            float[] A = { 220f, 277.18f, 329.63f, 440f };
            float[] Dbig = { 146.83f, 220f, 293.66f, 369.99f, 440f, 587.33f };
            foreach (var f in D) Brass(d, 1.6f, 1.15f, f, 0.16f);
            foreach (var f in G) Brass(d, 2.8f, 1.15f, f, 0.16f);
            foreach (var f in A) Brass(d, 4.0f, 1.15f, f, 0.17f);
            foreach (var f in Dbig) Brass(d, 5.2f, 5.0f, f, 0.15f, 1.2f);

            // melodie
            Brass(d, 1.6f, 0.55f, 440f, 0.28f, 1.3f);
            Brass(d, 2.2f, 0.55f, 587.33f, 0.28f, 1.3f);
            Brass(d, 2.8f, 0.55f, 587.33f, 0.28f, 1.3f);
            Brass(d, 3.4f, 0.55f, 493.88f, 0.28f, 1.3f);
            Brass(d, 4.0f, 0.55f, 659.26f, 0.28f, 1.3f);
            Brass(d, 4.6f, 0.55f, 554.37f, 0.28f, 1.3f);
            Brass(d, 5.2f, 0.7f, 739.99f, 0.3f, 1.4f);
            Brass(d, 5.9f, 4.4f, 880f, 0.3f, 1.4f);

            Timpani(d, 2.8f, 0.6f, 302); Timpani(d, 4.0f, 0.6f, 303); Timpani(d, 4.6f, 0.5f, 304);
            Timpani(d, 4.9f, 0.5f, 305); Timpani(d, 5.05f, 0.6f, 306);
            Timpani(d, 5.2f, 1.1f, 307); Crash(d, 5.2f, 0.45f, 1.6f, 308);

            // klokken-arpeggio
            float[] arp = { 587.33f, 739.99f, 880f, 1174.66f, 1479.98f, 1760f };
            for (int k = 0; k < arp.Length; k++) Bell(d, 5.4f + k * 0.17f, arp[k], 0.16f, 1.4f);
            for (int k = 0; k < arp.Length; k++) Bell(d, 7.2f + k * 0.17f, arp[arp.Length - 1 - k], 0.1f, 1.4f);
            Timpani(d, 10.1f, 0.8f, 309); Crash(d, 10.1f, 0.25f, 1.2f, 310);

            FadeOut(d, 2.0f);
            Normalize(d, 0.9f);
            return d;
        }

        private static float[] Heartbeat()
        {
            var d = New(0.9f);
            void Beat(float start, float f0, float f1, float amp)
            {
                int i0 = (int)(start * Rate);
                double phase = 0;
                for (int k = 0; i0 + k < d.Length && k < Rate / 3; k++)
                {
                    float t = k / (float)Rate;
                    float f = f1 + (f0 - f1) * Mathf.Exp(-t * 20f);
                    phase += TwoPi * f / Rate;
                    d[i0 + k] += (float)Math.Sin(phase) * Mathf.Exp(-t * 16f) * Mathf.Clamp01(t / 0.004f) * amp;
                }
            }
            Beat(0f, 65f, 42f, 1f);
            Beat(0.27f, 75f, 50f, 0.7f);
            Normalize(d, 0.95f);
            return d;
        }

        private static float[] Chime()
        {
            var d = New(4f);
            Bell(d, 0f, 1174.66f, 0.5f, 1.8f);
            Bell(d, 0.09f, 1760f, 0.35f, 1.6f);
            Bell(d, 0.18f, 2349.32f, 0.2f, 1.3f);
            Normalize(d, 0.8f);
            return d;
        }

        private static float[] Pop()
        {
            var d = New(0.5f);
            var r = new Rng(41);
            double phase = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 300f + 700f * Mathf.Exp(-t * 30f);
                phase += TwoPi * f / Rate;
                d[i] = (float)Math.Sin(phase) * Mathf.Exp(-t * 14f) + (i < 80 ? r.Next() * 0.6f : 0f);
            }
            Normalize(d, 0.85f);
            return d;
        }

        /// <summary>Gouden stof dat neerdwarrelt: honderden fijne korreltjes + zacht sissen.</summary>
        private static float[] Crumble()
        {
            const float L = 2.6f;
            var d = New(L);
            var r = new Rng(57);
            for (int g = 0; g < 180; g++)
            {
                float start = Mathf.Pow(r.Range01(), 1.6f) * 2.1f;
                float f = (2200f + r.Range01() * 4200f) * (1f - start / L * 0.55f);
                float len = 0.02f + r.Range01() * 0.04f;
                float amp = (0.25f + r.Range01() * 0.75f) * (1f - start / L * 0.6f);
                int i0 = (int)(start * Rate), n = (int)(len * Rate);
                for (int k = 0; k < n && i0 + k < d.Length; k++)
                {
                    float t = k / (float)Rate;
                    d[i0 + k] += Sin(f, t) * Mathf.Exp(-t / len * 5f) * amp * 0.3f;
                }
            }
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                lp += (r.Next() - lp) * 0.3f;
                d[i] += lp * 0.12f * Mathf.Exp(-t * 1.2f) * Mathf.Clamp01(t / 0.05f);
            }
            FadeOut(d, 0.6f);
            Normalize(d, 0.7f);
            return d;
        }

        private static float[] Whoosh()
        {
            const float L = 2.4f;
            var d = New(L);
            var r = new Rng(77);
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float shape = Mathf.Sin(Mathf.PI * t / L);
                lp += (r.Next() - lp) * (0.01f + 0.22f * shape * shape);
                d[i] = lp * shape * shape;
            }
            Normalize(d, 0.8f);
            return d;
        }

        private static float[] Riser()
        {
            const float L = 4f;
            var d = New(L);
            var r = new Rng(91);
            float lp = 0f;
            double phase = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float k = t / L;
                lp += (r.Next() - lp) * (0.02f + 0.3f * k * k);
                float f = 70f + 330f * k * k;
                phase += TwoPi * f / Rate;
                float trem = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * (2f + 14f * k) * t);
                d[i] = (lp * 0.8f + (float)Math.Sin(phase) * 0.35f) * k * k * trem;
            }
            Normalize(d, 0.85f);
            return d;
        }

        private static float[] Tick()
        {
            var d = New(0.12f);
            var r = new Rng(131);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                d[i] = (i < 40 ? r.Next() * 0.8f : 0f) + Sin(2400f, t) * Mathf.Exp(-t * 90f) * 0.6f + Sin(1200f, t) * Mathf.Exp(-t * 60f) * 0.3f;
            }
            Normalize(d, 0.6f);
            return d;
        }

        /// <summary>Lage brom (50 Hz + boventonen) met wat ruis. Veelvouden van 1/8 Hz → naadloze loop van 8 s.</summary>
        private static float[] FridgeHum()
        {
            int n = 8 * Rate, xf = Rate / 2;
            var raw = new float[n + xf];
            var r = new Rng(201);
            float lp = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                double t = i / (double)Rate;
                lp += (r.Next() - lp) * 0.02f;
                float wob = 0.85f + 0.15f * Mathf.Sin((float)(TwoPi * t / 8.0));
                raw[i] = (Sin(50, t) * 0.5f + Sin(100, t) * 0.35f + Sin(150, t) * 0.12f) * wob + lp * 0.25f;
            }
            var d = Crossfade(raw, n, xf);
            Normalize(d, 0.5f);
            return d;
        }

        /// <summary>Vogeltjes in de verte: korte tjilpjes in groepjes, met stilte ertussen.</summary>
        private static float[] Birds()
        {
            const float L = 16f;
            var d = New(L);
            var r = new Rng(303);
            float t0 = 0.6f;
            while (t0 < L - 1.2f)
            {
                int chirps = 2 + (int)(r.Range01() * 4f);
                float baseF = 2600f + r.Range01() * 1800f;
                for (int c = 0; c < chirps; c++)
                {
                    float start = t0 + c * (0.09f + r.Range01() * 0.08f);
                    float len = 0.05f + r.Range01() * 0.07f;
                    float sweep = (r.Next()) * 1200f;
                    int i0 = (int)(start * Rate), cnt = (int)(len * Rate);
                    double ph = 0;
                    for (int k = 0; k < cnt && i0 + k < d.Length; k++)
                    {
                        float tt = k / (float)cnt;
                        float f = baseF + sweep * tt + 300f * Mathf.Sin(tt * 18f);
                        ph += TwoPi * f / Rate;
                        d[i0 + k] += (float)Math.Sin(ph) * Mathf.Sin(Mathf.PI * tt) * 0.5f;
                    }
                }
                t0 += 0.8f + r.Range01() * 2.6f;
            }
            Normalize(d, 0.45f);
            return d;
        }

        /// <summary>Verre straat: zacht geruis met af en toe een auto die voorbij zoeft.</summary>
        private static float[] Street()
        {
            int n = 12 * Rate, xf = Rate;
            var raw = new float[n + xf];
            var r = new Rng(404);
            float lp = 0f, lp2 = 0f;
            float[] cars = { 2.5f, 7.8f };
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)Rate;
                lp += (r.Next() - lp) * 0.03f;
                lp2 += (lp - lp2) * 0.08f;
                float car = 0f;
                foreach (var c in cars) { float dt = (t % 12f) - c; car += Mathf.Exp(-dt * dt / 1.4f); }
                raw[i] = lp2 * (0.35f + 1.4f * car);
            }
            var d = Crossfade(raw, n, xf);
            Normalize(d, 0.45f);
            return d;
        }

        private static float[] Crossfade(float[] raw, int n, int xf)
        {
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float a = i < xf ? i / (float)xf : 1f;
                d[i] = i < xf ? raw[i] * a + raw[n + i] * (1f - a) : raw[i];
            }
            return d;
        }

        private static float[] BellNote(float freq)
        {
            var d = New(2.8f);
            Bell(d, 0f, freq, 0.6f, 1.2f);
            Normalize(d, 0.7f);
            return d;
        }

        // =====================================================================
        // WAV (16-bit mono) voor de editor-knop
        // =====================================================================

        public static byte[] ToWav(float[] data)
        {
            int bytes = data.Length * 2;
            var b = new byte[44 + bytes];
            void W32(int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16); b[o + 3] = (byte)(v >> 24); }
            void W16(int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); }
            void Tag(int o, string s) { for (int i = 0; i < 4; i++) b[o + i] = (byte)s[i]; }
            Tag(0, "RIFF"); W32(4, 36 + bytes); Tag(8, "WAVE");
            Tag(12, "fmt "); W32(16, 16); W16(20, 1); W16(22, 1); W32(24, Rate); W32(28, Rate * 2); W16(32, 2); W16(34, 16);
            Tag(36, "data"); W32(40, bytes);
            for (int i = 0; i < data.Length; i++)
            {
                short s = (short)Mathf.Clamp(Mathf.RoundToInt(data[i] * 32767f), -32768, 32767);
                b[44 + i * 2] = (byte)s; b[45 + i * 2] = (byte)(s >> 8);
            }
            return b;
        }
    }
}
