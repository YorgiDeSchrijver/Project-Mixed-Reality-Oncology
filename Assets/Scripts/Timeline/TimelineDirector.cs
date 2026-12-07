using System.Collections;
using System.Collections.Generic;
using Oncologie.Core;
using Oncologie.Dialogue;
using Oncologie.IRL;
using Oncologie.UI;
using UnityEngine;
using UnityEngine.XR;

namespace Oncologie.Timeline
{
    /// <summary>
    /// "De Draad" – de abstracte zwarte kamer.
    ///
    /// Het beeld: Luc's leven is één rode draad die naast je vooruit de duisternis in loopt. Jij houdt het begin vast
    /// (een lijntje aan je pols). Verder op de draad wachten gouden momenten uit zijn toekomst. Op de draad zit een
    /// KNOOP: de poliep. Je hoort hem kloppen; Luc voelt hem niet.
    ///
    /// PROLOOG (de haak, vóór de keuken): Luc in het donker aan het einde van jouw draad. De knoop. Zijn toekomst licht
    ///   op verderop. "Vandaag beslist iemand hoe lang die draad nog is. Die iemand… ben jij." Je trekt aan de draad.
    /// FINALE (na de darm): je schuift met de tijd mee naar de knoop. Daar ligt de envelop. Je trekt aan de draad en:
    ///   - SLECHT: de knoop zwelt op, donder, bliksem slaat in, de draad KNAPT. Het stuk naar de toekomst valt weg in
    ///     het donker, alles wat verderop lag dooft uit – er ís geen toekomst meer om naartoe te gaan. Dan begint het
    ///     losse eind aan jouw kant te smeulen: een gloeiend lontje brandt langzaam terug naar je pols en laat as achter,
    ///     terwijl het hart vertraagt. Als het je hand bereikt: stilte.
    ///   - GOED: een gouden arts ontknoopt de poliep. Vanaf daar loopt goud over de draad naar beide kanten, fanfare,
    ///     vuurwerk. Je reist verder en elk moment licht op als je het bereikt, tot de draad rond een kaars van 70 omhoog
    ///     klimt en de vlam ontsteekt.
    /// Daarna terug naar de keuken (bestaande outro).
    /// Test: Tab = menu (1 slecht, 2 goed, 3 proloog, 4 keuken, F = 4× sneller).
    /// </summary>
    public class TimelineDirector : MonoBehaviour
    {
        [Tooltip("Luc's model (Ready Player Me FBX, Humanoid). Wordt gebruikt voor alle gouden silhouetten.")]
        public GameObject figureModel;
        [Tooltip("Zwaai-animatie (Humanoid) voor zwaaiende figuren.")]
        public AnimationClip waveClip;
        public TimelineAudio sound;

        [Header("Test in de editor")]
        [Tooltip("Als de scène los gestart wordt (niet via SceneFlow).")]
        public SceneFlow.TimelinePart defaultPart = SceneFlow.TimelinePart.Prologue;
        public ScreeningChoice defaultChoice = ScreeningChoice.IgnoredTrash;

        private const int Age0 = 57, AgeEnd = 70;
        private const float ForkZ = 5f;    // de knoop / de envelop
        private const float CandleZ = 41f;

        private static readonly Color NarratorColor = new Color(1f, 0.82f, 0.35f);
        private static readonly Color ThreadRed = new Color(1f, 0.12f, 0.08f);
        private static readonly Color ThreadGold = new Color(1f, 0.78f, 0.3f);
        private static readonly Color AshColor = new Color(0.16f, 0.14f, 0.13f);
        private static readonly Color Ember = new Color(1f, 0.45f, 0.1f);

        /// <summary>Plaats (lokale z) van een leeftijd op de draad. Belangrijke momenten krijgen meer ruimte.</summary>
        private static float YearZ(float age)
        {
            float[] ages = { 57, 58, 60, 62, 65, 70 };
            float[] zs = { 0f, 9f, 15f, 21f, 28f, 38f };
            if (age <= ages[0]) return zs[0];
            for (int i = 1; i < ages.Length; i++)
                if (age <= ages[i]) return Mathf.Lerp(zs[i - 1], zs[i], Mathf.InverseLerp(ages[i - 1], ages[i], age));
            return zs[zs.Length - 1];
        }

        private Transform _world, _cam, _hand;
        private TimelineThread _thread;
        private float _now;
        private bool _fast, _menu, _prevXrPress;
        private Transform _knot;
        private Material _knotMat;
        private float _heartInterval;
        private Transform _heartSource;
        private Coroutine _heartRoutine;
        private AudioSource _pad, _air, _drone;
        private ParticleSystem _dust;
        private TimelineAmbience _amb;
        private bool _ticking;
        private float _tickInterval = 1f;

        private class Tableau
        {
            public int age;
            public float z;
            public readonly List<GoldFigure> figures = new List<GoldFigure>();
            public readonly List<Renderer> props = new List<Renderer>();
            public CanvasGroup label;
            public Vector3 anchor;
        }

        private readonly List<Tableau> _tableaux = new List<Tableau>();
        private readonly List<Transform> _yearMarkers = new List<Transform>();
        private readonly List<CanvasGroup> _yearLabels = new List<CanvasGroup>();
        private readonly List<float> _yearLabelMax = new List<float>();
        private GameObject _envelope;
        private ParticleSystem _flame;

        // =====================================================================
        // Opstart
        // =====================================================================

        private IEnumerator Start()
        {
            if (sound == null) sound = GetComponent<TimelineAudio>();
            if (sound == null) sound = gameObject.AddComponent<TimelineAudio>();

            var part = SceneFlow.ConsumeTimelineRequest();
            if (part == SceneFlow.TimelinePart.None) part = defaultPart;
            var choice = SceneFlow.PlayerChoice != ScreeningChoice.None ? SceneFlow.PlayerChoice : defaultChoice;

            ScreenFader.Instance.SetImmediate(1f, Color.black);
            SetupDarkness();
            yield return null; // rig-keuze (PlayerRigSelector) is dan zeker gebeurd
            FindPlayer();

            sound.Prewarm(Synth.Sound.Pad, Synth.Sound.PadBright, Synth.Sound.Air, Synth.Sound.Drone, Synth.Sound.Thunder,
                          Synth.Sound.Snap, Synth.Sound.Fanfare, Synth.Sound.Heartbeat, Synth.Sound.Chime, Synth.Sound.Pop,
                          Synth.Sound.Crumble, Synth.Sound.Whoosh, Synth.Sound.Riser, Synth.Sound.Bell1, Synth.Sound.Bell2,
                          Synth.Sound.Bell3, Synth.Sound.Bell4, Synth.Sound.Bell5, Synth.Sound.Bell6);

            BuildWorld(part);
            if (part == SceneFlow.TimelinePart.Rewind) yield return Rewind();
            else yield return part == SceneFlow.TimelinePart.Finale ? Finale(choice == ScreeningChoice.InsistedKeys) : Prologue();
        }

