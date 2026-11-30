using System.Collections;
using System.Collections.Generic;
using Oncologie.IRL;
using UnityEngine;

namespace Oncologie.Timeline
{
    /// <summary>
    /// De rode levensdraad van Luc. Loopt als een leuning links naast de speler door de tijd (+Z = toekomst).
    /// Hangt aan de wereld (die naar de speler toe schuift) en is met een kort "lijntje" aan de pols/hand van de speler geknoopt.
    /// Kan trillen, van kleur veranderen, knappen en op het einde rond een kaars omhoog spiralen.
    /// </summary>
    public class TimelineThread : MonoBehaviour
    {
        public float x = -0.55f;
        public float y = 1.0f;
        public float startZ = -25f;
        public float radius = 0.012f;

        private Material _mat;
        private Mesh _mainMesh, _tailMesh, _tetherMesh;
        private Transform _tail, _tetherGo;
        private readonly List<Vector3> _main = new List<Vector3>();
        private readonly List<Vector3> _tailPts = new List<Vector3>();
        private float _endZ = 50f;
        private List<Vector3> _extra; // extra punten na het einde (spiraal rond de kaars), lokaal
        private bool _broken;
        private float _breakZ;
        private float _tremble;
        private bool _dirty = true;

        /// <summary>De hand/pols van de speler waar de draad aan vastzit (wereldruimte).</summary>
        public Transform Hand { get; set; }
        /// <summary>Waar de speler "nu" staat op de tijdlijn (lokale z).</summary>
        public float NowZ { get; set; }
        public Color Color { get; private set; }

        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        public void Init(Color color, float endZ)
        {
            _endZ = endZ;
            _mat = new Material(Resources.Load<Shader>("IRL/Hologram")) { name = "M_Thread (runtime)" };
            _mat.SetFloat(FillId, 0.85f);
            _mat.SetFloat("_RimPower", 1.2f);
            _mat.SetFloat("_Lines", 0f);
            _mat.SetFloat("_ScanY", -100f);
            SetColor(color);

            _mainMesh = MakeRenderer("Thread", transform, out _);
            _tailMesh = MakeRenderer("Thread_Tail", transform, out _tail);
            _tail.gameObject.SetActive(false);
            _tetherMesh = MakeRenderer("Thread_Tether", null, out _tetherGo); // wereldruimte, beweegt niet mee met de tijd
            _dirty = true;
        }

        private Mesh MakeRenderer(string name, Transform parent, out Transform t)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            t = go.transform;
            return mesh;
        }

        public Vector3 PointAt(float z)
        {
            return new Vector3(x + 0.05f * Mathf.Sin(z * 0.45f), y + 0.06f * Mathf.Sin(z * 0.31f + 1f), z);
        }

        public void SetColor(Color c)
        {
            Color = c;
            if (_mat != null) _mat.SetColor(ColorId, c);
        }

        public void SetAlpha(float a) { if (_mat != null) _mat.SetFloat(AlphaId, a); }
        public void SetEnd(float z) { _endZ = z; _dirty = true; }
        public float EndZ => _endZ;
        public void SetTremble(float amount) { _tremble = amount; _dirty = true; }
        public void SetExtra(List<Vector3> localPoints) { _extra = localPoints; _dirty = true; }

