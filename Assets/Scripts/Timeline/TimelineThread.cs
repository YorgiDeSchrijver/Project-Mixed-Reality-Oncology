using System.Collections;
using System.Collections.Generic;
using Oncologie.IRL;
using UnityEngine;

namespace Oncologie.Timeline
{
    /// <summary>
    /// De rode levensdraad van Luc: een lijn links naast de speler die vooruit de duisternis in loopt (+Z = toekomst).
    /// Hangt aan de wereld (die naar de speler toe schuift) en is met een kort lijntje aan de pols van de speler geknoopt.
    ///
    /// Met de Thread-shader kan een "golf" over de draad lopen (Wave): goud dat zich verspreidt (goed einde) of een
    /// smeulend lontje dat terug naar de speler brandt en as achterlaat (slecht einde). Kan trillen, knappen
    /// (het losse stuk valt weg in het donker) en op het einde rond een kaars omhoog klimmen.
    /// </summary>
    public class TimelineThread : MonoBehaviour
    {
        public float x = -0.55f;
        public float y = 1.0f;
        public float startZ = -25f;
        public float radius = 0.013f;

        private Material _mat, _tailMat, _tetherMat;
        private Mesh _mainMesh, _tailMesh, _tetherMesh;
        private Transform _tail, _tetherGo;
        private readonly List<Vector3> _pts = new List<Vector3>();
        private readonly List<float> _ptZ = new List<float>();
        private readonly List<Vector3> _tailPts = new List<Vector3>();
        private float _endZ = 40f;
        private List<Vector3> _extra;
        private bool _broken, _dirty = true;
        private float _breakZ, _tremble;

        public Transform Hand { get; set; }
        /// <summary>Waar de speler "nu" staat (lokale z).</summary>
        public float NowZ { get; set; }
        public float EndZ => _endZ;
        public bool Broken => _broken;

        private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        private static readonly int EdgeId = Shader.PropertyToID("_EdgeColor");
        private static readonly int OriginId = Shader.PropertyToID("_Origin");
        private static readonly int ReachId = Shader.PropertyToID("_Reach");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        public void Init(Color color, float endZ)
        {
            _endZ = endZ;
            var shader = Resources.Load<Shader>("IRL/Thread");
            _mat = new Material(shader) { name = "M_Draad (runtime)" };
            _mat.SetColor(ColorAId, color);
            _tailMat = new Material(_mat) { name = "M_Draad_Staart (runtime)" };
            _tetherMat = new Material(_mat) { name = "M_Draad_Pols (runtime)" };

            _mainMesh = MakeRenderer("Draad", transform, _mat, out _);
            _tailMesh = MakeRenderer("Draad_Staart", transform, _tailMat, out _tail);
            _tail.gameObject.SetActive(false);
            _tetherMesh = MakeRenderer("Draad_Pols", null, _tetherMat, out _tetherGo);
            _dirty = true;
        }

        private static Mesh MakeRenderer(string name, Transform parent, Material mat, out Transform t)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            t = go.transform;
            return mesh;
        }

        public Vector3 PointAt(float z) => new Vector3(x + 0.05f * Mathf.Sin(z * 0.45f), y + 0.06f * Mathf.Sin(z * 0.31f + 1f), z);
        public Vector3 WorldAt(float z) => transform.TransformPoint(PointAt(z));

        public void SetColor(Color c)
        {
            _mat.SetColor(ColorAId, c); _tailMat.SetColor(ColorAId, c); _tetherMat.SetColor(ColorAId, c);
        }

        public void SetAlpha(float a)
        {
            _mat.SetFloat(AlphaId, a); _tailMat.SetFloat(AlphaId, a); _tetherMat.SetFloat(AlphaId, a);
        }

        public void SetEnd(float z) { _endZ = z; _dirty = true; }
        public void SetTremble(float amount) { _tremble = amount; _dirty = true; }
        public void SetExtra(List<Vector3> localPoints) { _extra = localPoints; _dirty = true; }
        public void HideTether() { Hand = null; }