        private void SetupDarkness()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.fog = false;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = Color.black;
                c.farClipPlane = Mathf.Max(c.farClipPlane, 200f);
            }
        }

        private void FindPlayer()
        {
            var cam = WorldUI.MainCamera();
            _cam = cam != null ? cam.transform : null;
            _hand = null;
            if (PlayerRigSelector.IsVR && PlayerRigSelector.ActiveRig != null)
                foreach (var t in PlayerRigSelector.ActiveRig.GetComponentsInChildren<Transform>())
                    if (t.name.Contains("Left") && t.name.Contains("Controller")) { _hand = t; break; } // draad loopt links
            if (_hand == null && _cam != null)
            {
                _hand = new GameObject("Pols (desktop)").transform;
                _hand.SetParent(_cam, false);
                _hand.localPosition = new Vector3(-0.22f, -0.48f, 0.55f);
            }
        }

        // =====================================================================
        // Wereld opbouwen
        // =====================================================================

        private void BuildWorld(SceneFlow.TimelinePart part)
        {
            _world = new GameObject("Wereld (schuift door de tijd)").transform;
            // "Terugspoelen" na het slechte einde: bewust leeg. Alleen de draad, de envelop en Luc.
            bool minimal = part == SceneFlow.TimelinePart.Rewind;

            // Platform onder de speler (beweegt niet mee)
            var disc = new GameObject("Platform");
            disc.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Cylinder(1.3f, 1.3f, 0.04f, 48, FaceUV.Tiled(1f), FaceUV.Tiled(1f));
            disc.AddComponent<MeshRenderer>().sharedMaterial = WorldUI.Unlit(new Color(0.015f, 0.012f, 0.02f), false);
            disc.transform.position = new Vector3(0f, -0.04f, 0f);
            var rim = new GameObject("Platform_Rand");
            rim.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(1.26f, 1.31f, 72);
            rim.AddComponent<MeshRenderer>().sharedMaterial = WorldUI.Unlit(new Color(0.9f, 0.62f, 0.22f), false);
            rim.transform.position = new Vector3(0f, 0.003f, 0f);

            // Gouden stof dat voorbij zweeft (beweegt mee met de tijd → je voelt de snelheid)
            _dust = Fx.NewSystem("Stof", _world, new Vector3(0f, 3f, 18f));
            var main = _dust.main;
            main.loop = true; main.prewarm = true; main.duration = 10f;
            main.startLifetime = 16f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.04f);
            main.startColor = new Color(1f, 0.75f, 0.35f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 900;
            var em = _dust.emission; em.rateOverTime = minimal ? 16f : 50f;
            var sh = _dust.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 9f, 80f);
            _dust.Play();

            // De draad
            _thread = new GameObject("Levensdraad").AddComponent<TimelineThread>();
            _thread.transform.SetParent(_world, false);
            _thread.Init(ThreadRed, part == SceneFlow.TimelinePart.Prologue ? 4.2f : minimal ? ForkZ : YearZ(AgeEnd));
            _thread.Hand = _hand;

            // Jaartallen
            var gold = WorldUI.Unlit(new Color(1f, 0.75f, 0.3f), false, true);
            for (int age = Age0; age <= (minimal ? Age0 - 1 : AgeEnd); age++)
            {
                var m = new GameObject("Jaar_" + age).transform;
                m.SetParent(_world, false);
                m.localPosition = _thread.PointAt(YearZ(age));
                var ring = new GameObject("Ring");
                ring.transform.SetParent(m, false);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ring.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(0.045f, 0.06f, 32);
                ring.AddComponent<MeshRenderer>().sharedMaterial = gold;
                bool key = age == 57 || age == 58 || age == 60 || age == 62 || age == 65 || age == 70;
                var lab = MakeLabel(m, age.ToString(), new Vector3(0f, 0.22f, 0f), key ? 64 : 44, 0.0016f);
                _yearMarkers.Add(m);
                _yearLabels.Add(lab);
                _yearLabelMax.Add(key ? 0.85f : 0.45f);
            }

            // De envelop boven de knoop
            _envelope = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(_envelope.GetComponent<Collider>());
            _envelope.name = "Envelop";
            _envelope.transform.SetParent(_world, false);
            _envelope.transform.localPosition = _thread.PointAt(ForkZ) + new Vector3(0.3f, 0.7f, 0f);
            _envelope.transform.localScale = new Vector3(0.32f, 0.21f, 0.012f);
            _envelope.GetComponent<Renderer>().sharedMaterial = HoloMaterial(ThreadGold, 0.3f);

            // De knoop (de poliep): een kronkel in de draad zelf
            _knot = new GameObject("Knoop (poliep)").transform;
            _knot.SetParent(_world, false);
            _knot.gameObject.AddComponent<MeshFilter>().sharedMesh = KnotMesh();
            _knotMat = HoloMaterial(new Color(0.9f, 0.08f, 0.05f), 0.75f);
            _knot.gameObject.AddComponent<MeshRenderer>().sharedMaterial = _knotMat;
            _knot.gameObject.SetActive(false);

            if (!minimal)
            {
                BuildTableaux(part);

                // Herinneringen, verre draden van andere mensen en de grote klok
                _amb = gameObject.AddComponent<TimelineAmbience>();
                _amb.Build(_world);
                StartCoroutine(_amb.FadeAll(0f, 0f, 0.01f));
            }

            SetNow(minimal ? ForkZ - 4.3f : 0f);
        }

        /// <summary>Een klavervormige knoop (trefoil) als buis: de draad legt hier een knoop.</summary>
        private static Mesh KnotMesh()
        {
            var pts = new List<Vector3>();
            for (int i = 0; i <= 96; i++)
            {
                float s = i / 96f * Mathf.PI * 2f;
                float r = 2f + Mathf.Cos(3f * s);
                pts.Add(new Vector3(r * Mathf.Cos(2f * s), r * Mathf.Sin(2f * s), Mathf.Sin(3f * s)) * 0.022f);
            }
            var m = MeshFactory.Tube(pts, 0.012f, 8, 192);
            m.name = "Knoop";
            return m;
        }

        private static Material HoloMaterial(Color c, float fill)
        {
            var m = new Material(Resources.Load<Shader>("IRL/Hologram"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Fill", fill);
            m.SetFloat("_Lines", 0f);
            m.SetFloat("_ScanY", -100f);
            return m;
        }

        private GoldFigure Fig(Tableau t, GoldFigure.Pose pose, float height, Vector3 pos, float yaw, AnimationClip clip = null, float clipTime = 1f)
        {
            var f = GoldFigure.Create(figureModel, pose, height, _world, pos, yaw, GoldFigure.Gold, 0f, clip, clipTime);
            t.figures.Add(f);
            return f;
        }

        private Renderer Prop(Tableau t, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Color c, float fill = 0.35f)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_world, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = HoloMaterial(c, fill);
            t.props.Add(r);
            return r;
        }

        private static Vector3 Dir(float yaw, Vector3 local) => Quaternion.Euler(0f, yaw, 0f) * local;

        /// <summary>Verschuift figuur <paramref name="mover"/> zodat zijn anker horizontaal op <paramref name="target"/> valt.</summary>
        private static void Join(GoldFigure mover, GoldFigure.Anchor a, Vector3 target)
        {
            Vector3 d = target - mover.AnchorWorld(a);
            d.y = 0f;
            mover.transform.position += d;
        }

        private Vector3 Local(Vector3 world) => _world.InverseTransformPoint(world);

        /// <summary>Kijkrichting (yaw) van een figuur op <paramref name="from"/> naar een punt.</summary>
        private static float Face(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from; d.y = 0f;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// De momenten staan NAAST en ROND het pad (niet ervoor): je moet opzij en achterom kijken.
        /// 57 rechts naast je, het feest van 60 aan beide kanten (je schuift onder de "60" door), 62 wandelt met je mee.
        /// </summary>
        private void BuildTableaux(SceneFlow.TimelinePart part)
        {
            // 57: Luc met zijn verjaardagstaart, rechts naast je (in de proloog staat Luc zelf centraal)
            if (part == SceneFlow.TimelinePart.Finale)
            {
                var pos = new Vector3(1.55f, 0f, 0.35f);
                var t = new Tableau { age = 57, z = 0.35f, anchor = pos + Vector3.up * 1.2f };
                var luc = Fig(t, GoldFigure.Pose.Hold, 1.75f, pos, Face(pos, new Vector3(0f, 0f, -0.3f)));
                Vector3 hands = (luc.AnchorWorld(GoldFigure.Anchor.LeftHand) + luc.AnchorWorld(GoldFigure.Anchor.RightHand)) * 0.5f;
                Prop(t, PrimitiveType.Cylinder, Local(hands) + Vector3.up * 0.05f, new Vector3(0.3f, 0.05f, 0.3f), Quaternion.identity, GoldFigure.Gold, 0.5f);
                _tableaux.Add(t);
            }

            // 58: Luc wordt opa – rechts van het pad, de baby in zijn handen
            {
                float z = YearZ(58) + 0.4f;
                var pos = new Vector3(1.85f, 0f, z);
                float yaw = Face(pos, new Vector3(0f, 0f, z - 0.6f));
                var t = new Tableau { age = 58, z = z, anchor = pos + Vector3.up * 1.2f };
                var luc = Fig(t, GoldFigure.Pose.Hold, 1.75f, pos, yaw);
                Vector3 hands = (luc.AnchorWorld(GoldFigure.Anchor.LeftHand) + luc.AnchorWorld(GoldFigure.Anchor.RightHand)) * 0.5f;
                Prop(t, PrimitiveType.Capsule, Local(hands) + Vector3.up * 0.06f, new Vector3(0.13f, 0.15f, 0.13f), Quaternion.Euler(0f, yaw + 90f, 90f), GoldFigure.Gold, 0.55f);
                _tableaux.Add(t);
            }

            // 60: het feest – het gezin staat aan BEIDE kanten van het pad, de "60" hangt erboven
            {
                float z = YearZ(60) + 0.5f;
                var t = new Tableau { age = 60, z = z, anchor = new Vector3(0f, 1.6f, z) };
                var p1 = new Vector3(-1.9f, 0f, z + 0.4f);
                var p2 = new Vector3(1.9f, 0f, z + 0.1f);
                var p3 = new Vector3(2.2f, 0f, z - 1.0f);
                var p4 = new Vector3(-1.35f, 0f, z - 0.7f);
                var p5 = new Vector3(-2.3f, 0f, z - 1.4f);
                var c = new Vector3(0f, 0f, z);
                Fig(t, GoldFigure.Pose.Cheer, 1.75f, p1, Face(p1, c));
                Fig(t, GoldFigure.Pose.Wave, 1.68f, p2, Face(p2, c), waveClip, 1.1f);
                Fig(t, GoldFigure.Pose.Stand, 1.62f, p3, Face(p3, c));
                Fig(t, GoldFigure.Pose.Cheer, 1.05f, p4, Face(p4, c));
                Fig(t, GoldFigure.Pose.Wave, 1.7f, p5, Face(p5, c), waveClip, 1.6f);
                t.label = MakeLabel(_world, "60", new Vector3(0f, 3.1f, z), 220, 0.003f);
                _tableaux.Add(t);
            }

            // 62: hand in hand met het kleinkind – ze wandelen links naast je mee, de toekomst in
            {
                float z = YearZ(62) + 0.3f;
                var c = new Vector3(-1.9f, 0f, z);
                var t = new Tableau { age = 62, z = z, anchor = c + Vector3.up * 1.2f };
                float yaw = 12f;
                var luc = Fig(t, GoldFigure.Pose.HandDown, 1.75f, c, yaw);
                Vector3 lucHand = luc.AnchorWorld(GoldFigure.Anchor.LeftHand);
                var probe = GoldFigure.Create(figureModel, GoldFigure.Pose.ReachUp, 1f, null, Vector3.zero, 0f, GoldFigure.Gold, 0f);
                float ratio = Mathf.Max(0.3f, probe.AnchorLocal(GoldFigure.Anchor.RightHand).y);
                Destroy(probe.gameObject);
                float h = Mathf.Clamp((lucHand.y - _world.position.y) / ratio, 0.85f, 1.3f);
                var kid = Fig(t, GoldFigure.Pose.ReachUp, h, c + Dir(yaw, new Vector3(-0.5f, 0f, 0f)), yaw);
                Join(kid, GoldFigure.Anchor.RightHand, lucHand);
                _tableaux.Add(t);
            }

            // 65: samen op een bankje, rechts van het pad
            {
                float z = YearZ(65) + 0.4f;
                var c = new Vector3(2.0f, 0f, z);
                float yaw = Face(c, new Vector3(0f, 0f, z));
                var t = new Tableau { age = 65, z = z, anchor = c + Vector3.up * 1f };
                var luc = Fig(t, GoldFigure.Pose.Sit, 1.75f, c, yaw);
                Fig(t, GoldFigure.Pose.Sit, 1.68f, c + Dir(yaw, new Vector3(-0.62f, 0f, 0f)), yaw);
                float seat = Mathf.Max(0.35f, luc.HipHeight - 0.07f);
                Vector3 hip = Local(luc.AnchorWorld(GoldFigure.Anchor.Hips));
                Prop(t, PrimitiveType.Cube, new Vector3(hip.x, seat - 0.03f, hip.z) + Dir(yaw, new Vector3(-0.31f, 0f, -0.04f)),
                     new Vector3(1.6f, 0.05f, 0.44f), Quaternion.Euler(0f, yaw, 0f), GoldFigure.Gold, 0.25f);
                _tableaux.Add(t);
            }

            // 70: de kaars aan het einde van de draad, met iedereen eromheen
            {
                var t = new Tableau { age = 70, z = CandleZ, anchor = new Vector3(0f, 1.5f, CandleZ) };
                Prop(t, PrimitiveType.Cylinder, new Vector3(0f, 1.25f, CandleZ), new Vector3(0.36f, 1.25f, 0.36f), Quaternion.identity, GoldFigure.Gold, 0.3f);
                _flame = Fx.NewSystem("Vlam", _world, new Vector3(0f, 2.55f, CandleZ));
                var fm = _flame.main;
                fm.loop = true; fm.duration = 2f; fm.startLifetime = 0.9f; fm.startSpeed = 0.35f;
                fm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f); fm.startColor = new Color(1f, 0.6f, 0.2f, 1f);
                fm.simulationSpace = ParticleSystemSimulationSpace.World;
                var fe = _flame.emission; fe.rateOverTime = 45f;
                var fs = _flame.shape; fs.shapeType = ParticleSystemShapeType.Cone; fs.angle = 6f; fs.radius = 0.03f;
                var fsz = _flame.sizeOverLifetime; fsz.enabled = true; fsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
                t.label = MakeLabel(_world, "70", new Vector3(0f, 3.2f, CandleZ), 260, 0.0035f);
                float[] angles = { -55f, -30f, 30f, 55f, -12f };
                GoldFigure.Pose[] poses = { GoldFigure.Pose.Wave, GoldFigure.Pose.Cheer, GoldFigure.Pose.Wave, GoldFigure.Pose.Stand, GoldFigure.Pose.Wave };
                float[] heights = { 1.75f, 1.68f, 1.62f, 1.7f, 1.1f };
                for (int i = 0; i < angles.Length; i++)
                {
                    var off = Quaternion.Euler(0f, angles[i], 0f) * new Vector3(0f, 0f, -2.2f);
                    bool wave = poses[i] == GoldFigure.Pose.Wave;
                    Fig(t, poses[i], heights[i], new Vector3(off.x, 0f, CandleZ + off.z), 180f + angles[i] * 0.6f, wave ? waveClip : null, 1.1f + i * 0.2f);
                }
                _tableaux.Add(t);
            }
        }

        private static CanvasGroup MakeLabel(Transform parent, string text, Vector3 localPos, int size, float scale)
        {
            var c = WorldUI.CreateCanvas("Label_" + text, parent, new Vector2(900, 320), scale);
            c.transform.localPosition = localPos;
            WorldUI.AddText(c.transform, text, size, new Color(1f, 0.82f, 0.45f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, default, default, FontStyle.Bold);
            c.gameObject.AddComponent<Billboard>();
            var g = c.GetComponent<CanvasGroup>();
            g.alpha = 0f;
            return g;
        }

        // =====================================================================
        // Tijd & beweging
        // =====================================================================

        private void SetNow(float z)
        {
            _now = z;
            _world.localPosition = new Vector3(0f, 0f, -z);
            _thread.NowZ = z;
        }

        /// <summary>Schuift de tijd vloeiend naar <paramref name="z"/> (de wereld komt naar je toe, als een trein).</summary>
        private IEnumerator TravelTo(float z, float metersPerSecond = 0.9f)
        {
            float from = _now, dist = Mathf.Abs(z - from);
            float dur = Mathf.Max(0.8f, dist / metersPerSecond * 1.35f), t = 0f;
            int nextAge = Age0;
            while (nextAge <= AgeEnd && YearZ(nextAge) <= from + 0.01f) nextAge++;
            while (t < dur)
            {
                t += Time.deltaTime;
                SetNow(Mathf.Lerp(from, z, Mathf.SmoothStep(0f, 1f, t / dur)));
                if (nextAge <= AgeEnd && _now + 0.5f >= YearZ(nextAge))
                {
                    if (nextAge - Age0 < _yearMarkers.Count && _yearMarkers[nextAge - Age0].gameObject.activeInHierarchy)
                        sound.PlayAt(Synth.Sound.Bell1 + (nextAge - Age0) % 6, _yearMarkers[nextAge - Age0].position, 0.4f);
                    nextAge++;
                }
                yield return null;
            }
            SetNow(z);
        }

        private bool _labelsOn;

        private void Update()
        {
            // Jaartallen: verschijnen als de draad er is, vervagen vlak voor je neus
            for (int i = 0; i < _yearLabels.Count; i++)
            {
                float z = YearZ(Age0 + i);
                bool exists = _labelsOn && z <= _thread.EndZ + 0.01f && _yearMarkers[i].gameObject.activeSelf;
                float target = exists ? _yearLabelMax[i] * Mathf.Clamp01((z - _now - 0.6f) / 1.5f) : 0f;
                _yearLabels[i].alpha = Mathf.MoveTowards(_yearLabels[i].alpha, target, Time.deltaTime * 2f);
            }
            if (_envelope != null) _envelope.transform.localRotation = Quaternion.Euler(0f, Time.time * 35f, 8f * Mathf.Sin(Time.time));
            if (_knot != null && _knot.gameObject.activeSelf) _knot.localRotation = Quaternion.Euler(0f, 0f, Time.time * 25f);

            if (Input.GetKeyDown(KeyCode.Tab)) _menu = !_menu;
            if (_menu)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) { Time.timeScale = 1f; SceneFlow.LoadTimeline(SceneFlow.TimelinePart.Finale, ScreeningChoice.IgnoredTrash); }
                if (Input.GetKeyDown(KeyCode.Alpha2)) { Time.timeScale = 1f; SceneFlow.LoadTimeline(SceneFlow.TimelinePart.Finale, ScreeningChoice.InsistedKeys); }
                if (Input.GetKeyDown(KeyCode.Alpha3)) { Time.timeScale = 1f; SceneFlow.LoadTimeline(SceneFlow.TimelinePart.Prologue, ScreeningChoice.None); }
                if (Input.GetKeyDown(KeyCode.Alpha4)) { Time.timeScale = 1f; SceneFlow.ResetSession(); SceneFlow.ReloadIrl(); }
                if (Input.GetKeyDown(KeyCode.Alpha5)) { Time.timeScale = 1f; SceneFlow.LoadTimeline(SceneFlow.TimelinePart.Rewind, ScreeningChoice.IgnoredTrash); }
            }
            if (Input.GetKeyDown(KeyCode.F)) { _fast = !_fast; Time.timeScale = _fast ? 4f : 1f; }
        }

        private void OnDestroy() { Time.timeScale = 1f; }

        private void OnGUI()
        {
            if (PlayerRigSelector.IsVR) return;
            if (!_menu)
            {
                GUI.Label(new Rect(10, 8, 300, 22), "<color=#ffffffaa>[Tab] testmenu</color>");
                return;
            }
            GUILayout.BeginArea(new Rect(10, 10, 360, 150), GUI.skin.box);
            GUILayout.Label("<b>DE DRAAD – zwarte kamer</b>");
            GUILayout.Label("1 = finale slecht      2 = finale goed");
            GUILayout.Label("3 = proloog (oud)    4 = naar de keuken    5 = terugspoelen");
            GUILayout.Label($"F = 4× sneller ({(_fast ? "aan" : "uit")})  ·  klik/spatie ingedrukt = draad binnenhalen");
            GUILayout.EndArea();
        }

        // =====================================================================
        // Invoer: aan de draad trekken
        // =====================================================================

        private bool PullPressed()
        {
            if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space)) return true;
            bool now = false;
            var devs = new List<InputDevice>();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, devs);
            foreach (var d in devs)
            {
                if (d.TryGetFeatureValue(CommonUsages.triggerButton, out bool tr) && tr) now = true;
                if (d.TryGetFeatureValue(CommonUsages.gripButton, out bool gr) && gr) now = true;
            }
            bool pressed = now && !_prevXrPress;
            _prevXrPress = now;
            return pressed;
        }

        /// <summary>Wordt de knop (muis/spatie, of trekker/grip in VR) nu vastgehouden?</summary>
        private static bool PullHeld()
        {
            if (Input.GetMouseButton(0) || Input.GetKey(KeyCode.Space)) return true;
            var devs = new List<InputDevice>();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, devs);
            foreach (var d in devs)
            {
                if (d.TryGetFeatureValue(CommonUsages.triggerButton, out bool tr) && tr) return true;
                if (d.TryGetFeatureValue(CommonUsages.gripButton, out bool gr) && gr) return true;
            }
            return false;
        }

        [Header("Draad binnenhalen (terugspoelen)")]
        [Tooltip("Hoeveel seconden je in totaal moet trekken (knop ingedrukt) om de breuk te bereiken.")]
        public float pullSeconds = 5f;
        [Tooltip("Na zoveel seconden zonder trekken helpt het verhaal zelf een handje (zodat niemand vastzit).")]
        public float pullAssistAfter = 20f;

        /// <summary>
        /// De draad hand over hand binnenhalen: zolang je trekt schuift de breuk naar je toe, kleurt de draad van je
        /// hand naar de breuk weer rood en klopt het hart sneller. Elke "ruk" geeft een tikje (trillen + geluid).
        /// </summary>
        private IEnumerator PullThreadHome()
        {
            HintDisplay.Show(PlayerRigSelector.IsVR
                ? "Houd de trekker ingedrukt om de draad naar je toe te trekken."
                : "Houd de linkermuisknop (of spatie) ingedrukt om de draad naar je toe te trekken.");
            StartHeart(1.4f, _hand);
            float startZ = _now, endZ = ForkZ - 1.8f;
            float originUv = _thread.UvAt(_now + 0.9f);
            float reach = Mathf.Max(0.01f, _thread.UvAt(ForkZ) - originUv);
            float p = 0f, idle = 0f, tug = 0f;
            bool hintHidden = false;
            while (p < 1f)
            {
                bool held = PullHeld();
                if (held)
                {
                    idle = 0f;
                    p += Time.deltaTime / Mathf.Max(0.5f, pullSeconds);
                    tug -= Time.deltaTime;
                    if (tug <= 0f)
                    {
                        // ritmische rukjes: voelt als hand over hand trekken
                        tug = 0.45f;
                        Haptic(0.45f, 0.08f);
                        sound.Play2D(Synth.Sound.Whoosh, 0.25f, 1.5f);
                    }
                    if (!hintHidden && p > 0.12f) { hintHidden = true; HintDisplay.Hide(); }
                }
                else
                {
                    tug = 0f;
                    idle += Time.deltaTime;
                    if (idle > pullAssistAfter) p += Time.deltaTime / (pullSeconds * 2f); // vangnet: rustig zelf verder
                }
                _thread.SetTremble(held ? 0.05f : 0f);

                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p));
                SetNow(Mathf.Lerp(startZ, endZ, k));
                _thread.SetWave(ThreadRed, new Color(1f, 0.75f, 0.45f), originUv, Mathf.Max(0.0001f, reach * k));
                _heartInterval = Mathf.Lerp(1.4f, 0.9f, k);
                yield return null;
            }
            _thread.SetTremble(0f);
            HintDisplay.Hide();
            Haptic(0.8f, 0.25f);
        }

        private static void Haptic(float amplitude, float seconds)
        {
            var devs = new List<InputDevice>();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, devs);
            foreach (var d in devs) d.SendHapticImpulse(0, amplitude, seconds);
        }

        private IEnumerator WaitForPull(string hintVR, string hintDesktop, float timeout)
        {
            HintDisplay.Show(PlayerRigSelector.IsVR ? hintVR : hintDesktop);
            float t = 0f;
            _prevXrPress = true;
            while (t < timeout && !PullPressed()) { t += Time.deltaTime; yield return null; }
            HintDisplay.Hide();
            Haptic(0.6f, 0.15f);
            sound.Play2D(Synth.Sound.Whoosh, 0.6f, 1.3f);
            _thread.SetTremble(0.06f);
            yield return new WaitForSeconds(0.25f);
            _thread.SetTremble(0f);
        }

        // =====================================================================
        // Helpers voor de regie
        // =====================================================================

        private IEnumerator Say(string text, float seconds)
        {
            if (DialogueManager.Instance != null)
                DialogueManager.Instance.PlaySingleLine(new DialogueLine("Verteller", NarratorColor, text, seconds - 0.4f) { pauseAfter = 0.2f });
            yield return new WaitForSeconds(Mathf.Max(seconds, VoiceLibrary.Length("Verteller", text) + 0.6f));
        }

        private Tableau Find(int age) => _tableaux.Find(t => t.age == age);
        private Vector3 TableauWorld(Tableau t) => _world.TransformPoint(t.anchor);

        private IEnumerator ShowTableau(Tableau t, float alpha, float duration, bool scanIn)
        {
            if (t == null) yield break;
            foreach (var f in t.figures) StartCoroutine(scanIn ? f.Ignite(duration, alpha) : f.FadeTo(alpha, duration));
            foreach (var r in t.props) StartCoroutine(FadeProp(r, alpha, duration));
            if (t.label != null) StartCoroutine(FadeGroup(t.label, alpha, duration));
            yield return new WaitForSeconds(duration);
        }

        private void SetTableauAlpha(Tableau t, float a)
        {
            foreach (var f in t.figures) f.SetAlpha(a);
            foreach (var r in t.props) r.sharedMaterial.SetFloat("_Alpha", a);
            if (t.label != null) t.label.alpha = a;
        }

        private static IEnumerator FadeProp(Renderer r, float to, float duration)
        {
            var m = r.sharedMaterial;
            float from = m.GetFloat("_Alpha"), t = 0f;
            while (t < duration) { t += Time.deltaTime; m.SetFloat("_Alpha", Mathf.Lerp(from, to, t / duration)); yield return null; }
            m.SetFloat("_Alpha", to);
        }

        private static IEnumerator FadeGroup(CanvasGroup g, float to, float duration)
        {
            float from = g.alpha, t = 0f;
            while (t < duration) { t += Time.deltaTime; g.alpha = Mathf.Lerp(from, to, t / duration); yield return null; }
            g.alpha = to;
        }

        private IEnumerator CrumbleTableau(Tableau t, float volume = 0.9f)
        {
            if (t == null) yield break;
            sound.PlayAt(Synth.Sound.Crumble, TableauWorld(t), volume, 0.9f);
            foreach (var f in t.figures) StartCoroutine(f.Crumble(2.2f));
            foreach (var r in t.props) StartCoroutine(FadeProp(r, 0f, 1.5f));
            if (t.label != null) StartCoroutine(FadeGroup(t.label, 0f, 1.5f));
            if (t.age == 70 && _flame != null) _flame.Stop();
            yield return new WaitForSeconds(2.2f);
        }

        private void StartHeart(float interval, Transform source)
        {
            _heartInterval = interval;
            _heartSource = source;
            if (_heartRoutine == null) _heartRoutine = StartCoroutine(HeartLoop());
        }

        private IEnumerator HeartLoop()
        {
            while (_heartInterval > 0f)
            {
                var src = _heartSource != null && _heartSource.gameObject.activeInHierarchy ? _heartSource : _hand;
                Vector3 at = src != null ? src.position : Vector3.zero;
                sound.PlayAt(Synth.Sound.Heartbeat, at, 0.95f, 1f, 1.5f, 40f);
                if (src == _knot) StartCoroutine(Pulse(_knot));
                Haptic(0.15f, 0.06f);
                yield return new WaitForSeconds(_heartInterval);
            }
            _heartRoutine = null;
        }

        private static IEnumerator Pulse(Transform tr)
        {
            Vector3 s0 = tr.localScale;
            float t = 0f;
            while (t < 0.35f && tr != null)
            {
                t += Time.deltaTime;
                tr.localScale = s0 * (1f + 0.22f * Mathf.Sin(t / 0.35f * Mathf.PI));
                yield return null;
            }
            if (tr != null) tr.localScale = s0;
        }

        private static IEnumerator ScaleTo(Transform tr, float to, float duration)
        {
            float from = tr.localScale.x, t = 0f;
            while (t < duration) { t += Time.deltaTime; tr.localScale = Vector3.one * Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, t / duration)); yield return null; }
            tr.localScale = Vector3.one * to;
        }

        private void ShowKnot(float z, float scale)
        {
            _knot.localPosition = _thread.PointAt(z);
            _knot.localScale = Vector3.one * scale;
            _knot.gameObject.SetActive(true);
        }

        private IEnumerator Lightning(Vector3 target)
        {
            var go = new GameObject("Bliksem");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Fx.GlowMaterial(new Color(0.85f, 0.9f, 1f), 3f, false);
            lr.widthMultiplier = 0.18f;
            lr.useWorldSpace = true;
            var pts = new List<Vector3>();
            Vector3 top = target + new Vector3(1.8f, 16f, 3f);
            for (int i = 0; i <= 14; i++)
            {
                float k = i / 14f;
                Vector3 p = Vector3.Lerp(top, target, k);
                if (i > 0 && i < 14) p += new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f)) * (1f - k * 0.5f);
                pts.Add(p);
            }
            lr.positionCount = pts.Count;
            lr.SetPositions(pts.ToArray());
            for (int flick = 0; flick < 3; flick++)
            {
                lr.enabled = true; yield return new WaitForSeconds(0.07f);
                lr.enabled = false; yield return new WaitForSeconds(0.06f);
            }
            Destroy(go);
        }

        private IEnumerator DistantThunder()
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(6f, 10f));
                var dir = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * Vector3.forward * 25f;
                sound.PlayAt(Synth.Sound.Thunder, dir + Vector3.up * 10f, 0.5f, Random.Range(0.7f, 0.95f), 5f, 80f);
            }
        }

        private IEnumerator Fireworks(int count)
        {
            Color[] cols = { new Color(1f, 0.8f, 0.35f), new Color(1f, 0.95f, 0.8f), new Color(1f, 0.55f, 0.25f) };
            for (int i = 0; i < count; i++)
            {
                Vector3 at = (_cam != null ? _cam.position : Vector3.zero) + new Vector3(Random.Range(-7f, 7f), Random.Range(5f, 9f), Random.Range(5f, 16f));
                Fx.Burst(at, 220, cols[i % cols.Length], 3.2f, 0.07f, 0.25f, 0.1f, 2.6f);
                sound.PlayAt(Synth.Sound.Pop, at, 0.8f, Random.Range(0.5f, 0.8f), 4f, 60f);
                sound.PlayAt(Synth.Sound.Bell1 + i % 6, at, 0.35f, 1f, 4f, 60f);
                yield return new WaitForSeconds(Random.Range(0.25f, 0.6f));
            }
        }

        // =====================================================================
        // PROLOOG – de haak
        // =====================================================================

        private IEnumerator Prologue()
        {
            foreach (var tab in _tableaux) SetTableauAlpha(tab, 0f);
            _envelope.SetActive(false);
            _thread.SetAlpha(0f);
            _air = sound.Loop(Synth.Sound.Air, 0.35f, 4f);
            _pad = sound.Loop(Synth.Sound.Pad, 0.55f, 6f);
            StartCoroutine(_amb.FadeAll(0f, 1f, 6f));
            yield return ScreenFader.Instance.Fade(0f, 3f, Color.black);

            // Luc, met de rug naar je toe
            var luc = GoldFigure.Create(figureModel, GoldFigure.Pose.Stand, 1.75f, _world, new Vector3(-0.25f, 0f, 4.8f), 0f, GoldFigure.Gold, 0f);
            sound.PlayAt(Synth.Sound.Whoosh, luc.transform.position + Vector3.up, 0.6f);
            yield return luc.Ignite(2.5f, 1f);
            yield return Say("Dit is Luc.", 3f);

            float t = 0f;
            while (t < 2.4f)
            {
                t += Time.deltaTime;
                luc.transform.localRotation = Quaternion.Euler(0f, Mathf.SmoothStep(0f, 180f, t / 2.4f), 0f);
                yield return null;
            }
            var ageLabel = MakeLabel(_world, Age0.ToString(), new Vector3(-0.25f, 2.35f, 4.8f), 160, 0.0025f);
            StartCoroutine(FadeGroup(ageLabel, 1f, 1.5f));
            sound.PlayAt(Synth.Sound.Bell1, luc.transform.position + Vector3.up * 2f, 0.6f);
            yield return Say("Vandaag wordt hij zevenenvijftig. Hij voelt zich kerngezond.", 4.8f);

            // De draad: van jouw hand naar hem
            StartCoroutine(FadeThread(1f, 1.5f));
            sound.Play2D(Synth.Sound.Chime, 0.5f);
            yield return Say("Dit is zijn levensdraad. Jij houdt het begin vast.", 4.4f);

            // De knoop
            ShowKnot(3.4f, 1f);
            StartCoroutine(ScaleFrom0(_knot, 1.4f, 1.2f));
            StartHeart(1.0f, _knot);
            yield return Say("Maar er zit een knoop in. Een poliep. Luc voelt er niets van.", 5.4f);

            // Zijn toekomst licht op, verderop langs de draad
            _labelsOn = true;
            StartCoroutine(FadeGroup(ageLabel, 0f, 1f));
            StartCoroutine(_thread.GrowTo(YearZ(AgeEnd), 6f));
            Coroutine line = StartCoroutine(Say("Verderop: zijn toekomst. Alles hangt aan deze ene draad.", 6.5f));
            int[] ages = { 58, 60, 62, 65, 70 };
            for (int i = 0; i < ages.Length; i++)
            {
                yield return new WaitForSeconds(1.15f);
                var tab = Find(ages[i]);
                if (tab == null) continue;
                StartCoroutine(ShowTableau(tab, 0.55f, 1.6f, true));
                sound.PlayAt(Synth.Sound.Bell2 + i, TableauWorld(tab), 0.6f);
                if (ages[i] == 70 && _flame != null) _flame.Play();
            }
            yield return line;

            // De draad begint te trillen
            sound.Play2D(Synth.Sound.Riser, 0.7f);
            _thread.SetTremble(0.02f);
            StartHeart(0.6f, _knot);
            yield return Say("Vandaag beslist iemand hoe lang die draad nog is.", 4.6f);
            _thread.SetTremble(0.045f);

            // Alles dooft, behalve de draad. Stilte.
            sound.FadeOut(_pad, 1.2f);
            _heartInterval = 0f;
            foreach (var tab in _tableaux) StartCoroutine(ShowTableau(tab, 0f, 1.2f, false));
            if (_flame != null) _flame.Stop();
            StartCoroutine(_amb.FadeAll(1f, 0.15f, 1.2f));
            _labelsOn = false;
            StartCoroutine(luc.FadeTo(0f, 1.2f));
            StartCoroutine(ScaleTo(_knot, 0f, 1.2f));
            _thread.SetTremble(0f);
            yield return new WaitForSeconds(1.4f);
            yield return Say("Die iemand… ben jij.", 3.6f);

            yield return WaitForPull("Trek aan de draad (trekker).", "Klik om aan de draad te trekken.", 8f);
            sound.Play2D(Synth.Sound.Whoosh, 1f, 0.8f);
            StartCoroutine(ScreenFader.Instance.Fade(1f, 1.3f, Color.black));
            yield return TravelTo(_now + 9f, 7f);
            sound.FadeOut(_air, 1f);
            yield return ScreenFader.Instance.ShowTitle("De Draad", "Een verhaal over vijf minuten.", 2.8f);
            yield return new WaitForSeconds(0.4f);
            SceneFlow.ResetSession();
            SceneFlow.ReloadIrl();
        }

        private static IEnumerator ScaleFrom0(Transform tr, float to, float duration)
        {
            tr.localScale = Vector3.zero;
            float t = 0f;
            while (t < duration) { t += Time.deltaTime; tr.localScale = Vector3.one * to * Mathf.SmoothStep(0f, 1f, t / duration); yield return null; }
            tr.localScale = Vector3.one * to;
        }

        private IEnumerator FadeThread(float to, float duration)
        {
            float t = 0f;
            while (t < duration) { t += Time.deltaTime; _thread.SetAlpha(Mathf.Lerp(1f - to, to, t / duration)); yield return null; }
            _thread.SetAlpha(to);
        }

        // =====================================================================
        // TERUGSPOELEN – na het slechte einde, leidt naar de tweede kans
        // =====================================================================

        /// <summary>
        /// Eén ding om naar te kijken: recht voor je loopt de grijze, opgebrande draad naar de plek waar hij knapte.
        /// Daar zweeft de envelop, en daarachter staat Luc, nog maar een schim. Je trekt aan de draad: van je hand
        /// naar de breuk stroomt het leven terug (rood), de breuk heelt, Luc licht op. Terug naar zijn verjaardag.
        /// </summary>
        private IEnumerator Rewind()
        {
            _air = sound.Loop(Synth.Sound.Air, 0.3f, 3f);
            _pad = sound.Loop(Synth.Sound.Pad, 0.35f, 5f);
            _thread.Settle(AshColor);
            _thread.SetBrokenStatic(ForkZ);
            var dm = _dust.main; dm.startColor = new Color(0.6f, 0.55f, 0.5f, 0.35f);

            Vector3 breakLocal = _thread.PointAt(ForkZ);
            _envelope.transform.localPosition = breakLocal + new Vector3(0.3f, 0.5f, 0f);
            var lucPos = new Vector3(0.35f, 0f, ForkZ + 1.3f);
            var luc = GoldFigure.Create(figureModel, GoldFigure.Pose.Stand, 1.75f, _world, lucPos, 190f, GoldFigure.Gold, 0f);

            yield return ScreenFader.Instance.Fade(0f, 3f, Color.black);
            StartCoroutine(luc.Ignite(2.5f, 0.28f));
            LookHint.Show(_envelope.transform, 0f, "envelop");
            yield return Say("Dit is waar het misliep.", 3.6f);
            yield return Say("Op zijn verjaardag lag de envelop gewoon klaar. Luc schoof hem voor zich uit.", 5.2f);
            yield return Say("Wat als je nog één kans kreeg?", 3.6f);

            // Zelf de draad binnenhalen: alleen zolang je de knop ingedrukt houdt komt de breuk naar je toe
            // en stroomt het leven (rood) terug. Loslaten = stilstaan. (Vroeger: één klik en alles speelde vanzelf af.)
            yield return PullThreadHome();
            _thread.Settle(ThreadRed);

            // De breuk heelt, Luc licht op
            Vector3 breakWorld = _thread.WorldAt(ForkZ);
            sound.PlayAt(Synth.Sound.Chime, breakWorld, 0.8f);
            sound.Play2D(Synth.Sound.Whoosh, 0.5f, 0.8f);
            Fx.Burst(breakWorld, 120, new Color(1f, 0.8f, 0.45f), 1.2f, 0.03f, -0.02f, 0.05f, 1.8f);
            StartCoroutine(_thread.Repair(ForkZ + 8f, 2.6f));
            StartCoroutine(luc.Ignite(1.5f, 1f));
            yield return new WaitForSeconds(2.4f);
            yield return Say("Ga terug naar die dag. Geef hem de envelop.", 4.4f);

            LookHint.Hide();
            _heartInterval = 0f;
            sound.FadeOut(_pad, 1.5f);
            sound.FadeOut(_air, 1.5f);
            yield return ScreenFader.Instance.Fade(1f, 1.8f, Color.white);
            SceneFlow.StartSecondChance();
        }

        // =====================================================================
        // FINALE
        // =====================================================================

        private IEnumerator Finale(bool good)
        {
            _air = sound.Loop(Synth.Sound.Air, 0.35f, 3f);
            _pad = sound.Loop(Synth.Sound.Pad, 0.55f, 5f);
            foreach (var tab in _tableaux) SetTableauAlpha(tab, 0f);
            ShowKnot(ForkZ, 1.2f);
            StartCoroutine(_amb.FadeAll(0f, 1f, 5f));
            yield return ScreenFader.Instance.Fade(0f, 3f, Color.black);

            yield return Say("Terug uit de darm. Nu kijken we vooruit.", 4f);
            _labelsOn = true;
            foreach (var tab in _tableaux) StartCoroutine(ShowTableau(tab, tab.age == Age0 ? 1f : 0.22f, 2f, true));
            if (_flame != null) _flame.Play();
            sound.Play2D(Synth.Sound.Whoosh, 0.5f);
            yield return Say("Dit is de levensdraad van Luc. Elke stap vooruit is een jaar.", 5f);

            var t57 = Find(57);
            if (t57 != null) sound.PlayAt(Synth.Sound.Bell1, TableauWorld(t57), 0.7f);
            yield return Say("Naast je staat Luc. Vandaag zevenenvijftig.", 4f);
            StartHeart(1.0f, _knot);
            yield return Say("Voor je, op de draad: een knoop. De poliep. Hij groeit, maar Luc voelt niets.", 5.6f);

            // Tot vlak voor de knoop – het moment van de envelop. Niet te dichtbij: het stuk draad tussen jou en de
            // knoop moet goed zichtbaar blijven (daarover brandt in het slechte einde het lontje naar je toe).
            StartCoroutine(ScaleTo(_knot, 2.2f, 3f));
            yield return TravelTo(ForkZ - 4.3f, 0.6f);
            sound.PlayAt(Synth.Sound.Chime, _envelope.transform.position, 0.6f);
            yield return Say("En hier ligt de envelop.", 3f);
            yield return Say(good
                ? "Jij gaf hem aan Luc. Vijf minuten, een staafje, de brievenbus."
                : "Hij belandde in de vuilbak. Niemand die het merkte.", 5f);

            _tickInterval = 1f;
            StartCoroutine(ClockTicks());
            yield return WaitForPull("Trek aan de draad (trekker).", "Klik om aan de draad te trekken.", 8f);

            // Spanning (de klok tikt steeds sneller), dan stilte
            sound.Play2D(Synth.Sound.Riser, 0.85f);
            _thread.SetTremble(0.03f);
            StartHeart(0.5f, _knot);
            float rt = 0f;
            while (rt < 2.8f) { rt += Time.deltaTime; _tickInterval = Mathf.Lerp(0.8f, 0.18f, rt / 2.8f); yield return null; }
            _ticking = false;
            _thread.SetTremble(0f);
            _heartInterval = 0f;
            sound.FadeOut(_pad, 0.3f);
            sound.FadeOut(_air, 0.3f);
            yield return new WaitForSeconds(0.9f);

            if (good) yield return GoodEnding(); else yield return BadEnding();
        }

        private IEnumerator ClockTicks()
        {
            _ticking = true;
            while (_ticking)
            {
                var clock = _amb != null ? _amb.Clock : null;
                if (clock != null) sound.PlayAt(Synth.Sound.Tick, clock.position, 0.7f, 1f, 4f, 50f);
                yield return new WaitForSeconds(_tickInterval);
            }
        }

        // ---------------------------------------------------------------- slecht

        private IEnumerator BadEnding()
        {
            Vector3 knotWorld = _knot.position;

            // De knoop zwelt op en wordt donker…
            float t = 0f;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                _knot.localScale = Vector3.one * Mathf.Lerp(2.2f, 3.6f, t / 0.5f);
                _knotMat.SetColor("_BaseColor", Color.Lerp(new Color(0.9f, 0.08f, 0.05f), new Color(0.35f, 0.02f, 0.02f), t / 0.5f));
                yield return null;
            }

            // …DONDER, bliksem slaat in, de draad knapt
            sound.Play2D(Synth.Sound.Thunder, 1f);
            sound.PlayAt(Synth.Sound.Snap, knotWorld, 1f, 1f, 1f, 40f);
            Haptic(1f, 0.5f);
            StartCoroutine(Lightning(knotWorld));
            ScreenFader.Instance.SetImmediate(0.85f, Color.white);
            StartCoroutine(ScreenFader.Instance.Fade(0f, 0.7f, Color.white));
            Fx.Burst(knotWorld, 160, new Color(1f, 0.45f, 0.15f), 2.2f, 0.035f, 0.6f, 0.05f, 1.6f);
            _knot.gameObject.SetActive(false);
            StartCoroutine(_thread.Snap(ForkZ));
            StartCoroutine(FallAway(_envelope.transform, 2.5f));
            StartCoroutine(_amb.FutureFallsAway(ForkZ));

            // Er ís geen toekomst meer: alles verderop dooft uit, van dichtbij naar ver
            var dm = _dust.main; dm.startColor = new Color(0.45f, 0.4f, 0.38f, 0.35f);
            _drone = sound.Loop(Synth.Sound.Drone, 0.65f, 3f);
            StartCoroutine(DistantThunder());
            StartAsh();
            yield return new WaitForSeconds(0.9f);
            foreach (var tab in _tableaux)
            {
                if (tab.z <= ForkZ) continue;
                StartCoroutine(CrumbleTableau(tab, 0.6f));
                yield return new WaitForSeconds(0.35f);
            }
            for (int age = Age0; age <= AgeEnd; age++)
                if (YearZ(age) > ForkZ) _yearMarkers[age - Age0].gameObject.SetActive(false);
            StartCoroutine(_amb.SnapOtherThreads(_now, sound, 3));
            yield return new WaitForSeconds(2.4f);

            // Het losse eind aan jouw kant begint te smeulen en brandt terug naar je hand
            StartHeart(1.0f, _hand);
            yield return Say("Luc voelt niets. Maar zijn tijd brandt stilletjes op.", 5f);
            yield return Burn(ForkZ, _now + 0.9f, 9f);

            // Het lontje bereikt je hand: laatste hartslag, stilte
            yield return new WaitForSeconds(0.4f);
            _heartInterval = 0f;
            sound.FadeOut(_drone, 2.5f);
            Haptic(0.4f, 0.3f);
            yield return new WaitForSeconds(3f);

            yield return Say("Tegen dat Luc iets voelde, was het te laat.", 4.6f);
            yield return Say("Vanaf vijftig krijg je elke twee jaar zo'n envelop. Gratis.", 5f);
            yield return Say("Maar dit verhaal is nog niet af.", 3.6f);
            yield return ScreenFader.Instance.Fade(1f, 2.5f, Color.black);
            sound.FadeOut(_air, 1f);
            SceneFlow.ReturnToIrl();
        }

        /// <summary>Een gloeiend lontje dat van <paramref name="fromZ"/> terug naar <paramref name="toZ"/> brandt en as achterlaat.</summary>
        private IEnumerator Burn(float fromZ, float toZ, float duration)
        {
            float originUv = _thread.UvAt(fromZ);
            float targetUv = _thread.UvAt(toZ);
            float reachMax = Mathf.Max(0.001f, originUv - targetUv);
            float t = 0f, nextSpark = 0f, nextCrackle = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                _thread.SetWave(AshColor, Ember, originUv, Mathf.Max(0.0001f, reachMax * k));
                float z = Mathf.Lerp(fromZ, toZ, k);
                Vector3 at = _thread.WorldAt(z);
                if (t >= nextSpark) { Fx.Burst(at, 12, Ember, 0.4f, 0.02f, 0.4f, 0.01f, 0.9f); nextSpark = t + 0.12f; }
                if (t >= nextCrackle) { sound.PlayAt(Synth.Sound.Crumble, at, 0.35f, 0.55f, 1f, 15f); nextCrackle = t + 1.1f; }
                _heartInterval = Mathf.Lerp(1.0f, 2.0f, k);
                yield return null;
            }
            // Ook het lijntje naar je pols verbrandt
            Vector3 hand = _hand != null ? _hand.position : Vector3.zero;
            Fx.Burst(hand, 30, Ember, 0.6f, 0.025f, 0.3f, 0.02f, 1.2f);
            _thread.Settle(AshColor);
            yield return _thread.FadeTether(0.8f);
        }

        private void StartAsh()
        {
            var ash = Fx.NewSystem("As", null, new Vector3(0f, 7f, 4f));
            var am = ash.main; am.loop = true; am.duration = 5f; am.startLifetime = 14f; am.startSpeed = 0.15f;
            am.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.03f); am.startColor = new Color(0.5f, 0.42f, 0.4f, 0.5f);
            am.gravityModifier = 0.015f; am.simulationSpace = ParticleSystemSimulationSpace.World;
            var ae = ash.emission; ae.rateOverTime = 60f;
            var ashape = ash.shape; ashape.shapeType = ParticleSystemShapeType.Box; ashape.scale = new Vector3(18f, 1f, 18f);
            ash.Play();
        }

        private static IEnumerator FallAway(Transform tr, float duration)
        {
            if (tr == null) yield break;
            var r = tr.GetComponent<Renderer>();
            Vector3 p0 = tr.localPosition;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                tr.localPosition = p0 + Vector3.down * (1.2f * t * t);
                if (r != null) r.sharedMaterial.SetFloat("_Alpha", 1f - t / duration);
                yield return null;
            }
            tr.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- goed

        private IEnumerator GoodEnding()
        {
            Vector3 knotWorld = _knot.position;

            // Een gouden arts komt naast de draad staan en reikt naar de knoop
            var doc = GoldFigure.Create(figureModel, GoldFigure.Pose.Reach, 1.75f, _world, _knot.localPosition + new Vector3(0.9f, -_knot.localPosition.y, 0.5f), 180f,
                                        new Color(0.85f, 0.95f, 1f), 0f);
            Join(doc, GoldFigure.Anchor.RightHand, knotWorld + Vector3.right * 0.05f);
            sound.PlayAt(Synth.Sound.Whoosh, doc.transform.position + Vector3.up, 0.7f, 1.2f);
            yield return doc.Ignite(1.3f, 1f);

            // De knoop ontwart: hij draait steeds sneller en verdwijnt
            float t = 0f;
            Color c0 = _knotMat.GetColor("_BaseColor");
            while (t < 1.4f)
            {
                t += Time.deltaTime;
                float k = t / 1.4f;
                _knot.localRotation = Quaternion.Euler(k * 200f, 0f, Time.time * 25f + k * k * 1440f);
                _knot.localScale = Vector3.one * Mathf.Lerp(2.2f, 0f, k * k);
                _knotMat.SetColor("_BaseColor", Color.Lerp(c0, ThreadGold, k));
                yield return null;
            }
            _knot.gameObject.SetActive(false);

            // POP → goud loopt over de draad, FANFARE, vuurwerk
            sound.PlayAt(Synth.Sound.Pop, knotWorld, 1f);
            sound.Play2D(Synth.Sound.Chime, 0.8f);
            Haptic(0.5f, 0.2f);
            Fx.Burst(knotWorld, 220, new Color(1f, 0.85f, 0.4f), 1.6f, 0.04f, -0.05f, 0.05f, 2.2f);
            ScreenFader.Instance.SetImmediate(0.4f, new Color(1f, 0.85f, 0.5f));
            StartCoroutine(ScreenFader.Instance.Fade(0f, 1.2f, new Color(1f, 0.85f, 0.5f)));
            sound.Play2D(Synth.Sound.Fanfare, 0.95f);
            StartCoroutine(GoldSpread());
            StartCoroutine(_amb.Brighten());
            StartCoroutine(Fireworks(9));
            var dm = _dust.main; dm.startColor = new Color(1f, 0.85f, 0.45f, 0.75f);
            yield return new WaitForSeconds(2.2f);
            _pad = sound.Loop(Synth.Sound.PadBright, 0.5f, 6f);
            _air = sound.Loop(Synth.Sound.Air, 0.3f, 4f);
            yield return Say("Er zat bloed in de staal dat niemand kon zien. Bij de coloscopie werd de poliep weggenomen, nog vóór het kanker werd.", 7.5f);
            StartCoroutine(doc.FadeTo(0f, 2f));

            // De toekomst licht op terwijl je erlangs reist
            yield return LightStop(58, "Een jaar later wordt Luc opa.");
            yield return LightStop(60, "Zestig. Het hele gezin is er.");
            StartCoroutine(Fireworks(4));
            yield return LightStop(62, "Zondagse wandelingen, hand in hand.");
            yield return LightStop(65, "Gewoon… tijd. Samen.");

            // De kaars: de draad klimt eromheen en ontsteekt de vlam
            yield return TravelTo(CandleZ - 4.6f, 0.8f);
            StartCoroutine(ShowTableau(Find(70), 1f, 2f, true));
            var spiral = new List<Vector3>();
            Vector3 c = new Vector3(0f, 0f, CandleZ);
            for (int i = 0; i <= 36; i++)
            {
                float k = i / 36f, a = k * Mathf.PI * 2f * 3f + Mathf.PI;
                spiral.Add(c + new Vector3(Mathf.Cos(a) * 0.32f, 1.0f + k * 1.55f, Mathf.Sin(a) * 0.32f));
            }
            _thread.SetEnd(CandleZ - 1.2f);
            float g = 0f;
            while (g < 3f)
            {
                g += Time.deltaTime;
                int n = Mathf.Clamp(Mathf.RoundToInt(spiral.Count * g / 3f), 1, spiral.Count);
                _thread.SetExtra(spiral.GetRange(0, n));
                yield return null;
            }
            if (_flame != null) _flame.Play();
            sound.PlayAt(Synth.Sound.Chime, _flame.transform.position, 1f, 0.8f);
            sound.PlayAt(Synth.Sound.Whoosh, _flame.transform.position, 0.6f, 1.4f);
            Fx.Burst(_flame.transform.position, 260, new Color(1f, 0.8f, 0.4f), 2.5f, 0.05f, 0.15f, 0.1f, 2.4f);
            StartCoroutine(Fireworks(6));

            // De familie rond de kaars zwaait echt naar je
            var tab70 = Find(70);
            if (tab70 != null && waveClip != null)
                foreach (var f in tab70.figures)
                {
                    var live = GoldFigure.CreateLive(figureModel, waveClip, f.Height, _world, f.transform.localPosition, f.transform.localEulerAngles.y, GoldFigure.Gold, Random.Range(0f, 2f), 0f);
                    StartCoroutine(live.FadeTo(1f, 0.8f));
                    StartCoroutine(f.FadeTo(0f, 0.8f));
                }
            yield return Say("Zeventig. Dertien jaar extra, door één test van vijf minuten.", 5.5f);
            yield return Say("Vanaf vijftig krijg je elke twee jaar zo'n envelop. Gratis.", 5f);
            yield return Say("Jij hield de draad vast.", 4f);

            sound.FadeOut(_pad, 3f);
            sound.FadeOut(_air, 3f);
            yield return ScreenFader.Instance.Fade(1f, 3f, new Color(1f, 0.92f, 0.75f));
            ScreenFader.Instance.SetImmediate(1f, Color.black);
            SceneFlow.ReturnToIrl();
        }

        /// <summary>Goud vertrekt bij de knoop en loopt over de hele draad (naar je hand én naar de toekomst).</summary>
        private IEnumerator GoldSpread()
        {
            yield return _thread.Wave(ThreadGold, new Color(1f, 0.95f, 0.75f), ForkZ, 1.05f, 3f);
            _thread.Settle(ThreadGold);
        }

        private IEnumerator LightStop(int age, string text)
        {
            var tab = Find(age);
            float target = (tab != null ? tab.z : YearZ(age)) - (age == 60 ? 0f : 0.3f); // naast/tussen de figuren stoppen
            yield return TravelTo(target, 0.9f);
            if (tab != null)
            {
                sound.PlayAt(Synth.Sound.Chime, TableauWorld(tab) + Vector3.up * 0.3f, 0.8f, 1f + (age - 58) * 0.03f);
                Fx.Burst(TableauWorld(tab), 90, new Color(1f, 0.85f, 0.45f), 0.8f, 0.03f, -0.03f, 0.5f, 2f);
            }
            StartCoroutine(ShowTableau(tab, 1f, 1.4f, true));
            yield return Say(text, 4f);
        }
    }
}