        public IEnumerator ColorTo(Color to, float duration)
        {
            Color from = Color;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                SetColor(Color.Lerp(from, to, t / duration));
                yield return null;
            }
            SetColor(to);
        }

        public IEnumerator GrowTo(float z, float duration)
        {
            float from = _endZ, t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                SetEnd(Mathf.Lerp(from, z, Mathf.SmoothStep(0, 1, t / duration)));
                yield return null;
            }
            SetEnd(z);
        }

        /// <summary>
        /// De draad knapt bij <paramref name="atZ"/>: beide uiteinden zwiepen weg en zakken door, de draad dooft.
        /// </summary>
        public IEnumerator Snap(float atZ, Color brokenColor)
        {
            _broken = true;
            _breakZ = atZ;
            _tail.gameObject.SetActive(true);
            float t = 0f;
            Color from = Color;
            while (t < 2.6f)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 2.6f);
                // gedempte veer: snel wegzwiepen, uitslingeren, doorzakken
                float whip = Mathf.Exp(-t * 2.2f) * Mathf.Sin(t * 14f);
                float sag = Mathf.SmoothStep(0, 1, k);
                BuildBroken(whip, sag);
                SetColor(Color.Lerp(from, brokenColor, Mathf.Clamp01(k * 1.5f)));
                yield return null;
            }
            BuildBroken(0f, 1f);
        }

        private void BuildBroken(float whip, float sag)
        {
            // Deel A: van het begin tot de breuk; het losse einde krult terug en zakt
            _main.Clear();
            for (float z = startZ; z < _breakZ - 0.01f; z += 1f) _main.Add(PointAt(z));
            Vector3 endA = PointAt(_breakZ);
            _main.Add(endA + new Vector3(0.25f * whip, -0.55f * sag - 0.2f * whip, -0.4f * sag));
            MeshFactory.Tube(_main, radius, 6, _main.Count * 4, 1f, _mainMesh);

            // Deel B: vanaf de breuk naar de toekomst; het begin zwiept vooruit en hangt slap naar beneden
            _tailPts.Clear();
            Vector3 startB = PointAt(_breakZ);
            _tailPts.Add(startB + new Vector3(-0.3f * whip, -0.7f * sag + 0.25f * whip, 0.6f * sag));
            for (float z = _breakZ + 1f; z <= _endZ; z += 1f)
            {
                float droop = sag * 0.35f * Mathf.Exp(-(z - _breakZ) * 0.25f);
                _tailPts.Add(PointAt(z) + Vector3.down * droop);
            }
            if (_tailPts.Count < 2) _tailPts.Add(PointAt(_endZ));
            MeshFactory.Tube(_tailPts, radius, 6, _tailPts.Count * 4, 1f, _tailMesh);
        }

        private void LateUpdate()
        {
            if (_mat == null) return;
            if (!_broken && (_dirty || _tremble > 0.0001f)) RebuildMain();
            UpdateTether();
            _dirty = false;
        }

        private void RebuildMain()
        {
            _main.Clear();
            float tt = Time.time;
            for (float z = startZ; z < _endZ; z += 1f)
            {
                Vector3 p = PointAt(z);
                if (_tremble > 0f)
                {
                    float near = Mathf.Exp(-Mathf.Abs(z - NowZ - 3f) * 0.2f);
                    p += new Vector3(Mathf.Sin(tt * 37f + z * 3f), Mathf.Sin(tt * 29f + z * 2.3f), 0f) * _tremble * near;
                }
                _main.Add(p);
            }
            _main.Add(PointAt(_endZ));
            if (_extra != null) _main.AddRange(_extra);
            if (_main.Count < 2) return;
            MeshFactory.Tube(_main, radius, 6, Mathf.Min(_main.Count * 4, 600), 1f, _mainMesh);
        }

        /// <summary>Het korte lijntje van de hand van de speler naar de draad.</summary>
        private void UpdateTether()
        {
            if (Hand == null) { _tetherGo.gameObject.SetActive(false); return; }
            _tetherGo.gameObject.SetActive(true);
            Vector3 a = Hand.position;
            Vector3 b = transform.TransformPoint(PointAt(NowZ + 0.9f));
            Vector3 mid = Vector3.Lerp(a, b, 0.5f) + Vector3.down * 0.12f;
            var pts = new List<Vector3> { a, Vector3.Lerp(a, mid, 0.6f), mid, b };
            MeshFactory.Tube(pts, radius * 0.8f, 6, 16, 1f, _tetherMesh);
        }

        public void HideTether() { Hand = null; }

        private void OnDestroy()
        {
            if (_tetherGo != null) Destroy(_tetherGo.gameObject);
            if (_mat != null) Destroy(_mat);
        }
    }
}
