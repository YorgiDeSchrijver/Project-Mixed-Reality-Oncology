using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Oncologie.Dialogue
{
    /// <summary>
    /// Zoekt automatisch de voice-over bij een regel: Assets/Resources/Voices/Dlg_xxxxxxxx(.mp3/.wav),
    /// waarbij xxxxxxxx = de eerste 8 tekens van MD5("Spreker|tekst"). Zo hoeft niemand clips met de hand te koppelen.
    /// De bestanden worden gemaakt met Tools/generate_voices.py (zie Tools/README_voices.md); een echte opname met
    /// dezelfde naam werkt ook. Verander je een zin, dan hoort er een nieuw bestand bij (opnieuw genereren).
    /// Regels met een clip in de Inspector (zoals in de darm-scènes) blijven die clip gebruiken.
    /// </summary>
    public static class VoiceLibrary
    {
        public const string Folder = "Voices";
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static string Key(string speaker, string text)
        {
            var bytes = Encoding.UTF8.GetBytes((speaker ?? "") + "|" + (text ?? "").Trim());
            using (var md5 = MD5.Create())
            {
                var hash = md5.ComputeHash(bytes);
                var sb = new StringBuilder("Dlg_");
                for (int i = 0; i < 4; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static AudioClip Find(string speaker, string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string key = Key(speaker, text);
            if (Cache.TryGetValue(key, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(Folder + "/" + key);
            Cache[key] = clip;
            return clip;
        }

        /// <summary>Lengte van de voice-over in seconden (0 als er geen is).</summary>
        public static float Length(string speaker, string text)
        {
            var c = Find(speaker, text);
            return c != null ? c.length : 0f;
        }
    }
}
