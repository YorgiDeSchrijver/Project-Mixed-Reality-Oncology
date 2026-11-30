using UnityEngine;

namespace Oncologie.UI
{
    /// <summary>
    /// Procedureel getekende sprites voor de "papieren" UI: gescheurd papier, plakband, een rond kaartje en een pijltje.
    /// Geen texture-assets nodig; wit getekend zodat Image.color ze kleurt. Eén keer gemaakt en gedeeld.
    /// </summary>
    public static class PaperSprites
    {
        private static Sprite _paper, _tape, _badge, _chevron;

        /// <summary>Gescheurd papiertje (9-slice: de randen blijven mooi gescheurd, het midden rekt mee).</summary>
        public static Sprite Paper => _paper != null ? _paper : (_paper = MakePaper(512, 192, 28, 11));
        /// <summary>Stukje plakband met gekartelde uiteinden.</summary>
        public static Sprite Tape => _tape != null ? _tape : (_tape = MakeTape(192, 56));
        /// <summary>Rond papieren kaartje.</summary>
        public static Sprite Badge => _badge != null ? _badge : (_badge = MakeBadge(128));
        /// <summary>Pijltje naar rechts (draai het voor andere richtingen).</summary>
        public static Sprite Chevron => _chevron != null ? _chevron : (_chevron = MakeChevron(128));

        // ---------------------------------------------------------------- ruis

        private static float Hash(int x, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + seed * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h & 0xFFFF) / 65535f;
            }
        }

        private static float Noise(float x, int seed)
        {
            int i = Mathf.FloorToInt(x);
            float f = x - i;
            f = f * f * (3f - 2f * f);
            return Mathf.Lerp(Hash(i, seed), Hash(i + 1, seed), f);
        }

        private static float Noise2(float x, float y, int seed) => (Noise(x + Noise(y, seed + 7) * 3f, seed) + Noise(y + Noise(x, seed + 9) * 3f, seed + 3)) * 0.5f;

        private static Texture2D NewTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "PaperUI" };
        }

        // ---------------------------------------------------------------- vormen

        private static Sprite MakePaper(int w, int h, int border, int seed)
        {
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float top = h - 5f - Noise(x * 0.07f, seed) * 8f - Noise(x * 0.45f, seed + 1) * 2.5f;
                    float bot = 5f + Noise(x * 0.06f, seed + 2) * 8f + Noise(x * 0.5f, seed + 3) * 2.5f;
                    float left = 5f + Noise(y * 0.09f, seed + 4) * 6f + Noise(y * 0.6f, seed + 5) * 1.5f;
                    float right = w - 5f - Noise(y * 0.09f, seed + 6) * 6f - Noise(y * 0.6f, seed + 7) * 1.5f;
                    float d = Mathf.Min(Mathf.Min(top - y, y - bot), Mathf.Min(x - left, right - x));
                    float a = Mathf.Clamp01(d / 1.4f);
                    float fiber = 0.94f + 0.06f * Noise2(x * 0.08f, y * 0.35f, seed + 11);
                    float speck = Hash(x + y * w, seed + 13) > 0.996f ? 0.88f : 1f;
                    float edge = Mathf.Lerp(0.86f, 1f, Mathf.Clamp01(d / 12f));
                    float c = fiber * speck * edge;
                    px[y * w + x] = new Color(c, c, c * 0.985f, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite MakeTape(int w, int h)
        {
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float zig = Mathf.Abs((y / 5f) % 2f - 1f) * 6f;
                    float left = 3f + zig, right = w - 3f - zig;
                    float a = Mathf.Clamp01(Mathf.Min(x - left, right - x) / 1.2f) * Mathf.Clamp01(Mathf.Min(y - 2f, h - 2f - y) / 1.2f);
                    float stripe = 0.93f + 0.07f * Noise(x * 0.2f + y * 0.05f, 5);
                    px[y * w + x] = new Color(stripe, stripe, stripe, a * 0.92f);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(20, 0, 20, 0));
        }

        private static Sprite MakeBadge(int s)
        {
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            float c0 = s * 0.5f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = x - c0, dy = y - c0;
                    float ang = Mathf.Atan2(dy, dx);
                    float r = c0 - 4f - Noise((ang + Mathf.PI) * 6f, 21) * 3f;
                    float d = r - Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(d / 1.3f);
                    float c = (0.95f + 0.05f * Noise2(x * 0.1f, y * 0.1f, 23)) * Mathf.Lerp(0.88f, 1f, Mathf.Clamp01(d / 8f));
                    px[y * s + x] = new Color(c, c, c, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite MakeChevron(int s)
        {
            var tex = NewTex(s, s);
            var px = new Color32[s * s];
            Vector2 a = new Vector2(s * 0.34f, s * 0.2f), b = new Vector2(s * 0.7f, s * 0.5f), c = new Vector2(s * 0.34f, s * 0.8f);
            float th = s * 0.085f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    var p = new Vector2(x, y);
                    float d = Mathf.Min(SegDist(p, a, b), SegDist(p, b, c));
                    float al = Mathf.Clamp01((th - d) / 1.5f);
                    px[y * s + x] = new Color(1f, 1f, 1f, al);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
