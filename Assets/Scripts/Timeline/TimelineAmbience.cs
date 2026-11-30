using System.Collections;
using System.Collections.Generic;
using Oncologie.IRL;
using UnityEngine;

namespace Oncologie.Timeline
{
    /// <summary>
    /// Wat er rondom de draad in het donker zweeft, zodat de zwarte kamer geen lege ruimte is:
    ///  - HERINNERINGEN: kleine gouden voorwerpen uit Luc's leven (tas koffie, envelop, foto, voetbal, cadeautje,
    ///    kaarsje, klokje, fietswiel) die traag ronddrijven, boven, onder, naast en achter de speler;
    ///  - ANDERE DRADEN: verre, flauwe levensdraden van andere mensen op alle hoogtes en dieptes;
    ///  - DE KLOK: een grote klok waar je onderdoor schuift. Tikt; stopt in het slechte einde.
    /// Alles hangt aan de wereld en schuift dus mee voorbij met de tijd.
    /// </summary>
    public class TimelineAmbience : MonoBehaviour
    {
        private class Memory
        {
            public Transform t;
            public Material mat;
            public Vector3 basePos, axis;
            public float phase, spin, bob, alpha;
            public bool falling;
        }

        private class FarThread
        {
            public List<Vector3> pts;
            public Mesh mesh;
            public Material mat;
            public float radius;
        }

        private readonly List<Memory> _memories = new List<Memory>();
        private readonly List<FarThread> _threads = new List<FarThread>();
        private Transform _clock, _secondHand, _minuteHand;
        private Material _clockMat;
        private bool _clockRunning = true;
        private float _clockAngle;
        private System.Random _rng;
        private Transform _world;

        public Transform Clock => _clock;

        private static readonly Color Gold = new Color(1f, 0.74f, 0.32f);
        private static readonly Color Ash = new Color(0.22f, 0.2f, 0.19f);

        private float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        public void Build(Transform world)
        {
            _rng = new System.Random(57);
            _world = world;

            // ---- herinneringen rondom (niet op het pad zelf)
            for (int i = 0; i < 54; i++)
            {
                float side = _rng.Next(2) == 0 ? -1f : 1f;
                float x = side * R(1.9f, 12f), y = R(-2f, 7f), z = R(-14f, 58f);
                if (Mathf.Abs(x) < 3f && y > -0.6f && y < 2.4f) y = R(2.6f, 4.8f);
                AddMemory(world, i % 8, new Vector3(x, y, z), R(0.9f, 1.7f));
            }
            // een paar vlakbij, zodat je ook naast je iets ziet
            AddMemory(world, 0, new Vector3(-1.6f, 1.5f, 0.8f), 1f);
            AddMemory(world, 3, new Vector3(1.9f, 2.3f, -1.2f), 1.1f);
            AddMemory(world, 2, new Vector3(-2.2f, 0.4f, -2.5f), 1.3f);
            AddMemory(world, 5, new Vector3(1.4f, 2.6f, 2.5f), 1f);

            // ---- verre draden van andere mensen
            for (int i = 0; i < 10; i++)
            {
                float side = _rng.Next(2) == 0 ? -1f : 1f;
                float x0 = side * R(6f, 22f), y0 = R(-6f, 11f), amp = R(0.4f, 2.2f), ph = R(0f, 6f);
                var pts = new List<Vector3>();
                for (float z = -30f; z <= 80f; z += 2f)
                    pts.Add(new Vector3(x0 + amp * Mathf.Sin(z * 0.07f + ph), y0 + amp * 0.5f * Mathf.Cos(z * 0.05f + ph), z));
                var go = new GameObject("Andere draad " + i);
                go.transform.SetParent(world, false);
                var mesh = new Mesh { name = "AndereDraad" };
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mat = new Material(Resources.Load<Shader>("IRL/Thread"));
                bool gold = _rng.NextDouble() < 0.35;
                mat.SetColor("_ColorA", gold ? new Color(1f, 0.7f, 0.3f) : new Color(1f, 0.15f, 0.1f));
                mat.SetFloat("_Alpha", R(0.12f, 0.24f));
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var ft = new FarThread { pts = pts, mesh = mesh, mat = mat, radius = R(0.02f, 0.035f) };
                MeshFactory.Tube(pts, ft.radius, 5, pts.Count * 2, 1f, mesh);
                _threads.Add(ft);
            }

            // ---- de grote klok, schuin boven het pad
            _clock = new GameObject("Grote klok").transform;
            _clock.SetParent(world, false);
            _clock.localPosition = new Vector3(-3.5f, 7.5f, 20f);
            _clock.localRotation = Quaternion.Euler(-25f, 15f, 0f);
            _clockMat = HoloMat(Gold, 0.3f, 0.45f);
            var face = new GameObject("Wijzerplaat");
            face.transform.SetParent(_clock, false);
            face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            face.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(2.3f, 2.45f, 72);
            face.AddComponent<MeshRenderer>().sharedMaterial = _clockMat;
            for (int h = 0; h < 12; h++)
            {
                float a = h * 30f * Mathf.Deg2Rad;
                var tick = Part(PrimitiveType.Cube, _clock, new Vector3(Mathf.Sin(a) * 2.05f, Mathf.Cos(a) * 2.05f, 0f), h % 3 == 0 ? new Vector3(0.1f, 0.35f, 0.04f) : new Vector3(0.05f, 0.2f, 0.03f), _clockMat);
                tick.localRotation = Quaternion.Euler(0f, 0f, -h * 30f);
            }
            _minuteHand = Hand(_clock, 1.6f, 0.1f);
            _secondHand = Hand(_clock, 1.95f, 0.035f);
            _minuteHand.localRotation = Quaternion.Euler(0f, 0f, -50f);
        }

