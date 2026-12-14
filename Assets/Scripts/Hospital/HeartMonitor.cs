using Oncologie.IRL;
using UnityEngine;
using UnityEngine.UI;

namespace Oncologie.Hospital
{
    /// <summary>
    /// Hartmonitor naast het bed: een groene ECG-lijn die over het scherm loopt, met bij elke slag de piep.
    /// Lijn en cijfers worden runtime op het scherm getekend (scherm = deze transform, lokaal X/Y, naar -Z kijkend
    /// zoals een Quad). Flatline() zet de lijn plat met een aanhoudende toon.
    /// </summary>
    public class HeartMonitor : MonoBehaviour
    {
        [Header("Scherm (lokale maten in meter)")]
        public Vector2 screenSize = new Vector2(0.36f, 0.24f);

        [Header("Hart")]
        [Range(30, 120)] public float bpm = 64f;
        [Tooltip("Kleine onregelmatigheid tussen de slagen (seconden).")]
        public float jitter = 0.04f;
        public float sweepSeconds = 3.2f;

        [Header("Geluid")]
        public AudioSource source;
        public AudioClip beepClip;
        public AudioClip flatlineClip;
        [Range(0, 1)] public float beepVolume = 0.35f;

        [Header("Licht")]
        public Light glow;

        private const int Points = 180;
        private static readonly Color Green = new Color(0.35f, 1f, 0.55f);
        private LineRenderer _line;
        private readonly float[] _buffer = new float[Points];
        private float _sinceBeat, _nextBeat, _sampleAcc, _glowBase;
        private int _head;
        private bool _flat;
        private Text _hr, _spo2;
        private int _shownHr;

        private void Awake()
        {
            if (beepClip == null) beepClip = HospitalSynth.CreateClip(HospitalSynth.Sound.Beep);
            if (flatlineClip == null) flatlineClip = HospitalSynth.CreateClip(HospitalSynth.Sound.Flatline);
            if (glow != null) _glowBase = glow.intensity;
            BuildTrace();
            BuildNumbers();
            _nextBeat = 60f / bpm;
        }

        private void BuildTrace()
        {
            var go = new GameObject("ECG_Lijn");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            _line = go.AddComponent<LineRenderer>();
            _line.useWorldSpace = false;
            _line.positionCount = Points;
            _line.widthMultiplier = 0.0035f;
            _line.numCapVertices = 2;
            _line.material = WorldUI.Unlit(Green, false);
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            for (int i = 0; i < Points; i++) _buffer[i] = 0f;
            UpdateLine();
        }

        private void BuildNumbers()
        {
            // Kleine cijfers rechts bovenaan het scherm (HR en SpO2), zoals op een echte monitor
            var canvas = WorldUI.CreateCanvas("Monitor_Cijfers", transform, new Vector2(360, 240), screenSize.x / 360f);
            canvas.transform.localPosition = new Vector3(0f, 0f, -0.003f);
            canvas.transform.localRotation = Quaternion.identity;
            var root = canvas.transform;
            _hr = WorldUI.AddText(root, "64", 34, Green, TextAnchor.UpperRight, new Vector2(0.6f, 0.62f), new Vector2(0.97f, 0.97f), default, default, FontStyle.Bold);
            WorldUI.AddText(root, "HR", 14, Green, TextAnchor.UpperLeft, new Vector2(0.62f, 0.62f), new Vector2(0.8f, 0.95f));
            var cyan = new Color(0.45f, 0.85f, 1f);
            _spo2 = WorldUI.AddText(root, "93", 26, cyan, TextAnchor.LowerRight, new Vector2(0.6f, 0.04f), new Vector2(0.97f, 0.36f), default, default, FontStyle.Bold);
            WorldUI.AddText(root, "SpO2", 13, cyan, TextAnchor.LowerLeft, new Vector2(0.62f, 0.06f), new Vector2(0.82f, 0.3f));
        }

        /// <summary>De lijn valt stil: geen slagen meer, aanhoudende toon.</summary>
        public void Flatline()
        {
            if (_flat) return;
            _flat = true;
            if (_hr != null) _hr.text = "0";
            if (_spo2 != null) _spo2.text = "--";
            if (source != null && flatlineClip != null) source.PlayOneShot(flatlineClip, beepVolume * 0.9f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _sinceBeat += dt;

            if (!_flat && _sinceBeat >= _nextBeat)
            {
                _sinceBeat = 0f;
                _nextBeat = Mathf.Max(0.3f, 60f / Mathf.Max(1f, bpm) + Random.Range(-jitter, jitter));
                if (source != null && beepClip != null) source.PlayOneShot(beepClip, beepVolume);
                int hr = Mathf.RoundToInt(bpm + Random.Range(-1.5f, 1.5f));
                if (_hr != null && hr != _shownHr) { _hr.text = hr.ToString(); _shownHr = hr; }
            }

            // ECG-lijn: een schrijfkop loopt van links naar rechts
            float samplesPerSec = Points / Mathf.Max(0.5f, sweepSeconds);
            _sampleAcc += dt * samplesPerSec;
            bool changed = false;
            while (_sampleAcc >= 1f)
            {
                _sampleAcc -= 1f;
                _head = (_head + 1) % Points;
                float back = _sampleAcc / samplesPerSec; // tijd sinds de slag voor dit sample
                _buffer[_head] = _flat ? Noise() : Ecg(_sinceBeat - back) + Noise();
                changed = true;
            }
            if (changed) UpdateLine();

            if (glow != null)
            {
                float pulse = _flat ? 0f : Mathf.Exp(-_sinceBeat * 9f) * 0.35f;
                glow.intensity = _glowBase * (1f + pulse);
            }
        }

        private static float Noise() => Random.Range(-0.015f, 0.015f);

        /// <summary>Vorm van één hartslag (P, QRS, T), t = seconden sinds de slag.</summary>
        private static float Ecg(float t)
        {
            float v = 0f;
            v += 0.12f * Gauss(t, 0.06f, 0.025f);  // P
            v -= 0.12f * Gauss(t, 0.15f, 0.008f);  // Q
            v += 1.00f * Gauss(t, 0.17f, 0.010f);  // R
            v -= 0.28f * Gauss(t, 0.195f, 0.010f); // S
            v += 0.25f * Gauss(t, 0.40f, 0.045f);  // T
            return v;
        }

        private static float Gauss(float t, float mu, float sigma)
        {
            float x = (t - mu) / sigma;
            return Mathf.Exp(-0.5f * x * x);
        }

        private void UpdateLine()
        {
            // Links 62% van het scherm is de lijn; rechts staan de cijfers
            float w = screenSize.x * 0.58f, x0 = -screenSize.x * 0.46f;
            float h = screenSize.y * 0.36f, y0 = -screenSize.y * 0.12f;
            for (int i = 0; i < Points; i++)
            {
                // Sweep: het punt net voor de schrijfkop toont het nieuwste sample, daarna een klein gaatje (vlak)
                int age = (_head - i + Points) % Points;
                float v = age > Points - 5 ? 0f : _buffer[i];
                _line.SetPosition(i, new Vector3(x0 + w * i / (Points - 1f), y0 + v * h, 0f));
            }
        }
    }
}
