using System.Collections;
using Oncologie.Core;
using Oncologie.IRL;
using UnityEngine;

namespace Oncologie.Hospital
{
    /// <summary>
    /// Regie van de ziekenhuiskamer (scène "Ziekenhuis"), na de darm in het slechte verloop:
    ///  1. zwart, je hoort eerst de regen en de piep van de monitor;
    ///  2. titelkaart ("Drie jaar later");
    ///  3. het beeld komt op: Luc in het ziekenhuisbed, de dokter met klembord aan de andere kant;
    ///  4. de dokter spreekt (de opname van het interview, in het Nederlands);
    ///  5. stilte, regen, monitor; dan zacht naar zwart en verder (SceneFlow.HospitalFinished).
    ///
    /// DOKTER-MODEL: sleep het model als kind onder "Dokter". De grijze placeholder verdwijnt dan vanzelf.
    /// AUDIO DOKTER: sleep de opname in "Doctor Clip" (veld hieronder). Zonder opname wacht de scène
    /// <see cref="placeholderSpeechSeconds"/> seconden, zodat de flow toch te testen is.
    /// Bouwen/opnieuw bouwen: menu Oncologie → Bouw ziekenhuiskamer.
    /// Test (desktop): Tab = menu.
    /// </summary>
    public class HospitalScene : MonoBehaviour
    {
        [Header("Dokter")]
        public Transform doctor;
        [Tooltip("Grijze placeholder; verdwijnt zodra er een echt model onder 'Dokter' hangt.")]
        public GameObject doctorPlaceholder;
        public AudioSource doctorVoice;
        [Tooltip("De opname van de dokter (interview, Nederlands).")]
        public AudioClip doctorClip;
        [Tooltip("Zolang er geen opname is: zo lang 'spreekt' de dokter (seconden).")]
        public float placeholderSpeechSeconds = 8f;

        [Header("Luc")]
        public Transform luc;
        [Tooltip("Deken die zacht op en neer gaat met Luc's ademhaling.")]
        public Transform blanket;
        public float breathsPerMinute = 13f;

        [Header("Monitor")]
        public HeartMonitor monitor;
        [Tooltip("Na de woorden van de dokter valt de hartslag stil (vlakke lijn). Standaard uit.")]
        public bool flatlineAfterDoctor;

        [Header("Sfeer")]
        public AudioSource rainSource;
        public AudioSource rainBedSource;
        public AudioSource humSource;
        public AudioSource thunderSource;
        public AudioClip rainClip, humClip, thunderClip;
        [Tooltip("Het hoofdlicht (maanlicht); flitst op bij bliksem.")]
        public Light lightning;
        public Renderer sky;
        public Vector2 lightningInterval = new Vector2(16f, 34f);

        [Header("Teksten")]
        public string titleText = "Drie jaar later";
        public string titleSub = "Luc ligt in het ziekenhuis.";

        [Header("Tijden (seconden)")]
        public float darkIntro = 3f;
        public float titleHold = 2.6f;
        public float fadeIn = 3.5f;
        public float beforeDoctor = 4f;
        public float afterDoctor = 5f;
        public float fadeOut = 3f;

        private bool _menu, _ending, _skipSpeech, _doctorSpeaking;
        private Vector3 _blanketScale;
        private Color _skyBase, _ambSky;
        private float _lightBase;
        private float _rainVol0, _rainBedVol0, _humVol0;
        private Coroutine _duckRoutine;
        private Material _skyMat;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            if (rainClip == null) rainClip = HospitalSynth.CreateClip(HospitalSynth.Sound.Rain);
            if (humClip == null) humClip = HospitalSynth.CreateClip(HospitalSynth.Sound.Hum);
            if (thunderClip == null) thunderClip = Oncologie.Timeline.Synth.CreateClip(Oncologie.Timeline.Synth.Sound.Thunder);
            if (blanket != null) _blanketScale = blanket.localScale;
            if (sky != null) { _skyMat = sky.material; _skyBase = _skyMat.GetColor(BaseColorId); }
            if (lightning != null) _lightBase = lightning.intensity;
            if (rainSource != null) _rainVol0 = rainSource.volume;
            if (rainBedSource != null) _rainBedVol0 = rainBedSource.volume;
            if (humSource != null) _humVol0 = humSource.volume;
            _ambSky = RenderSettings.ambientSkyColor;
            HidePlaceholderIfModelPresent();
        }

