using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Oncologie.Timeline
{
    /// <summary>
    /// Speelt de klanken van de zwarte kamer. Clips komen uit de Inspector (WAV's gemaakt door
    /// "Oncologie → Bouw zwarte kamer"); ontbreekt er een, dan wordt hij runtime gegenereerd.
    /// Vervang gerust een WAV door een echte opname met dezelfde naam.
    /// </summary>
    public class TimelineAudio : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            public Synth.Sound sound;
            public AudioClip clip;
        }

        public List<Entry> clips = new List<Entry>();
        [Range(0, 1)] public float masterVolume = 1f;

        private readonly Dictionary<Synth.Sound, AudioClip> _map = new Dictionary<Synth.Sound, AudioClip>();

        private void Awake()
        {
            foreach (var e in clips) if (e.clip != null) _map[e.sound] = e.clip;
        }

        public AudioClip Get(Synth.Sound s)
        {
            if (_map.TryGetValue(s, out var c) && c != null) return c;
            c = Synth.CreateClip(s);
            _map[s] = c;
            return c;
        }

        /// <summary>Zorgt dat clips klaarstaan (in het zwart, vóór het begin) zodat er later geen hapering is.</summary>
        public void Prewarm(params Synth.Sound[] sounds)
        {
            foreach (var s in sounds) Get(s).LoadAudioData();
        }

        public AudioSource Loop(Synth.Sound s, float volume, float fadeIn)
        {
            var src = NewSource("Loop_" + s, transform);
            src.clip = Get(s);
            src.loop = true;
            src.volume = 0f;
            src.Play();
            StartCoroutine(Fade(src, volume, fadeIn));
            return src;
        }

        public void Play2D(Synth.Sound s, float volume = 1f, float pitch = 1f)
        {
            var src = NewSource("SFX_" + s, transform);
            src.clip = Get(s);
            src.volume = volume * masterVolume;
            src.pitch = pitch;
            src.Play();
            Destroy(src.gameObject, src.clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
        }

        /// <summary>Ruimtelijk geluid: in VR hoor je waar het vandaan komt.</summary>
        public void PlayAt(Synth.Sound s, Vector3 position, float volume = 1f, float pitch = 1f, float minDistance = 2f, float maxDistance = 60f)
        {
            var src = NewSource("SFX3D_" + s, null);
            src.transform.position = position;
            src.clip = Get(s);
            src.volume = volume * masterVolume;
            src.pitch = pitch;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.Play();
            Destroy(src.gameObject, src.clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
        }

        public IEnumerator Fade(AudioSource src, float to, float duration)
        {
            if (src == null) yield break;
            float from = src.volume, t = 0f;
            to *= masterVolume;
            while (t < duration && src != null)
            {
                t += Time.deltaTime;
                src.volume = Mathf.Lerp(from, to, t / duration);
                yield return null;
            }
            if (src == null) yield break;
            src.volume = to;
            if (to <= 0.0001f) Destroy(src.gameObject);
        }

        public void FadeOut(AudioSource src, float duration)
        {
            if (src != null) StartCoroutine(Fade(src, 0f, duration));
        }

        private static AudioSource NewSource(string name, Transform parent)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            return src;
        }
    }
}
