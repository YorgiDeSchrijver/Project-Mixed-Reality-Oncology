using System.Collections;
using Oncologie.Core;
using Oncologie.Timeline;
using UnityEngine;

namespace Oncologie.IRL
{
    /// <summary>
    /// Achtergrondgeluid zodat de keuken bewoond aanvoelt: een zoemende koelkast, de klok die tikt,
    /// vogeltjes en een verre straat door het raam. Alles ruimtelijk (3D): je hoort waar het vandaan komt.
    /// De klanken worden procedureel gemaakt (Synth); vervang ze gerust door echte opnames via de velden.
    /// In de tijdsprong-scène zwijgt dit (die heeft zijn eigen geluid). In het slechte einde zijn de vogels stiller.
    /// </summary>
    public class KitchenAmbience : MonoBehaviour
    {
        [Header("Optioneel: echte opnames (leeg = procedureel)")]
        public AudioClip fridgeHum;
        public AudioClip birds;
        public AudioClip street;
        public AudioClip clockTick;

        [Header("Volume")]
        [Range(0, 1)] public float fridgeVolume = 0.22f;
        [Range(0, 1)] public float birdsVolume = 0.35f;
        [Range(0, 1)] public float streetVolume = 0.16f;
        [Range(0, 1)] public float clockVolume = 0.16f;

        private Transform _clock;

        private void Start()
        {
            if (FindAnyObjectByType<KitchenTimelapse>() != null) { enabled = false; return; }

            bool sad = SceneFlow.ReturningFromColon && SceneFlow.PlayerChoice != ScreeningChoice.InsistedKeys;
            var fridge = Find("Fridge");
            var window = Find("Window_Glass");
            var flow = FindAnyObjectByType<ExperienceFlowManager>(FindObjectsInactive.Include);
            _clock = flow != null && flow.rewindClock != null ? flow.rewindClock.transform : Find("Wall_Clock");

            if (fridge != null) Loop("Koelkast", fridge.position + Vector3.up * 0.4f, fridgeHum, Synth.Sound.FridgeHum, fridgeVolume, 0.4f, 5f);
            if (window != null)
            {
                Loop("Vogels", window.position + Vector3.left * 1.5f + Vector3.up * 0.5f, birds, Synth.Sound.Birds, sad ? birdsVolume * 0.25f : birdsVolume, 1.5f, 12f);
                Loop("Straat", window.position + Vector3.left * 4f, street, Synth.Sound.Street, streetVolume, 2f, 15f);
            }
            if (_clock != null) StartCoroutine(Tick());
        }

        private static Transform Find(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }

        private AudioSource Loop(string name, Vector3 pos, AudioClip custom, Synth.Sound fallback, float volume, float minDist, float maxDist)
        {
            var go = new GameObject("Geluid_" + name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.clip = custom != null ? custom : Synth.CreateClip(fallback);
            src.loop = true;
            src.volume = volume;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            src.time = Random.Range(0f, src.clip.length * 0.9f);
            src.Play();
            return src;
        }

        private IEnumerator Tick()
        {
            var go = new GameObject("Geluid_Klok");
            go.transform.SetParent(transform, false);
            go.transform.position = _clock.position;
            var src = go.AddComponent<AudioSource>();
            src.spatialBlend = 1f; src.minDistance = 0.5f; src.maxDistance = 6f; src.dopplerLevel = 0f;
            var clip = clockTick != null ? clockTick : Synth.CreateClip(Synth.Sound.Tick);
            var wait = new WaitForSeconds(1f);
            while (enabled)
            {
                src.PlayOneShot(clip, clockVolume);
                yield return wait;
            }
        }
    }
}