        private void Start()
        {
            ScreenFader.Instance.SetImmediate(1f);
            StartLoop(rainSource, rainClip);
            StartLoop(rainBedSource, rainClip);
            StartLoop(humSource, humClip);
            StartCoroutine(LightningLoop());
            StartCoroutine(Flow());
        }

        private static void StartLoop(AudioSource s, AudioClip c)
        {
            if (s == null || c == null) return;
            s.clip = c; s.loop = true;
            s.time = Random.Range(0f, c.length * 0.9f);
            s.Play();
        }

        private void HidePlaceholderIfModelPresent()
        {
            if (doctor == null || doctorPlaceholder == null) return;
            foreach (Transform child in doctor)
            {
                if (child.gameObject == doctorPlaceholder || !child.gameObject.activeSelf) continue;
                if (doctorVoice != null && child == doctorVoice.transform) continue;
                if (child.name.StartsWith("Klembord")) continue;
                if (child.GetComponentInChildren<Renderer>() != null) { doctorPlaceholder.SetActive(false); return; }
            }
        }

        private IEnumerator Flow()
        {
            PlayerRigSelector.SetMovementLocked(true);
            yield return new WaitForSeconds(darkIntro);
            yield return ScreenFader.Instance.ShowTitle(titleText, titleSub, titleHold);
            yield return ScreenFader.Instance.Fade(0f, fadeIn);
            PlayerRigSelector.SetMovementLocked(false); // rondkijken en een paar stappen zetten mag

            yield return Wait(beforeDoctor);
            yield return DoctorSpeaks();

            if (flatlineAfterDoctor && monitor != null) { yield return Wait(1.5f); monitor.Flatline(); }
            yield return Wait(afterDoctor);
            yield return End();
        }

        private IEnumerator DoctorSpeaks()
        {
            _skipSpeech = false;
            _doctorSpeaking = true;
            SetAmbientDuck(0.45f, 0.8f);
            if (doctorVoice != null && doctorClip != null)
            {
                doctorVoice.clip = doctorClip;
                doctorVoice.Play();
                while (doctorVoice.isPlaying && !_skipSpeech) yield return null;
                doctorVoice.Stop();
            }
            else
            {
                Debug.Log("[Ziekenhuis] Nog geen opname van de dokter: sleep ze in HospitalScene → Doctor Clip. Even wachten in de plaats.");
                yield return Wait(placeholderSpeechSeconds);
            }
            _doctorSpeaking = false;
            if (!_ending) SetAmbientDuck(1f, 1.2f);
        }

        private void SetAmbientDuck(float factor, float duration)
        {
            if (_duckRoutine != null) StopCoroutine(_duckRoutine);
            _duckRoutine = StartCoroutine(DuckAmbientRoutine(factor, duration));
        }

