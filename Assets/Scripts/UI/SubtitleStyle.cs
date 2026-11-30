using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oncologie.UI
{
    /// <summary>
    /// Alle instellingen van de "papieren" ondertitels en hints op één plek. Maak er een via
    /// Create → Oncologie → Ondertitel-stijl (of gebruik Assets/Settings/SubtitleStyle.asset) en sleep hem in SubtitleView.
    /// Kleuren per spreker zitten op het plakbandje; de tekst zelf is altijd donkere "inkt" op crèmekleurig papier.
    /// </summary>
    [CreateAssetMenu(menuName = "Oncologie/Ondertitel-stijl", fileName = "SubtitleStyle")]
    public class SubtitleStyle : ScriptableObject
    {
        [Serializable]
        public class Speaker
        {
            [Tooltip("Naam zoals in de DialogueLine (bv. Luc, Jij, Verteller).")]
            public string name;
            public Color tape = new Color(0.85f, 0.78f, 0.6f);
        }

        [Header("Papier")]
        public Color paper = new Color(0.98f, 0.95f, 0.88f, 0.97f);
        public Color ink = new Color(0.17f, 0.14f, 0.12f);
        [Tooltip("Maximale kanteling van een papiertje (graden), willekeurig per zin: voelt handgemaakt.")]
        [Range(0f, 4f)] public float maxTilt = 1.2f;

        [Header("Sprekers (kleur van het plakbandje)")]
        public Color defaultTape = new Color(0.86f, 0.8f, 0.64f);
        public List<Speaker> speakers = new List<Speaker>
        {
            new Speaker { name = "Luc", tape = new Color(0.93f, 0.72f, 0.3f) },
            new Speaker { name = "Verteller", tape = new Color(0.5f, 0.64f, 0.82f) },
            new Speaker { name = "Jij", tape = new Color(0.58f, 0.78f, 0.56f) },
            new Speaker { name = "Tip", tape = new Color(0.95f, 0.6f, 0.5f) },
        };

        [Header("Tekst")]
        [Tooltip("Grootste lettergrootte (de tekst krimpt automatisch als een zin te lang is).")]
        public int bodyMaxSize = 52;
        public int speakerMaxSize = 30;
        [Tooltip("Letters per seconde voor het 'typen' van de zin. 0 = meteen volledig.")]
        public float charsPerSecond = 45f;

        [Header("Toegankelijkheid")]
        [Tooltip("Ondertitels blijven zoveel keer langer staan (oudere spelers lezen in een headset trager).")]
        [Range(1f, 2f)] public float readingTimeMultiplier = 1.15f;

        [Header("Hints (wat moet ik doen?)")]
        public Color hintPaper = new Color(1f, 0.93f, 0.58f, 0.97f);
        public Color hintTape = new Color(0.62f, 0.78f, 0.9f);

        public Color TapeFor(string speakerName)
        {
            foreach (var s in speakers) if (string.Equals(s.name, speakerName, StringComparison.OrdinalIgnoreCase)) return s.tape;
            return defaultTape;
        }

        public static SubtitleStyle CreateDefault()
        {
            var s = CreateInstance<SubtitleStyle>();
            s.name = "SubtitleStyle (standaard)";
            return s;
        }
    }
}