        public IEnumerator GrowTo(float z, float duration)
        {
            float from = _endZ, t = 0f;
            while (t < duration) { t += Time.deltaTime; SetEnd(Mathf.Lerp(from, z, Mathf.SmoothStep(0f, 1f, t / duration))); yield return null; }
            SetEnd(z);
        }

        // ---------------------------------------------------------------- de golf (goud / lontje)

        /// <summary>Plaats langs de hoofddraad (0..1, uv.y van de buis) die bij een z hoort.</summary>
        public float UvAt(float z)
        {
            int n = _ptZ.Count;
            if (n < 2) return 0f;
            if (z <= _ptZ[0]) return 0f;
            for (int i = 1; i < n; i++)
                if (z <= _ptZ[i])
                {
                    float f = Mathf.InverseLerp(_ptZ[i - 1], _ptZ[i], z);
                    return (i - 1 + f) / (n - 1);
                }
            return 1f;
        }

        public void SetWave(Color target, Color edge, float originUv, float reach)
        {
            // alleen de hoofddraad: het polslijntje heeft zijn eigen uv en wordt apart afgehandeld (Settle/FadeTether)
            _mat.SetColor(ColorBId, target); _mat.SetColor(EdgeId, edge);
            _mat.SetFloat(OriginId, originUv); _mat.SetFloat(ReachId, reach);
        }