        private Transform Hand(Transform parent, float length, float width)
        {
            var pivot = new GameObject("Wijzer").transform;
            pivot.SetParent(parent, false);
            Part(PrimitiveType.Cube, pivot, new Vector3(0f, length * 0.5f, -0.03f), new Vector3(width, length, 0.03f), _clockMat);
            return pivot;
        }

        private static Material HoloMat(Color c, float fill, float alpha)
        {
            var m = new Material(Resources.Load<Shader>("IRL/Hologram"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Fill", fill);
            m.SetFloat("_Lines", 0f);
            m.SetFloat("_ScanY", -100f);
            m.SetFloat("_Alpha", alpha);
            return m;
        }

        private static Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private static Transform RingPart(Transform parent, float inner, float outer, Material mat, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("Ring");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(inner, outer, 40);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        /// <summary>0 tas koffie · 1 envelop · 2 fotolijst · 3 voetbal · 4 cadeautje · 5 kaarsje · 6 klokje · 7 fietswiel</summary>
        private void AddMemory(Transform world, int kind, Vector3 pos, float scale)
        {
            var root = new GameObject("Herinnering").transform;
            root.SetParent(world, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(R(0f, 360f), R(0f, 360f), R(0f, 360f));
            root.localScale = Vector3.one * scale;
            float alpha = R(0.3f, 0.55f);
            var mat = HoloMat(Gold, 0.22f, alpha);
            var up = Quaternion.Euler(90f, 0f, 0f);
            switch (kind)
            {
                case 0: // tas koffie
                    Part(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.09f, 0.055f, 0.09f), mat);
                    RingPart(root, 0.025f, 0.04f, mat, new Vector3(0.065f, 0f, 0f), up);
                    break;
                case 1: // envelop
                    Part(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.3f, 0.2f, 0.01f), mat);
                    Part(PrimitiveType.Cube, root, new Vector3(-0.07f, 0.04f, -0.008f), new Vector3(0.18f, 0.008f, 0.004f), mat, Quaternion.Euler(0, 0, -33f));
                    Part(PrimitiveType.Cube, root, new Vector3(0.07f, 0.04f, -0.008f), new Vector3(0.18f, 0.008f, 0.004f), mat, Quaternion.Euler(0, 0, 33f));
                    break;
                case 2: // fotolijst
                    Part(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.3f, 0.22f, 0.015f), mat);
                    Part(PrimitiveType.Cube, root, new Vector3(0f, 0f, -0.01f), new Vector3(0.22f, 0.15f, 0.005f), mat);
                    break;
                case 3: // voetbal (Marc en Luc speelden veertig jaar samen)
                    Part(PrimitiveType.Sphere, root, Vector3.zero, Vector3.one * 0.22f, mat);
                    break;
                case 4: // cadeautje
                    Part(PrimitiveType.Cube, root, Vector3.zero, Vector3.one * 0.2f, mat);
                    Part(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.21f, 0.21f, 0.04f), mat);
                    Part(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.04f, 0.21f, 0.21f), mat);
                    break;
                case 5: // kaarsje
                    Part(PrimitiveType.Cylinder, root, Vector3.zero, new Vector3(0.035f, 0.08f, 0.035f), mat);
                    Part(PrimitiveType.Sphere, root, new Vector3(0f, 0.11f, 0f), new Vector3(0.04f, 0.06f, 0.04f), HoloMat(new Color(1f, 0.6f, 0.25f), 0.9f, 0.9f));
                    break;
                case 6: // klokje
                    RingPart(root, 0.11f, 0.13f, mat, Vector3.zero, up);
                    Part(PrimitiveType.Cube, root, new Vector3(0f, 0.035f, 0f), new Vector3(0.012f, 0.07f, 0.01f), mat);
                    Part(PrimitiveType.Cube, root, new Vector3(0.04f, 0f, 0f), new Vector3(0.09f, 0.012f, 0.01f), mat);
                    break;
                default: // fietswiel
                    RingPart(root, 0.3f, 0.33f, mat, Vector3.zero, up);
                    RingPart(root, 0.03f, 0.05f, mat, Vector3.zero, up);
                    for (int s = 0; s < 4; s++)
                        Part(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.006f, 0.6f, 0.006f), mat, Quaternion.Euler(0f, 0f, s * 45f));
                    break;
            }
            _memories.Add(new Memory
            {
                t = root, mat = mat, basePos = pos, alpha = alpha,
                axis = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)).normalized,
                phase = R(0f, 6.28f), spin = R(4f, 14f), bob = R(0.05f, 0.18f)
            });
        }

        private void Update()
        {
            float t = Time.time;
            foreach (var m in _memories)
            {
                if (m.t == null || m.falling || !m.t.gameObject.activeSelf) continue;
                m.t.localPosition = new Vector3(m.basePos.x, m.basePos.y + Mathf.Sin(t * 0.4f + m.phase) * m.bob, m.basePos.z);
                m.t.Rotate(m.axis, m.spin * Time.deltaTime, Space.Self);
            }
            if (_clock != null && _clockRunning)
            {
                _clockAngle += Time.deltaTime * 6f;
                _secondHand.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Floor(_clockAngle / 6f) * 6f);
                _minuteHand.localRotation = Quaternion.Euler(0f, 0f, -50f - _clockAngle / 60f);
            }
        }

        // ---------------------------------------------------------------- reacties op het verhaal

        /// <summary>Alles samen laten verschijnen/verdwijnen (proloog/finale).</summary>
        public IEnumerator FadeAll(float from, float to, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                Apply(Mathf.Lerp(from, to, t / duration));
                yield return null;
            }
            Apply(to);
        }

        private void Apply(float k)
        {
            foreach (var m in _memories) m.mat.SetFloat("_Alpha", m.alpha * k);
            foreach (var f in _threads) f.mat.SetFloat("_Alpha", 0.18f * k);
            _clockMat.SetFloat("_Alpha", 0.45f * k);
        }

        /// <summary>Slecht einde: alles na de breuk valt weg in het donker, alles ervoor wordt grijs. De klok stopt en valt.</summary>
        public IEnumerator FutureFallsAway(float breakZ)
        {
            _clockRunning = false;
            StartCoroutine(Fall(_clock, _clockMat, 4f));
            foreach (var m in _memories)
            {
                if (m.basePos.z > breakZ) { m.falling = true; StartCoroutine(Fall(m.t, m.mat, R(2f, 4.5f))); }
                else StartCoroutine(Tint(m.mat, Ash, 3f));
            }
            yield return new WaitForSeconds(4.5f);
        }

        /// <summary>Goed einde: de herinneringen gloeien op.</summary>
        public IEnumerator Brighten()
        {
            float t = 0f;
            while (t < 3f)
            {
                t += Time.deltaTime;
                float k = t / 3f;
                foreach (var m in _memories) m.mat.SetFloat("_Alpha", Mathf.Lerp(m.alpha, Mathf.Min(0.85f, m.alpha * 1.8f), k));
                yield return null;
            }
        }

        /// <summary>Slecht einde: ver weg knappen ook een paar draden van andere mensen, geluidloos bijna.</summary>
        public IEnumerator SnapOtherThreads(float nowZ, TimelineAudio sound, int count)
        {
            var order = new List<int>();
            for (int i = 0; i < _threads.Count; i++) order.Add(i);
            for (int n = 0; n < count && order.Count > 0; n++)
            {
                int k = order[_rng.Next(order.Count)];
                order.Remove(k);
                var f = _threads[k];
                float cut = nowZ + R(5f, 18f);
                var kept = f.pts.FindAll(p => p.z < cut);
                if (kept.Count >= 2)
                {
                    MeshFactory.Tube(kept, f.radius, 5, kept.Count * 2, 1f, f.mesh);
                    var wpos = _world.TransformPoint(kept[kept.Count - 1]);
                    Fx.Burst(wpos, 40, new Color(1f, 0.5f, 0.2f), 1.2f, 0.06f, 0.4f, 0.05f, 1.4f);
                    if (sound != null) sound.PlayAt(Synth.Sound.Snap, wpos, 0.25f, 0.7f, 3f, 60f);
                }
                yield return new WaitForSeconds(R(1.2f, 2.5f));
            }
        }

        private static IEnumerator Fall(Transform tr, Material mat, float duration)
        {
            if (tr == null) yield break;
            Vector3 p0 = tr.localPosition;
            float t = 0f, a0 = mat.GetFloat("_Alpha");
            while (t < duration)
            {
                t += Time.deltaTime;
                tr.localPosition = p0 + Vector3.down * (0.9f * t * t);
                mat.SetFloat("_Alpha", a0 * (1f - t / duration));
                yield return null;
            }
            tr.gameObject.SetActive(false);
        }

        private static IEnumerator Tint(Material mat, Color to, float duration)
        {
            Color from = mat.GetColor("_BaseColor");
            float t = 0f;
            while (t < duration) { t += Time.deltaTime; mat.SetColor("_BaseColor", Color.Lerp(from, to, t / duration)); yield return null; }
        }
    }
}