        private IEnumerator DuckAmbientRoutine(float factor, float duration)
        {
            float r0 = rainSource != null ? rainSource.volume : 0f;
            float rb0 = rainBedSource != null ? rainBedSource.volume : 0f;
            float h0 = humSource != null ? humSource.volume : 0f;
            float r1 = _rainVol0 * factor, rb1 = _rainBedVol0 * factor, h1 = _humVol0 * factor;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                if (rainSource != null) rainSource.volume = Mathf.Lerp(r0, r1, k);
                if (rainBedSource != null) rainBedSource.volume = Mathf.Lerp(rb0, rb1, k);
                if (humSource != null) humSource.volume = Mathf.Lerp(h0, h1, k);
                yield return null;
            }
            if (rainSource != null) rainSource.volume = r1;
            if (rainBedSource != null) rainBedSource.volume = rb1;
            if (humSource != null) humSource.volume = h1;
            _duckRoutine = null;
        }

        private IEnumerator Wait(float s)
        {
            float t = 0f;
            while (t < s && !_skipSpeech) { t += Time.deltaTime; yield return null; }
        }

        private IEnumerator End()
        {
            if (_ending) yield break;
            _ending = true;
            PlayerRigSelector.SetMovementLocked(true);
            StartCoroutine(FadeAudio(fadeOut + 0.5f));
            yield return ScreenFader.Instance.Fade(1f, fadeOut, Color.black);
            yield return new WaitForSeconds(0.6f);
            SceneFlow.HospitalFinished();
        }

        private IEnumerator FadeAudio(float d)
        {
            var sources = new[] { rainSource, rainBedSource, humSource, monitor != null ? monitor.source : null };
            var start = new float[sources.Length];
            for (int i = 0; i < sources.Length; i++) if (sources[i] != null) start[i] = sources[i].volume;
            float t = 0f;
            while (t < d)
            {
                t += Time.deltaTime;
                // Regen blijft het langst hoorbaar: de rest valt eerst weg
                for (int i = 0; i < sources.Length; i++)
                    if (sources[i] != null) sources[i].volume = start[i] * (1f - Mathf.Clamp01(t / (i < 2 ? d : d * 0.6f)));
                yield return null;
            }
        }

        private void Update()
        {
            // Ademhaling: de deken gaat traag op en neer
            if (blanket != null)
            {
                float s = Mathf.Sin(Time.time * breathsPerMinute / 60f * Mathf.PI * 2f);
                blanket.localScale = new Vector3(_blanketScale.x, _blanketScale.y * (1f + 0.035f * s), _blanketScale.z);
            }
            TestMenu();
        }

        // =====================================================================
        // Onweer: af en toe een bliksemflits achter het raam, de donder volgt later
        // =====================================================================

        private IEnumerator LightningLoop()
        {
            yield return new WaitForSeconds(Random.Range(6f, 10f));
            while (true)
            {
                yield return Flash();
                yield return new WaitForSeconds(Random.Range(lightningInterval.x, lightningInterval.y));
            }
        }

        private IEnumerator Flash()
        {
            float peak = Random.Range(1.6f, 3.2f);
            int flashes = Random.Range(1, 4);
            for (int i = 0; i < flashes; i++)
            {
                SetFlash(peak * Random.Range(0.6f, 1f));
                yield return new WaitForSeconds(Random.Range(0.04f, 0.09f));
                SetFlash(0f);
                yield return new WaitForSeconds(Random.Range(0.05f, 0.18f));
            }
            // naglans
            float t = 0f;
            while (t < 0.5f) { t += Time.deltaTime; SetFlash(peak * 0.25f * (1f - t / 0.5f)); yield return null; }
            SetFlash(0f);

            // donder: verder weg = later en zachter
            float distance = Random.Range(0.8f, 3.5f);
            yield return new WaitForSeconds(distance);
            if (thunderSource != null && thunderClip != null)
            {
                float vol = Mathf.Lerp(0.4f, 0.14f, (distance - 0.8f) / 2.7f);
                if (_doctorSpeaking) vol *= 0.45f;
                thunderSource.PlayOneShot(thunderClip, vol);
            }
        }

        private void SetFlash(float k)
        {
            if (lightning != null) lightning.intensity = _lightBase + k;
            RenderSettings.ambientSkyColor = _ambSky + new Color(0.06f, 0.07f, 0.09f) * k;
            if (_skyMat != null) _skyMat.SetColor(BaseColorId, Color.Lerp(_skyBase, new Color(0.75f, 0.8f, 1f), Mathf.Clamp01(k / 3.2f)));
        }

        // =====================================================================
        // Testmenu (desktop)
        // =====================================================================

        private void TestMenu()
        {
            if (PlayerRigSelector.IsVR) return;
            if (Input.GetKeyDown(KeyCode.Tab)) _menu = !_menu;
            if (!_menu) return;
            if (Input.GetKeyDown(KeyCode.Alpha1)) SceneFlow.LoadHospital();
            if (Input.GetKeyDown(KeyCode.Alpha2)) _skipSpeech = true;
            if (Input.GetKeyDown(KeyCode.Alpha3) && monitor != null) monitor.Flatline();
            if (Input.GetKeyDown(KeyCode.Alpha4)) { SceneFlow.ResetSession(); SceneFlow.ReloadIrl(); }
        }

        private void OnGUI()
        {
            if (PlayerRigSelector.IsVR) return;
            if (!_menu)
            {
                GUI.Label(new Rect(10, 8, 300, 22), "<color=#ffffffaa>[Tab] testmenu</color>");
                return;
            }
            GUILayout.BeginArea(new Rect(10, 10, 360, 140), GUI.skin.box);
            GUILayout.Label("<b>ONCOLOGIE – Ziekenhuis test</b>");
            GUILayout.Label("1 = ziekenhuis opnieuw    2 = dokter overslaan");
            GUILayout.Label("3 = vlakke lijn               4 = keuken herstarten");
            GUILayout.Label(doctorClip != null ? "Opname dokter: " + doctorClip.name : "<color=orange>Nog geen opname van de dokter</color>");
            GUILayout.EndArea();
        }
    }
}