        /// <summary>Laat de golf vanaf <paramref name="fromZ"/> zich uitbreiden tot <paramref name="toReach"/> (uv-afstand).</summary>
        public IEnumerator Wave(Color target, Color edge, float fromZ, float toReach, float duration)
        {
            float origin = UvAt(fromZ), t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                SetWave(target, edge, origin, Mathf.Lerp(0.0001f, toReach, Mathf.SmoothStep(0f, 1f, t / duration)));
                yield return null;
            }
            SetWave(target, edge, origin, toReach);
        }

        /// <summary>Kleurt de hele draad (ook het polslijntje) definitief naar een kleur, zonder golf.</summary>
        public void Settle(Color c)
        {
            SetColor(c);
            foreach (var m in new[] { _mat, _tailMat, _tetherMat }) m.SetFloat(ReachId, 0f);
        }

        public IEnumerator FadeTether(float duration)
        {
            float t = 0f;
            while (t < duration) { t += Time.deltaTime; _tetherMat.SetFloat(AlphaId, 1f - t / duration); yield return null; }
            Hand = null;
        }

        // ---------------------------------------------------------------- knappen

        /// <summary>
        /// De draad knapt bij <paramref name="atZ"/>: het eind aan jouw kant zwiept terug en krult naar beneden,
        /// het stuk naar de toekomst zwiept weg en valt dan de diepte in tot het verdwenen is.
        /// </summary>
        public IEnumerator Snap(float atZ)
        {
            _broken = true;
            _breakZ = atZ;
            _tail.gameObject.SetActive(true);
            float t = 0f;
            const float dur = 3.2f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float whip = Mathf.Exp(-t * 2.2f) * Mathf.Sin(t * 14f);
                float sag = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.4f));
                float fall = Mathf.Max(0f, t - 0.6f);
                BuildBroken(whip, sag, 1.6f * fall * fall);
                _tailMat.SetFloat(AlphaId, Mathf.Clamp01(1f - (t - 0.8f) / 2.2f));
                yield return null;
            }
            _tail.gameObject.SetActive(false);
            BuildBroken(0f, 1f, 0f);
        }

        /// <summary>Meteen in geknapte toestand (zonder animatie): het eind hangt doorgezakt bij <paramref name="atZ"/>, geen toekomst.</summary>
        public void SetBrokenStatic(float atZ)
        {
            _broken = true;
            _breakZ = atZ;
            _endZ = atZ;
            BuildBroken(0f, 1f, 0f);
            _tail.gameObject.SetActive(false);
        }

        /// <summary>De breuk heelt: het doorgezakte eind komt terug omhoog en de draad groeit weer verder tot <paramref name="endZ"/>.</summary>
        public IEnumerator Repair(float endZ, float duration)
        {
            float lift = duration * 0.45f, t = 0f;
            while (t < lift)
            {
                t += Time.deltaTime;
                BuildBroken(0f, 1f - Mathf.SmoothStep(0f, 1f, t / lift), 0f);
                _tail.gameObject.SetActive(false);
                yield return null;
            }
            _broken = false;
            _endZ = _breakZ;
            _dirty = true;
            yield return GrowTo(endZ, duration - lift);
        }

        private void BuildBroken(float whip, float sag, float drop)
        {
            _pts.Clear(); _ptZ.Clear();
            for (float z = startZ; z < _breakZ - 0.01f; z += 1f) { _pts.Add(PointAt(z)); _ptZ.Add(z); }
            Vector3 endA = PointAt(_breakZ);
            _pts.Add(endA + new Vector3(0.25f * whip, -0.45f * sag - 0.2f * whip, -0.35f * sag));
            _ptZ.Add(_breakZ);
            Tube(_pts, _mainMesh, radius);

            _tailPts.Clear();
            Vector3 startB = PointAt(_breakZ);
            _tailPts.Add(startB + new Vector3(-0.3f * whip, -0.6f * sag + 0.25f * whip - drop, 0.55f * sag));
            for (float z = _breakZ + 1f; z <= _endZ; z += 1f)
            {
                float droop = sag * 0.4f * Mathf.Exp(-(z - _breakZ) * 0.25f);
                _tailPts.Add(PointAt(z) + Vector3.down * (droop + drop * (1f + (z - _breakZ) * 0.08f)));
            }
            if (_tailPts.Count < 2) _tailPts.Add(PointAt(_endZ) + Vector3.down * drop);
            Tube(_tailPts, _tailMesh, radius);
        }

        private static void Tube(List<Vector3> pts, Mesh mesh, float r)
        {
            if (pts.Count < 2) { mesh.Clear(); return; }
            MeshFactory.Tube(pts, r, 6, Mathf.Clamp(pts.Count * 4, 8, 600), 1f, mesh);
        }

        // ---------------------------------------------------------------- per frame

        private void LateUpdate()
        {
            if (_mat == null) return;
            if (!_broken && (_dirty || _tremble > 0.0001f)) RebuildMain();
            UpdateTether();
            _dirty = false;
        }

        private void RebuildMain()
        {
            _pts.Clear(); _ptZ.Clear();
            float tt = Time.time;
            for (float z = startZ; z < _endZ; z += 1f)
            {
                Vector3 p = PointAt(z);
                if (_tremble > 0f)
                {
                    float near = Mathf.Exp(-Mathf.Abs(z - NowZ - 3f) * 0.2f);
                    p += new Vector3(Mathf.Sin(tt * 37f + z * 3f), Mathf.Sin(tt * 29f + z * 2.3f), 0f) * _tremble * near;
                }
                _pts.Add(p); _ptZ.Add(z);
            }
            _pts.Add(PointAt(_endZ)); _ptZ.Add(_endZ);
            if (_extra != null)
                for (int i = 0; i < _extra.Count; i++) { _pts.Add(_extra[i]); _ptZ.Add(_endZ + (i + 1) * 0.05f); }
            Tube(_pts, _mainMesh, radius);
        }

        private void UpdateTether()
        {
            if (Hand == null) { _tetherGo.gameObject.SetActive(false); return; }
            _tetherGo.gameObject.SetActive(true);
            Vector3 a = Hand.position;
            Vector3 b = WorldAt(NowZ + 0.9f);
            Vector3 mid = Vector3.Lerp(a, b, 0.5f) + Vector3.down * 0.12f;
            var pts = new List<Vector3> { a, Vector3.Lerp(a, mid, 0.6f), mid, b };
            MeshFactory.Tube(pts, radius * 0.8f, 6, 16, 1f, _tetherMesh);
        }

        private void OnDestroy()
        {
            if (_tetherGo != null) Destroy(_tetherGo.gameObject);
            if (_mat != null) Destroy(_mat);
            if (_tailMat != null) Destroy(_tailMat);
            if (_tetherMat != null) Destroy(_tetherMat);
        }
    }
}
