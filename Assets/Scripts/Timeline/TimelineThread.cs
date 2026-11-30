using System;
using System.Collections;
using System.Collections.Generic;
using Oncologie.IRL;
using UnityEngine;

namespace Oncologie.Timeline
{
    /// <summary>
    /// De levensdraad van Luc. Volgt een pad in "jaren" (t = 0 is nu, 1 = een jaar later, ...), in de zwarte kamer
    /// een ring rondom de speler. Met een kort lijntje aan de pols/hand van de speler geknoopt, op het punt "nu".
    /// Kan trillen, van kleur veranderen, groeien, knappen en op het einde verder spiralen (extra punten).
    /// </summary>
    public class TimelineThread : MonoBehaviour
    {
        public float radius = 0.014f;
        public float step = 0.08f; // jaren tussen twee controlepunten

        private Func<float, Vector3> _path;
        private Material _mat;
        private Mesh _mainMesh, _tailMesh, _tetherMesh;
        private Transform _tail, _tetherGo;
        private readonly List<Vector3> _pts = new List<Vector3>();
        private readonly List<Vector3> _tailPts = new List<Vector3>();
        private float _start, _end;
        private List<Vector3> _extra;
        private bool _broken, _dirty = true;
        private float _breakT, _tremble;

        public Transform Hand { get; set; }
        public float NowT { get; set; }
        public Color Color { get; private set; }
        public float End => _end;

        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        public void Init(Func<float, Vector3> path, float start, float end, Color color, float fill = 0.85f)
        {
            _path = path; _start = start; _end = end;
            _mat = new Material(Resources.Load<Shader>("IRL/Hologram")) { name = "M_Thread (runtime)" };
            _mat.SetFloat("_Fill", fill);
            _mat.SetFloat("_RimPower", 1.2f);
            _mat.SetFloat("_Lines", 0f);
            _mat.SetFloat("_ScanY", -100f);
            SetColor(color);
            _mainMesh = MakeRenderer("Draad", transform, out _);
            _tailMesh = MakeRenderer("Draad_Staart", transform, out _tail);
            _tail.gameObject.SetActive(false);
            _tetherMesh = MakeRenderer("Draad_Pols", null, out _tetherGo);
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

        public Vector3 PointAt(float t) => _path(t);
        public Vector3 WorldAt(float t) => transform.TransformPoint(_path(t));

        public void SetColor(Color c) { Color = c; if (_mat != null) _mat.SetColor(ColorId, c); }
        public void SetAlpha(float a) { if (_mat != null) _mat.SetFloat(AlphaId, a); }
        public void SetEnd(float t) { _end = t; _dirty = true; }
        public void SetTremble(float amount) { _tremble = amount; _dirty = true; }
        public void SetExtra(List<Vector3> localPoints) { _extra = localPoints; _dirty = true; }
        public void HideTether() { Hand = null; }

        public IEnumerator ColorTo(Color to, float duration)
        {
            Color from = Color;
            float t = 0f;
            while (t < duration) { t += Time.deltaTime; SetColor(Color.Lerp(from, to, t / duration)); yield return null; }
            SetColor(to);
        }

        public IEnumerator GrowTo(float t1, float duration)
        {
            float from = _end, t = 0f;
            while (t < duration) { t += Time.deltaTime; SetEnd(Mathf.Lerp(from, t1, Mathf.SmoothStep(0, 1, t / duration))); yield return null; }
            SetEnd(t1);
        }

        /// <summary>Knapt bij jaar <paramref name="atT"/>: beide uiteinden zwiepen weg, de rest zakt door en dooft.</summary>
        public IEnumerator Snap(float atT, Color brokenColor)
        {
            _broken = true;
            _breakT = atT;
            _tail.gameObject.SetActive(true);
            float t = 0f;
            Color from = Color;
            while (t < 2.6f)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / 2.6f);
                float whip = Mathf.Exp(-t * 2.2f) * Mathf.Sin(t * 14f);
                BuildBroken(whip, Mathf.SmoothStep(0, 1, k));
                SetColor(Color.Lerp(from, brokenColor, Mathf.Clamp01(k * 1.5f)));
                yield return null;
            }
            BuildBroken(0f, 1f);
        }

        private Vector3 Outward(Vector3 p) { var r = new Vector3(p.x, 0f, p.z); return r.sqrMagnitude > 1e-4f ? r.normalized : Vector3.forward; }

        private void BuildBroken(float whip, float sag)
        {
            _pts.Clear();
            for (float t = _start; t < _breakT - 0.001f; t += step) _pts.Add(_path(t));
            Vector3 a = _path(_breakT);
            _pts.Add(a + Outward(a) * (0.35f * whip) + Vector3.down * (0.6f * sag + 0.15f * whip));
            Tube(_pts, _mainMesh, radius);

            _tailPts.Clear();
            Vector3 b = _path(_breakT);
            _tailPts.Add(b - Outward(b) * (0.35f * whip) + Vector3.down * (0.75f * sag - 0.2f * whip));
            for (float t = _breakT + step; t <= _end; t += step)
            {
                float droop = sag * 0.45f * Mathf.Exp(-(t - _breakT) * 0.9f);
                _tailPts.Add(_path(t) + Vector3.down * droop);
            }
            if (_tailPts.Count < 2) _tailPts.Add(_path(_end));
            Tube(_tailPts, _tailMesh, radius * 0.85f);
        }

        private static void Tube(List<Vector3> pts, Mesh mesh, float r)
        {
            if (pts.Count < 2) { mesh.Clear(); return; }
            MeshFactory.Tube(pts, r, 6, Mathf.Clamp(pts.Count * 2, 8, 640), 1f, mesh);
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
            _pts.Clear();
            float tt = Time.time;
            for (float t = _start; t < _end; t += step)
            {
                Vector3 p = _path(t);
                if (_tremble > 0f)
                {
                    float near = Mathf.Exp(-Mathf.Abs(t - NowT - 0.6f) * 0.8f);
                    p += new Vector3(Mathf.Sin(tt * 37f + t * 9f), Mathf.Sin(tt * 29f + t * 7f), Mathf.Sin(tt * 31f + t * 5f)) * _tremble * near;
                }
                _pts.Add(p);
            }
            _pts.Add(_path(_end));
            if (_extra != null) _pts.AddRange(_extra);
            Tube(_pts, _mainMesh, radius);
        }

        private void UpdateTether()
        {
            if (Hand == null) { _tetherGo.gameObject.SetActive(false); return; }
            _tetherGo.gameObject.SetActive(true);
            Vector3 a = Hand.position;
            Vector3 b = WorldAt(NowT);
            Vector3 mid = Vector3.Lerp(a, b, 0.5f) + Vector3.down * 0.15f;
            var pts = new List<Vector3> { a, Vector3.Lerp(a, mid, 0.6f), mid, b };
            MeshFactory.Tube(pts, radius * 0.7f, 6, 16, 1f, _tetherMesh);
        }

        private void OnDestroy()
        {
            if (_tetherGo != null) Destroy(_tetherGo.gameObject);
            if (_mat != null) Destroy(_mat);
        }
    }
}
