using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Oncologie.Timeline
{
    /// <summary>
    /// Een gouden silhouet in de zwarte kamer: Luc's model (Ready Player Me, Humanoid) in een houding,
    /// "gebakken" tot een vaste mesh (geen skinning per frame → goedkoop op Quest) en getekend met de
    /// additieve hologram-shader in goud. Kan oplichten (Ignite) of tot stof uiteenvallen (Crumble).
    /// Onthoudt waar zijn handen en heupen zitten (Anchor), zodat figuren elkaar écht een hand kunnen geven.
    /// Optioneel "live": blijft geanimeerd (bv. zwaaien) met een geluste clip.
    /// </summary>
    public class GoldFigure : MonoBehaviour
    {
        public enum Pose { Stand, Wave, Cheer, Hold, Sit, Reach, HandDown, ReachUp }
        public enum Anchor { LeftHand, RightHand, Hips, Chest }

        public static readonly Color Gold = new Color(1f, 0.72f, 0.28f, 1f);
        public static readonly Color Ash = new Color(0.55f, 0.18f, 0.12f, 1f);

        private Material _mat;
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly Dictionary<Anchor, Vector3> _anchors = new Dictionary<Anchor, Vector3>();
        private Color _color = Gold;
        private float _alpha = 1f;
        private PlayableGraph _graph;
        private AnimationClipPlayable _live;
        private float _liveLength;

        /// <summary>Hoogte (meter) van de figuur na schaling.</summary>
        public float Height { get; private set; }
        /// <summary>Hoogte van het bekken (handig voor een bankje).</summary>
        public float HipHeight => _anchors.TryGetValue(Anchor.Hips, out var h) ? h.y : Height * 0.55f;

        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int ScanId = Shader.PropertyToID("_ScanY");
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int FillId = Shader.PropertyToID("_Fill");

        // ---------------------------------------------------------------- houdingen
        // Spierwaarden van Unity's Humanoid (-1..1), gemeten op het Luc-model:
        // "Arm Down-Up" -0.7 = armen langs het lichaam, +1 = omhoog.
        private static Dictionary<string, float> Base() => new Dictionary<string, float>
        {
            { "Arm Down-Up", -0.7f }, { "Arm Front-Back", 0.2f }, { "Forearm Stretch", 0.85f }, { "Forearm Twist", 0.1f },
            { "Lower Leg Stretch", 1f }, { "Upper Leg Front-Back", 0.6f }, { "Upper Leg In-Out", 0.05f },
        };

        private static Dictionary<string, float> PoseMuscles(Pose pose, out Dictionary<string, float> sided)
        {
            var m = Base();
            sided = new Dictionary<string, float>();
            switch (pose)
            {
                case Pose.Wave:
                    sided["Right Arm Down-Up"] = 0.75f; sided["Right Arm Front-Back"] = 0.1f;
                    sided["Right Forearm Stretch"] = -0.2f; sided["Right Hand In-Out"] = 0.3f;
                    break;
                case Pose.Cheer:
                    m["Arm Down-Up"] = 1f; m["Arm Front-Back"] = 0.1f; m["Forearm Stretch"] = 0.7f;
                    m["Spine Front-Back"] = -0.2f; m["Head Nod Down-Up"] = -0.3f;
                    break;
                case Pose.Hold:
                    // handen samen voor de buik (± 1,1 m), zoals een baby of een taart vasthouden
                    m["Arm Down-Up"] = -0.55f; m["Arm Front-Back"] = -0.18f; m["Forearm Stretch"] = 0.5f;
                    m["Forearm Twist"] = 0.5f; m["Head Nod Down-Up"] = 0.45f;
                    break;
                case Pose.Sit:
                    m["Upper Leg Front-Back"] = -0.75f; m["Lower Leg Stretch"] = -0.55f;
                    m["Arm Down-Up"] = -0.6f; m["Arm Front-Back"] = -0.35f; m["Forearm Stretch"] = 0.2f;
                    break;
                case Pose.Reach:
                    sided["Right Arm Down-Up"] = -0.3f; sided["Right Arm Front-Back"] = -0.8f; sided["Right Forearm Stretch"] = 0.9f;
                    break;
                case Pose.HandDown: // linkerhand iets van het lichaam, laag: een kind een hand geven
                    sided["Left Arm Down-Up"] = -0.5f; sided["Left Arm Front-Back"] = 0.05f; sided["Left Forearm Stretch"] = 0.95f;
                    break;
                case Pose.ReachUp: // kind: rechterarm omhoog naar de hand van een volwassene
                    sided["Right Arm Down-Up"] = 0.15f; sided["Right Arm Front-Back"] = 0.05f; sided["Right Forearm Stretch"] = 0.9f;
                    m["Head Nod Down-Up"] = -0.4f;
                    break;
            }
            return m;
        }

        /// <summary>Legt een houding op een Humanoid-instantie (Animator wordt uitgeschakeld).</summary>
        public static void ApplyPose(GameObject instance, Pose pose)
        {
            var anim = instance.GetComponent<Animator>();
            if (anim == null || anim.avatar == null || !anim.avatar.isHuman) return;
            anim.enabled = false;
            var handler = new HumanPoseHandler(anim.avatar, instance.transform);
            var hp = new HumanPose();
            handler.GetHumanPose(ref hp);
            var muscles = PoseMuscles(pose, out var sided);
            string[] names = HumanTrait.MuscleName;
            for (int i = 0; i < hp.muscles.Length && i < names.Length; i++)
            {
                string n = names[i];
                float v = 0f;
                foreach (var kv in muscles)
                    if (n == kv.Key || n == "Left " + kv.Key || n == "Right " + kv.Key) { v = kv.Value; break; }
                if (sided.TryGetValue(n, out float sv)) v = sv;
                if (n.Contains("Finger") || n.Contains("Thumb") || n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") || n.Contains("Little"))
                    v = hp.muscles[i];
                hp.muscles[i] = v;
            }
            hp.bodyRotation = Quaternion.identity;
            hp.bodyPosition = new Vector3(0f, hp.bodyPosition.y, 0f);
            handler.SetHumanPose(ref hp);
            handler.Dispose();
        }

        /// <summary>Zet een instantie in één frame van een (Humanoid) clip, bv. het zwaaien.</summary>
        private static void SampleClip(GameObject instance, AnimationClip clip, float time)
        {
            var anim = instance.GetComponent<Animator>();
            if (anim == null || clip == null) return;
            anim.enabled = true;
            anim.applyRootMotion = false;
            var g = PlayableGraph.Create("GoldFigure_Sample");
            var output = AnimationPlayableOutput.Create(g, "anim", anim);
            var p = AnimationClipPlayable.Create(g, clip);
            p.SetApplyFootIK(false);
            output.SetSourcePlayable(p);
            p.SetTime(time);
            g.Evaluate();
            g.Destroy();
            anim.enabled = false;
        }

        // ---------------------------------------------------------------- maken

        /// <param name="model">Luc's model (FBX met Humanoid-avatar).</param>
        /// <param name="height">Gewenste lengte in meter (kind ± 1,0, volwassene 1,6–1,8).</param>
        /// <param name="clip">Optioneel: neem de houding uit een clip i.p.v. uit <paramref name="pose"/>.</param>
        public static GoldFigure Create(GameObject model, Pose pose, float height, Transform parent, Vector3 localPos, float yaw, Color color,
                                        float alpha = 1f, AnimationClip clip = null, float clipTime = 1f, bool doubleSided = false)
        {
            var root = new GameObject("Gold_" + (clip != null ? clip.name : pose.ToString())); // eerst in de oorsprong bouwen
            var fig = root.AddComponent<GoldFigure>();
            fig._color = color;
            fig.Build(model, pose, height, clip, clipTime, false, doubleSided);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            fig.SetAlpha(alpha);
            return fig;
        }

        /// <summary>Een levende gouden figuur die een clip in een lus speelt (bv. zwaaien). Duurder: gebruik er maar een paar.</summary>
        public static GoldFigure CreateLive(GameObject model, AnimationClip clip, float height, Transform parent, Vector3 localPos, float yaw, Color color, float phase, float alpha = 1f)
        {
            var root = new GameObject("GoldLive_" + (clip != null ? clip.name : "Stand"));
            var fig = root.AddComponent<GoldFigure>();
            fig._color = color;
            fig.Build(model, Pose.Stand, height, clip, phase, true, false);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            fig.SetAlpha(alpha);
            return fig;
        }

        private void Build(GameObject model, Pose pose, float height, AnimationClip clip, float clipTime, bool live, bool doubleSided)
        {
            var shader = Resources.Load<Shader>("IRL/Hologram");
            _mat = new Material(shader) { name = "M_Gold (runtime)" };
            _mat.SetFloat(FillId, 0.14f);
            _mat.SetFloat("_RimPower", 1.8f);
            _mat.SetFloat("_Lines", 140f);
            _mat.SetFloat(ScanId, -100f);
            _mat.SetFloat("_Cull", doubleSided ? 0f : 2f);
            _mat.SetColor(ColorId, _color);

            if (model == null) { Height = height; return; }

            var inst = Instantiate(model);
            inst.name = "Model";
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inst.transform.localScale = Vector3.one;
            if (clip != null) SampleClip(inst, clip, live ? 0f : clipTime); else ApplyPose(inst, pose);

            var anim = inst.GetComponent<Animator>();
            var bounds = new Bounds();
            bool first = true;
            var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var smr in smrs)
            {
                if (smr.sharedMesh == null) continue;
                bool skip = smr.name.Contains("Teeth") || smr.name.Contains("Eye");
                if (skip && live) { smr.enabled = false; continue; }
                if (skip) continue;
                Bounds wb;
                if (live)
                {
                    var tmp = new Mesh();
                    smr.BakeMesh(tmp, false);
                    wb = TransformBounds(tmp.bounds, smr.transform);
                    if (Application.isPlaying) Destroy(tmp); else DestroyImmediate(tmp);
                }
                else wb = BakePart(smr);
                if (first) { bounds = wb; first = false; } else bounds.Encapsulate(wb);
            }

            // Ankers (in de ruimte van het model, vóór schalen)
            if (anim != null && anim.isHuman)
            {
                void A(Anchor a, HumanBodyBones b) { var t = anim.GetBoneTransform(b); if (t != null) _anchors[a] = t.position; }
                A(Anchor.LeftHand, HumanBodyBones.LeftHand);
                A(Anchor.RightHand, HumanBodyBones.RightHand);
                A(Anchor.Hips, HumanBodyBones.Hips);
                A(Anchor.Chest, HumanBodyBones.Chest);
            }

            float rawH = Mathf.Max(0.3f, bounds.max.y - bounds.min.y);
            float s = height / rawH;
            var c = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            var keys = new List<Anchor>(_anchors.Keys);
            foreach (var k in keys) _anchors[k] = (_anchors[k] - c) * s;
            Height = height;

            if (live)
            {
                inst.transform.SetParent(transform, false);
                inst.transform.localPosition = -c * s;
                inst.transform.localScale = Vector3.one * s;
                foreach (var smr in smrs)
                {
                    if (!smr.enabled) continue;
                    var mats = new Material[smr.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = _mat;
                    smr.sharedMaterials = mats;
                    smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    smr.updateWhenOffscreen = true;
                }
                if (anim != null && clip != null)
                {
                    anim.enabled = true;
                    anim.applyRootMotion = false;
                    _graph = PlayableGraph.Create("GoldFigure_Live");
                    var output = AnimationPlayableOutput.Create(_graph, "anim", anim);
                    _live = AnimationClipPlayable.Create(_graph, clip);
                    _live.SetApplyFootIK(false);
                    output.SetSourcePlayable(_live);
                    _liveLength = clip.length;
                    _live.SetTime(clipTime % Mathf.Max(0.1f, _liveLength));
                    _graph.Play();
                }
                return;
            }

            var parts = transform.Find("Mesh");
            if (parts != null)
            {
                parts.localPosition = -c * s;
                parts.localScale = Vector3.one * s;
            }
            if (Application.isPlaying) Destroy(inst); else DestroyImmediate(inst);
        }

        private Bounds BakePart(SkinnedMeshRenderer smr)
        {
            var parts = transform.Find("Mesh");
            if (parts == null)
            {
                parts = new GameObject("Mesh").transform;
                parts.SetParent(transform, false);
            }
            var mesh = new Mesh { name = smr.name + "_Gold" };
            smr.BakeMesh(mesh, false);
            _meshes.Add(mesh);
            var part = new GameObject(smr.name);
            part.transform.SetParent(parts, false);
            part.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = part.AddComponent<MeshRenderer>();
            var mats = new Material[mesh.subMeshCount];
            for (int i = 0; i < mats.Length; i++) mats[i] = _mat;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r.bounds;
        }

        /// <summary>BakeMesh(false) geeft echte afmetingen in de oriëntatie van de renderer: alleen draaien + verschuiven.</summary>
        private static Bounds TransformBounds(Bounds b, Transform t)
        {
            var res = new Bounds(t.position + t.rotation * b.center, Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                res.Encapsulate(t.position + t.rotation * corner);
            }
            return res;
        }

        /// <summary>Wereldpositie van een hand/heup/borst.</summary>
        public Vector3 AnchorWorld(Anchor a)
        {
            return _anchors.TryGetValue(a, out var p) ? transform.TransformPoint(p) : transform.position + Vector3.up * Height * 0.55f;
        }

        /// <summary>Lokale (t.o.v. de voeten, vóór rotatie) positie van een anker.</summary>
        public Vector3 AnchorLocal(Anchor a) => _anchors.TryGetValue(a, out var p) ? p : Vector3.up * Height * 0.55f;

        private void Update()
        {
            if (_graph.IsValid() && _liveLength > 0.01f && _live.GetTime() >= _liveLength) _live.SetTime(0);
        }

        // ---------------------------------------------------------------- uitzicht

        public void SetAlpha(float a)
        {
            _alpha = a;
            if (_mat != null) _mat.SetFloat(AlphaId, a);
        }

        public float Alpha => _alpha;

        public void SetColor(Color c)
        {
            _color = c;
            if (_mat != null) _mat.SetColor(ColorId, c);
        }

        public void SetScan(float worldY)
        {
            if (_mat != null) _mat.SetFloat(ScanId, worldY);
        }

        /// <summary>Licht op van de voeten naar het hoofd, met een scanlijn.</summary>
        public IEnumerator Ignite(float duration, float toAlpha = 1f)
        {
            float from = _alpha, t = 0f, y0 = transform.position.y;
            float h = Height * transform.lossyScale.y;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                SetAlpha(Mathf.Lerp(from, toAlpha, k));
                SetScan(y0 - 0.1f + k * (h + 0.3f));
                yield return null;
            }
            SetAlpha(toAlpha);
            SetScan(-100f);
        }

        public IEnumerator FadeTo(float toAlpha, float duration)
        {
            float from = _alpha, t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                SetAlpha(Mathf.Lerp(from, toAlpha, t / duration));
                yield return null;
            }
            SetAlpha(toAlpha);
        }

        /// <summary>Valt uiteen: kleurt naar as, een breuklijn zakt van het hoofd naar de voeten, stof dwarrelt neer.</summary>
        public IEnumerator Crumble(float duration)
        {
            Color c0 = _color;
            float a0 = Mathf.Max(_alpha, 0.35f), t = 0f, y0 = transform.position.y;
            Fx.Burst(transform.position + Vector3.up * Height * 0.6f, 160, new Color(1f, 0.55f, 0.25f, 1f), 0.35f, 0.025f, 0.35f, Height * 0.5f);
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                SetColor(Color.Lerp(c0, Ash, Mathf.Clamp01(k * 2f)));
                SetAlpha(a0 * (1f - k * k));
                SetScan(y0 + Height + 0.1f - k * (Height + 0.3f));
                yield return null;
            }
            SetAlpha(0f);
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (!Application.isPlaying) return;
            foreach (var m in _meshes) if (m != null) Destroy(m);
            if (_mat != null) Destroy(_mat);
        }
    }

    /// <summary>Kleine deeltjes-effecten (gouden stof, vonken, vuurwerk) met de Glow-shader.</summary>
    public static class Fx
    {
        private static Material _glow;

        public static Material GlowMaterial(Color color, float intensity = 1f, bool radial = true)
        {
            var m = new Material(Resources.Load<Shader>("IRL/Glow"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_Radial", radial ? 1f : 0f);
            return m;
        }

        private static Material SharedGlow => _glow != null ? _glow : (_glow = GlowMaterial(Color.white));

        public static ParticleSystem NewSystem(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SharedGlow;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            return ps;
        }

        /// <summary>Eenmalige uitbarsting die zichzelf opruimt.</summary>
        public static ParticleSystem Burst(Vector3 worldPos, int count, Color color, float speed, float size, float gravity, float radius = 0.1f, float life = 2.2f)
        {
            var ps = NewSystem("Burst", null, worldPos);
            var main = ps.main;
            main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.3f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count + 10;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = radius;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ps.Play();
            Object.Destroy(ps.gameObject, life + 0.5f);
            return ps;
        }
    }
}
