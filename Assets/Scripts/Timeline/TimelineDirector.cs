using System.Collections;
using System.Collections.Generic;
using Oncologie.Core;
using Oncologie.Dialogue;
using Oncologie.IRL;
using UnityEngine;
using UnityEngine.XR;

namespace Oncologie.Timeline
{
    /// <summary>
    /// "De Draad" – de abstracte zwarte kamer, volledig 360°.
    ///
    /// De tijd is een RING rondom de speler: 57 staat voor je, de toekomst loopt rond je heen (achter je rug),
    /// het verleden komt uit de diepte onder je voeten omhoog. Je staat stil op een doorzichtige schijf en draait
    /// zelf mee met "nu" (een lichtparel op de draad, met een lijntje aan je pols). Geluiden komen uit de richting
    /// waar iets gebeurt, zodat je weet waar je moet kijken.
    ///
    /// PROLOOG (de haak, vóór de keuken): je staat ÍN een reusachtige gouden Luc. Boven je klopt zijn hart, rond je
    ///   kronkelt zijn dikke darm, vlak bij je voeten klopt een rood puntje. Hij krimpt tot een gewone man voor je.
    ///   De draad verschijnt rondom je, zijn toekomst licht op in een kring. "Die iemand… ben jij." Trek aan de draad.
    /// FINALE (na de darm): je volgt de draad rondom je. Bij de vork (de envelop) trek je aan de draad en het BREEKT:
    ///   - slecht: donder van boven, bliksem, de draad knapt en glipt uit je hand, as valt rondom, de poliep zakt onder
    ///     je voeten en groeit, de toekomst rondom je valt tot stof, het hart onder je stopt, een rouwkaart.
    ///   - goed: een gouden arts haalt de poliep weg, de draad wordt goud, fanfare en vuurwerk rondom en boven je,
    ///     de toekomst licht op rondom je, de draad spiraalt omhoog naar een vlam boven je hoofd, de familie zwaait rondom.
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

        // ---- het verhaal in jaren
        private const int Age0 = 57;            // Luc is vandaag 57
        private const int AgeEnd = 70;          // de draad (goed einde) loopt tot 70
        private const float ForkT = 0.55f;      // het moment van de envelop
        private const float DeathT = 3.4f;      // slecht einde: hier rafelt de draad af
        private static float T(int age) => age - Age0;

        // ---- de ring
        private const float RingRadius = 1.75f;
        private const float RingHeight = 1.05f;
        private const float DegPerYear = 25f;   // 57 = recht voor je, 70 = 325° (links-voor), de rest loopt achter je
        private const float TableauRadius = 3.4f;
        private const float SceneOffset = 11f;  // scènes staan iets naast hun jaartal, zodat het label ze niet bedekt

        private static readonly Color NarratorColor = new Color(1f, 0.82f, 0.35f);
        private static readonly Color ThreadRed = new Color(1f, 0.12f, 0.08f);
        private static readonly Color ThreadGold = new Color(1f, 0.78f, 0.3f);
        private static readonly Color ThreadDead = new Color(0.25f, 0.06f, 0.05f);

        private Transform _world, _cam, _hand, _bead;
        private TimelineThread _thread, _ghost;
        private float _now;
        private bool _fast, _menu;
        private Transform _polyp;
        private bool _polypRides;
        private float _heartInterval;
        private Transform _heartSource;
        private Coroutine _heartRoutine;
        private AudioSource _pad, _air, _drone;
        private ParticleSystem _dust;
        private bool _prevXrPress;

        private class Tableau
        {
            public int age;
            public float angle;
            public readonly List<GoldFigure> figures = new List<GoldFigure>();
            public readonly List<Renderer> props = new List<Renderer>();
            public CanvasGroup label;
            public Vector3 Center => new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), 0f, Mathf.Cos(angle * Mathf.Deg2Rad)) * TableauRadius;
        }

        private readonly List<Tableau> _tableaux = new List<Tableau>();
        private readonly List<CanvasGroup> _yearLabels = new List<CanvasGroup>();
        private GameObject _envelope;
        private ParticleSystem _flame;

        // =====================================================================
        // Pad van de draad
        // =====================================================================

        private static float AngleOf(float t) => t * DegPerYear;

        /// <summary>Punt op de draad voor jaar t (0 = 57). Vóór 0 komt de draad uit de diepte omhoog (het verleden).</summary>
        private static Vector3 Path(float t)
        {
            float a = AngleOf(t) * Mathf.Deg2Rad;
            float r = RingRadius;
            float y = RingHeight + 0.05f * Mathf.Sin(t * 2.1f);
            if (t < 0f) { y = RingHeight + t * 1.5f; r = RingRadius + (-t) * 0.25f; }
            return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
        }

        private static Vector3 OnCircle(float angleDeg, float radius, float y = 0f)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * radius, y, Mathf.Cos(a) * radius);
        }

        /// <summary>Kijkrichting (yaw) van een figuur op deze hoek die naar het midden (de speler) kijkt.</summary>
        private static float FaceCenter(float angleDeg) => angleDeg + 180f;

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
            yield return part == SceneFlow.TimelinePart.Finale ? Finale(choice == ScreeningChoice.InsistedKeys) : Prologue();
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
                    if (t.name.Contains("Right") && t.name.Contains("Controller")) { _hand = t; break; }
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
            _world = new GameObject("Wereld").transform;

            // Doorzichtige vloer: alleen gouden cirkels, zodat je ook naar beneden de diepte in kijkt
            var rimMat = WorldUI.Unlit(new Color(0.9f, 0.62f, 0.22f), false, true);
            var faint = WorldUI.Unlit(new Color(0.35f, 0.24f, 0.09f), false, true);
            Circle("Vloer_Rand", 1.26f, 1.31f, rimMat, 0.003f);
            Circle("Vloer_Ring1", 0.84f, 0.86f, faint, 0.002f);
            Circle("Vloer_Ring2", 0.42f, 0.44f, faint, 0.002f);

            // Gouden stof rondom, boven én onder je
            _dust = Fx.NewSystem("Stof", _world, new Vector3(0f, 1f, 0f));
            var main = _dust.main;
            main.loop = true; main.prewarm = true; main.duration = 10f;
            main.startLifetime = 18f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.07f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.04f);
            main.startColor = new Color(1f, 0.75f, 0.35f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 1200;
            var em = _dust.emission; em.rateOverTime = 65f;
            var sh = _dust.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(30f, 16f, 30f);
            _dust.Play();

            // De levensdraad (ring rondom de speler)
            _thread = new GameObject("Levensdraad").AddComponent<TimelineThread>();
            _thread.transform.SetParent(_world, false);
            _thread.Init(Path, -1.6f, part == SceneFlow.TimelinePart.Prologue ? -0.01f : T(AgeEnd), ThreadRed);
            _thread.Hand = _hand;

            // "Nu": een lichtparel op de draad
            _bead = new GameObject("Nu").transform;
            _bead.SetParent(_world, false);
            _bead.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere(0.5f, 10, 14, FaceUV.Tiled(1f));
            _bead.gameObject.AddComponent<MeshRenderer>().sharedMaterial = HoloMaterial(new Color(1f, 0.9f, 0.7f), 1f);
            _bead.localScale = Vector3.one * 0.06f;

            // Jaartallen op de ring
            for (int age = Age0; age <= AgeEnd; age++)
            {
                float t = T(age);
                Vector3 p = Path(t);
                Vector3 tan = (Path(t + 0.05f) - Path(t - 0.05f)).normalized;
                var m = new GameObject("Jaar_" + age).transform;
                m.SetParent(_world, false);
                m.localPosition = p;
                m.localRotation = Quaternion.LookRotation(tan);
                var ring = new GameObject("Ring");
                ring.transform.SetParent(m, false);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ring.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(0.045f, 0.06f, 32);
                ring.AddComponent<MeshRenderer>().sharedMaterial = rimMat;
                var lab = MakeLabel(_world, age.ToString(), p + Vector3.up * 0.24f, 64, 0.0016f);
                lab.alpha = part == SceneFlow.TimelinePart.Prologue ? 0f : 0.8f;
                _yearLabels.Add(lab);
            }

            // De envelop boven de vork
            _envelope = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(_envelope.GetComponent<Collider>());
            _envelope.name = "Envelop";
            _envelope.transform.SetParent(_world, false);
            _envelope.transform.localPosition = Path(ForkT) + Vector3.up * 0.65f;
            _envelope.transform.localScale = new Vector3(0.32f, 0.21f, 0.012f);
            _envelope.GetComponent<Renderer>().sharedMaterial = HoloMaterial(ThreadGold, 0.3f);

            BuildTableaux(part);

            // De poliep
            var p0 = new GameObject("Poliep");
            p0.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere(0.5f, 12, 16, FaceUV.Tiled(1f));
            p0.AddComponent<MeshRenderer>().sharedMaterial = HoloMaterial(new Color(1f, 0.08f, 0.06f), 0.7f);
            _polyp = p0.transform;
            _polyp.SetParent(_world, false);
            _polyp.localScale = Vector3.one * 0.045f;
            _polyp.gameObject.SetActive(false);

            SetNow(0f);
        }

        private void Circle(string name, float inner, float outer, Material m, float y)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(inner, outer, 72);
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            go.transform.position = new Vector3(0f, y, 0f);
        }

        private static Material HoloMaterial(Color c, float fill, bool doubleSided = false)
        {
            var m = new Material(Resources.Load<Shader>("IRL/Hologram"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Fill", fill);
            m.SetFloat("_Lines", 0f);
            m.SetFloat("_ScanY", -100f);
            m.SetFloat("_Cull", doubleSided ? 0f : 2f);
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
            if (t != null) t.props.Add(r);
            return r;
        }

        private static Vector3 Dir(float yaw, Vector3 local) => Quaternion.Euler(0f, yaw, 0f) * local;

        /// <summary>Verschuift figuur <paramref name="mover"/> zodat zijn anker precies op <paramref name="target"/> valt (alleen horizontaal).</summary>
        private static void Join(GoldFigure mover, GoldFigure.Anchor a, Vector3 target)
        {
            Vector3 d = target - mover.AnchorWorld(a);
            d.y = 0f;
            mover.transform.position += d;
        }

        private void BuildTableaux(SceneFlow.TimelinePart part)
        {
            // 57: verjaardag – Luc met zijn taart (in de proloog is Luc zelf het middelpunt)
            if (part == SceneFlow.TimelinePart.Finale)
            {
                var t = new Tableau { age = 57, angle = 0f };
                float yaw = FaceCenter(t.angle);
                var luc = Fig(t, GoldFigure.Pose.Hold, 1.75f, t.Center, yaw);
                Vector3 hands = (luc.AnchorWorld(GoldFigure.Anchor.LeftHand) + luc.AnchorWorld(GoldFigure.Anchor.RightHand)) * 0.5f;
                Prop(t, PrimitiveType.Cylinder, hands + Vector3.up * 0.05f, new Vector3(0.3f, 0.05f, 0.3f), Quaternion.identity, GoldFigure.Gold, 0.5f);
                _tableaux.Add(t);
            }

            // 58: Luc wordt opa – de baby ligt tussen zijn handen
            {
                var t = new Tableau { age = 58, angle = AngleOf(T(58)) + SceneOffset };
                float yaw = FaceCenter(t.angle);
                var luc = Fig(t, GoldFigure.Pose.Hold, 1.75f, t.Center, yaw);
                Vector3 hands = (luc.AnchorWorld(GoldFigure.Anchor.LeftHand) + luc.AnchorWorld(GoldFigure.Anchor.RightHand)) * 0.5f;
                Prop(t, PrimitiveType.Capsule, hands + Vector3.up * 0.06f, new Vector3(0.13f, 0.15f, 0.13f), Quaternion.Euler(0f, yaw + 90f, 90f), GoldFigure.Gold, 0.55f);
                _tableaux.Add(t);
            }

            // 60: zestig – het gezin juicht
            {
                var t = new Tableau { age = 60, angle = AngleOf(T(60)) + SceneOffset };
                float yaw = FaceCenter(t.angle);
                Vector3 c = t.Center;
                Fig(t, GoldFigure.Pose.Cheer, 1.75f, c, yaw);
                Fig(t, GoldFigure.Pose.Wave, 1.68f, c + Dir(yaw, new Vector3(0.85f, 0f, -0.3f)), yaw - 15f, waveClip, 1.1f);
                Fig(t, GoldFigure.Pose.Stand, 1.62f, c + Dir(yaw, new Vector3(-0.85f, 0f, -0.25f)), yaw + 15f);
                Fig(t, GoldFigure.Pose.Cheer, 1.05f, c + Dir(yaw, new Vector3(-0.45f, 0f, 0.55f)), yaw);
                t.label = MakeLabel(_world, "60", c + Vector3.up * 2.45f, 220, 0.003f);
                _tableaux.Add(t);
            }

            // 62: hand in hand met het kleinkind – de handen raken elkaar echt
            {
                var t = new Tableau { age = 62, angle = AngleOf(T(62)) + SceneOffset };
                float yaw = FaceCenter(t.angle);
                var luc = Fig(t, GoldFigure.Pose.HandDown, 1.75f, t.Center, yaw);
                Vector3 lucHand = luc.AnchorWorld(GoldFigure.Anchor.LeftHand);
                // kindhoogte zo kiezen dat zijn opgeheven hand op Luc's handhoogte uitkomt
                var probe = GoldFigure.Create(figureModel, GoldFigure.Pose.ReachUp, 1f, null, Vector3.zero, 0f, GoldFigure.Gold, 0f);
                float ratio = Mathf.Max(0.3f, probe.AnchorLocal(GoldFigure.Anchor.RightHand).y);
                Destroy(probe.gameObject);
                float h = Mathf.Clamp(lucHand.y / ratio, 0.85f, 1.35f);
                var kid = Fig(t, GoldFigure.Pose.ReachUp, h, t.Center + Dir(yaw, new Vector3(-0.5f, 0f, 0f)), yaw);
                Join(kid, GoldFigure.Anchor.RightHand, lucHand);
                _tableaux.Add(t);
            }

            // 65: samen op een bankje
            {
                var t = new Tableau { age = 65, angle = AngleOf(T(65)) + SceneOffset };
                float yaw = FaceCenter(t.angle);
                var luc = Fig(t, GoldFigure.Pose.Sit, 1.75f, t.Center, yaw);
                Fig(t, GoldFigure.Pose.Sit, 1.68f, t.Center + Dir(yaw, new Vector3(-0.62f, 0f, 0f)), yaw);
                float seat = Mathf.Max(0.35f, luc.HipHeight - 0.07f);
                Vector3 hip = luc.AnchorWorld(GoldFigure.Anchor.Hips);
                Prop(t, PrimitiveType.Cube, new Vector3(hip.x, seat - 0.03f, hip.z) + Dir(yaw, new Vector3(-0.31f, 0f, -0.04f)),
                     new Vector3(1.6f, 0.05f, 0.44f), Quaternion.Euler(0f, yaw, 0f), GoldFigure.Gold, 0.25f);
                _tableaux.Add(t);
            }

            // 70: de taart met de kaars van 70
            {
                var t = new Tableau { age = 70, angle = AngleOf(T(70)) + SceneOffset };
                Vector3 c = t.Center;
                Prop(t, PrimitiveType.Cylinder, c + Vector3.up * 0.5f, new Vector3(0.7f, 0.5f, 0.7f), Quaternion.identity, GoldFigure.Gold, 0.3f);
                Prop(t, PrimitiveType.Cylinder, c + Vector3.up * 1.25f, new Vector3(0.08f, 0.25f, 0.08f), Quaternion.identity, new Color(1f, 0.95f, 0.85f), 0.6f);
                _flame = Fx.NewSystem("Vlam_70", _world, c + Vector3.up * 1.55f);
                ConfigureFlame(_flame, 0.6f);
                t.label = MakeLabel(_world, "70", c + Vector3.up * 2.2f, 220, 0.003f);
                _tableaux.Add(t);
            }
        }

        private static void ConfigureFlame(ParticleSystem ps, float scale)
        {
            var fm = ps.main;
            fm.loop = true; fm.duration = 2f; fm.startLifetime = 0.9f; fm.startSpeed = 0.35f * scale;
            fm.startSize = new ParticleSystem.MinMaxCurve(0.08f * scale, 0.22f * scale); fm.startColor = new Color(1f, 0.6f, 0.2f, 1f);
            fm.simulationSpace = ParticleSystemSimulationSpace.World;
            var fe = ps.emission; fe.rateOverTime = 45f;
            var fs = ps.shape; fs.shapeType = ParticleSystemShapeType.Cone; fs.angle = 6f; fs.radius = 0.03f * scale;
            var fsz = ps.sizeOverLifetime; fsz.enabled = true; fsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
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
        // Tijd, invoer, Update
        // =====================================================================

        private void SetNow(float t)
        {
            _now = t;
            _thread.NowT = t;
            if (_bead != null) _bead.localPosition = Path(t);
        }

        /// <summary>"Nu" schuift rond de ring. Jaartallen die je passeert klinken uit hun eigen richting.</summary>
        private IEnumerator AdvanceTo(float t1, float yearsPerSecond = 0.45f)
        {
            float from = _now, dur = Mathf.Max(0.8f, Mathf.Abs(t1 - from) / yearsPerSecond * 1.3f), t = 0f;
            int nextAge = Age0 + Mathf.Max(0, Mathf.CeilToInt(from + 0.01f));
            while (t < dur)
            {
                t += Time.deltaTime;
                SetNow(Mathf.Lerp(from, t1, Mathf.SmoothStep(0f, 1f, t / dur)));
                if (nextAge <= AgeEnd && _now >= T(nextAge))
                {
                    sound.PlayAt(Synth.Sound.Bell1 + (nextAge - Age0) % 6, _world.TransformPoint(Path(T(nextAge))), 0.5f);
                    nextAge++;
                }
                yield return null;
            }
            SetNow(t1);
        }

        private void Update()
        {
            if (_polyp != null && _polypRides) _polyp.localPosition = Path(_now + 0.25f) * 0.86f + Vector3.up * 0.95f * 0.14f;
            if (_envelope != null) _envelope.transform.localRotation = Quaternion.Euler(0f, Time.time * 35f, 8f * Mathf.Sin(Time.time));

            if (Input.GetKeyDown(KeyCode.Tab)) _menu = !_menu;
            if (_menu)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) { Time.timeScale = 1f; SceneFlow.LoadTimeline(SceneFlow.TimelinePart.Finale, ScreeningChoice.IgnoredTrash); }
                if (Input.GetKeyDown(KeyCode.Alpha2)) { Time.timeScale = 1f; SceneFlow.LoadTimeline(SceneFlow.TimelinePart.Finale, ScreeningChoice.InsistedKeys); }
                if (Input.GetKeyDown(KeyCode.Alpha3)) { Time.timeScale = 1f; SceneFlow.LoadTimeline(SceneFlow.TimelinePart.Prologue, ScreeningChoice.None); }
                if (Input.GetKeyDown(KeyCode.Alpha4)) { Time.timeScale = 1f; SceneFlow.ResetSession(); SceneFlow.ReloadIrl(); }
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
            GUILayout.BeginArea(new Rect(10, 10, 340, 150), GUI.skin.box);
            GUILayout.Label("<b>DE DRAAD – zwarte kamer (360°)</b>");
            GUILayout.Label("1 = finale slecht      2 = finale goed");
            GUILayout.Label("3 = proloog (haak)    4 = naar de keuken");
            GUILayout.Label($"F = 4× sneller ({(_fast ? "aan" : "uit")})  ·  klik/spatie = trekken");
            GUILayout.EndArea();
        }

        /// <summary>Trekker of grip op een controller, of klik/spatie op desktop (enkel op het moment van indrukken).</summary>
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

        private static void Haptic(float amplitude, float seconds)
        {
            var devs = new List<InputDevice>();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, devs);
            foreach (var d in devs) d.SendHapticImpulse(0, amplitude, seconds);
        }

        /// <summary>Wacht tot de speler aan de draad trekt (of na een tijdje vanzelf). De draad wordt even strak getrokken.</summary>
        private IEnumerator WaitForPull(string hintVR, string hintDesktop, float timeout)
        {
            HintDisplay.Show(PlayerRigSelector.IsVR ? hintVR : hintDesktop);
            float t = 0f;
            _prevXrPress = true; // een al ingedrukte knop telt niet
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
            yield return new WaitForSeconds(seconds);
        }

        private Tableau Find(int age) => _tableaux.Find(t => t.age == age);

        private IEnumerator ShowTableau(Tableau t, float alpha, float duration, bool scanIn)
        {
            if (t == null) yield break;
            foreach (var f in t.figures) StartCoroutine(scanIn ? f.Ignite(duration, alpha) : f.FadeTo(alpha, duration));
            foreach (var r in t.props) StartCoroutine(FadeProp(r, alpha, duration));
            if (t.label != null) StartCoroutine(FadeGroup(t.label, alpha, duration));
            yield return new WaitForSeconds(duration);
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

        private void SetTableauAlpha(Tableau t, float a)
        {
            foreach (var f in t.figures) f.SetAlpha(a);
            foreach (var r in t.props) r.sharedMaterial.SetFloat("_Alpha", a);
            if (t.label != null) t.label.alpha = a;
        }

        private Vector3 TableauWorld(Tableau t) => _world.TransformPoint(t.Center + Vector3.up * 1.2f);

        private IEnumerator CrumbleTableau(Tableau t)
        {
            if (t == null) yield break;
            sound.PlayAt(Synth.Sound.Crumble, TableauWorld(t), 0.9f, 0.9f);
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
                var src = _heartSource != null && _heartSource.gameObject.activeInHierarchy ? _heartSource : _polyp;
                Vector3 at = src != null ? src.position : (_cam != null ? _cam.position : Vector3.zero);
                sound.PlayAt(Synth.Sound.Heartbeat, at, 0.95f, 1f, 1.5f, 40f);
                if (src != null) StartCoroutine(Pulse(src));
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
                tr.localScale = s0 * (1f + 0.18f * Mathf.Sin(t / 0.35f * Mathf.PI));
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

        private static IEnumerator MoveTo(Transform tr, Vector3 to, float duration)
        {
            Vector3 from = tr.localPosition;
            float t = 0f;
            while (t < duration) { t += Time.deltaTime; tr.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, t / duration)); yield return null; }
            tr.localPosition = to;
        }

        private IEnumerator Lightning(Vector3 target)
        {
            var go = new GameObject("Bliksem");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Fx.GlowMaterial(new Color(0.85f, 0.9f, 1f), 3f, false);
            lr.widthMultiplier = 0.18f;
            lr.useWorldSpace = true;
            var pts = new List<Vector3>();
            Vector3 top = target + new Vector3(0.8f, 18f, 0.6f);
            for (int i = 0; i <= 16; i++)
            {
                float k = i / 16f;
                Vector3 p = Vector3.Lerp(top, target, k);
                if (i > 0 && i < 16) p += new Vector3(Random.Range(-0.7f, 0.7f), 0f, Random.Range(-0.7f, 0.7f)) * (1f - k * 0.5f);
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
                yield return new WaitForSeconds(Random.Range(5f, 9f));
                sound.PlayAt(Synth.Sound.Thunder, OnCircle(Random.Range(0f, 360f), 25f, Random.Range(6f, 14f)), 0.55f, Random.Range(0.7f, 0.95f), 5f, 80f);
            }
        }

        /// <summary>Vuurwerk rondom en boven je (360°).</summary>
        private IEnumerator Fireworks(int count, bool overhead = false)
        {
            Color[] cols = { new Color(1f, 0.8f, 0.35f), new Color(1f, 0.95f, 0.8f), new Color(1f, 0.55f, 0.25f) };
            for (int i = 0; i < count; i++)
            {
                Vector3 at = overhead
                    ? OnCircle(Random.Range(0f, 360f), Random.Range(0f, 4f), Random.Range(7f, 11f))
                    : OnCircle(Random.Range(0f, 360f), Random.Range(7f, 14f), Random.Range(4f, 9f));
                Fx.Burst(at, 220, cols[i % cols.Length], 3.2f, 0.07f, 0.25f, 0.1f, 2.6f);
                sound.PlayAt(Synth.Sound.Pop, at, 0.8f, Random.Range(0.5f, 0.8f), 4f, 60f);
                sound.PlayAt(Synth.Sound.Bell1 + i % 6, at, 0.35f, 1f, 4f, 60f);
                yield return new WaitForSeconds(Random.Range(0.25f, 0.6f));
            }
        }

        // =====================================================================
        // PROLOOG – de haak: in Luc
        // =====================================================================

        private IEnumerator Prologue()
        {
            const float giantScale = 12f;
            foreach (var tab in _tableaux) SetTableauAlpha(tab, 0f);
            _envelope.SetActive(false);
            _bead.gameObject.SetActive(false);
            _thread.SetAlpha(0f);

            // De reus: Luc, 21 m groot, met de speler ter hoogte van zijn buik
            var giantRoot = new GameObject("Luc_Reus").transform;
            giantRoot.SetParent(_world, false);
            Vector3 polypLocal = AnatomyHologram.AimLocal + new Vector3(0f, 0.02f, 0.01f);
            float feetY = 0.75f - polypLocal.y * giantScale;
            giantRoot.localPosition = new Vector3(0f, feetY, 0f);
            var luc = GoldFigure.Create(figureModel, GoldFigure.Pose.Stand, 1.75f * giantScale, giantRoot, Vector3.zero, 0f, GoldFigure.Gold, 0f, null, 1f, true);

            // Zijn dikke darm rondom de speler
            var colon = new GameObject("Darm").transform;
            colon.SetParent(giantRoot, false);
            var colonPts = new List<Vector3>();
            foreach (var p in AnatomyHologram.ColonPath) colonPts.Add(p * giantScale);
            var colonMesh = new Mesh { name = "Darm_Reus" };
            colon.gameObject.AddComponent<MeshFilter>().sharedMesh = colonMesh;
            var colonMat = HoloMaterial(new Color(1f, 0.42f, 0.3f), 0.35f, true);
            colon.gameObject.AddComponent<MeshRenderer>().sharedMaterial = colonMat;

            // Zijn hart, hoog boven je
            var heart = new GameObject("Hart").transform;
            heart.SetParent(giantRoot, false);
            heart.localPosition = new Vector3(0.04f, 1.43f, 0.06f) * giantScale;
            heart.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere(0.5f, 14, 18, FaceUV.Tiled(1f));
            var heartMat = HoloMaterial(new Color(1f, 0.15f, 0.12f), 0.5f, true);
            heart.gameObject.AddComponent<MeshRenderer>().sharedMaterial = heartMat;
            heart.localScale = Vector3.one * 1.1f;

            // De poliep, vlak bij je voeten (in zijn sigmoïd)
            _polyp.SetParent(giantRoot, false);
            _polyp.localPosition = polypLocal * giantScale;
            _polyp.localScale = Vector3.one * 0.22f;
            _polyp.gameObject.SetActive(false);

            _air = sound.Loop(Synth.Sound.Air, 0.35f, 4f);
            _pad = sound.Loop(Synth.Sound.Pad, 0.5f, 6f);
            StartHeart(1.0f, heart);
            StartCoroutine(luc.Ignite(3f, 0.28f)); // binnenin: doorschijnend, als een röntgenbeeld
            yield return ScreenFader.Instance.Fade(0f, 3f, Color.black);

            yield return Say("Kijk rond. Je staat in het lichaam van Luc.", 4.6f);
            yield return Say("Boven je klopt zijn hart.", 3.6f);

            // De darm tekent zich rondom je
            sound.Play2D(Synth.Sound.Whoosh, 0.5f, 0.8f);
            Coroutine line = StartCoroutine(Say("Rondom jou kronkelt zijn dikke darm. Anderhalve meter lang.", 5.4f));
            float t = 0f;
            while (t < 3.5f)
            {
                t += Time.deltaTime;
                MeshFactory.Tube(colonPts, AnatomyHologram.ColonRadius * giantScale, 14, 120, t / 3.5f, colonMesh);
                yield return null;
            }
            yield return line;

            // De poliep
            _polyp.gameObject.SetActive(true);
            StartHeart(0.9f, _polyp);
            yield return Say("En vlak bij je voeten… groeit iets wat hij niet voelt.", 5.4f);
            StartHeart(1.0f, heart);

            // Hij krimpt tot een gewone man, voor je
            sound.Play2D(Synth.Sound.Whoosh, 0.9f, 0.6f);
            Vector3 fromPos = giantRoot.localPosition, toPos = new Vector3(0f, 0f, 2.9f);
            t = 0f;
            while (t < 4.5f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 4.5f);
                float s = Mathf.Lerp(1f, 1f / giantScale, 1f - Mathf.Pow(1f - k, 3f));
                giantRoot.localScale = Vector3.one * s;
                giantRoot.localPosition = Vector3.Lerp(fromPos, toPos, k);
                giantRoot.localRotation = Quaternion.Euler(0f, Mathf.Lerp(0f, 180f, k), 0f);
                yield return null;
            }
            StartCoroutine(luc.FadeTo(1f, 1f));
            StartCoroutine(FadeMat(colonMat, 0f, 2f));
            StartCoroutine(FadeMat(heartMat, 0f, 2f));
            _heartInterval = 0f;
            var label = MakeLabel(_world, Age0.ToString(), new Vector3(0f, 2.3f, 2.9f), 160, 0.0025f);
            StartCoroutine(FadeGroup(label, 1f, 1.5f));
            sound.PlayAt(Synth.Sound.Bell1, giantRoot.position + Vector3.up * 2f, 0.6f);
            yield return Say("Dit is Luc. Vandaag wordt hij zevenenvijftig. Hij voelt zich kerngezond.", 5.6f);

            // De draad verschijnt RONDOM je, zijn toekomst licht op in een kring
            StartCoroutine(FadeGroup(label, 0f, 1f));
            _thread.SetAlpha(1f);
            sound.Play2D(Synth.Sound.Chime, 0.5f);
            StartCoroutine(_thread.GrowTo(T(AgeEnd), 7f));
            line = StartCoroutine(Say("Rondom jou: zijn toekomst. Kijk maar. Alles hangt aan één draad.", 7.5f));
            int[] ages = { 58, 60, 62, 65, 70 };
            for (int i = 0; i < ages.Length; i++)
            {
                yield return new WaitForSeconds(1.2f);
                var tab = Find(ages[i]);
                if (tab == null) continue;
                StartCoroutine(ShowTableau(tab, 0.6f, 1.6f, true));
                StartCoroutine(FadeGroup(_yearLabels[ages[i] - Age0], 0.8f, 1f));
                sound.PlayAt(Synth.Sound.Bell2 + i, TableauWorld(tab), 0.7f);
                if (ages[i] == 70 && _flame != null) _flame.Play();
            }
            yield return line;

            // De draad begint te trillen
            sound.Play2D(Synth.Sound.Riser, 0.7f);
            _thread.SetTremble(0.02f);
            StartHeart(0.6f, _polyp);
            yield return Say("Vandaag beslist iemand hoe lang die draad nog is.", 4.6f);
            _thread.SetTremble(0.045f);

            // Alles dooft, behalve de draad
            sound.FadeOut(_pad, 1.2f);
            _heartInterval = 0f;
            foreach (var tab in _tableaux) StartCoroutine(ShowTableau(tab, 0f, 1.2f, false));
            foreach (var l in _yearLabels) StartCoroutine(FadeGroup(l, 0f, 1.2f));
            if (_flame != null) _flame.Stop();
            StartCoroutine(luc.FadeTo(0f, 1.2f));
            _polyp.gameObject.SetActive(false);
            _thread.SetTremble(0f);
            yield return new WaitForSeconds(1.4f);
            yield return Say("Die iemand… ben jij.", 3.6f);

            yield return WaitForPull("Trek aan de draad (trekker).", "Klik om aan de draad te trekken.", 8f);
            sound.Play2D(Synth.Sound.Whoosh, 1f, 0.8f);
            StartCoroutine(ScreenFader.Instance.Fade(1f, 1.3f, Color.black));
            yield return AdvanceTo(T(AgeEnd), 6f);
            sound.FadeOut(_air, 1f);
            yield return ScreenFader.Instance.ShowTitle("De Draad", "Een verhaal over vijf minuten.", 2.8f);
            yield return new WaitForSeconds(0.4f);
            SceneFlow.ResetSession();
            SceneFlow.ReloadIrl();
        }

        private static IEnumerator FadeMat(Material m, float to, float duration)
        {
            float from = m.GetFloat("_Alpha"), t = 0f;
            while (t < duration) { t += Time.deltaTime; m.SetFloat("_Alpha", Mathf.Lerp(from, to, t / duration)); yield return null; }
            m.SetFloat("_Alpha", to);
        }

        // =====================================================================
        // FINALE – de breuk
        // =====================================================================

        private IEnumerator Finale(bool good)
        {
            _air = sound.Loop(Synth.Sound.Air, 0.35f, 3f);
            _pad = sound.Loop(Synth.Sound.Pad, 0.55f, 5f);
            foreach (var tab in _tableaux) SetTableauAlpha(tab, 0f);
            yield return ScreenFader.Instance.Fade(0f, 3f, Color.black);

            yield return Say("Terug uit de darm. Nu kijken we vooruit.", 4f);
            foreach (var tab in _tableaux) StartCoroutine(ShowTableau(tab, tab.age == Age0 ? 1f : 0.2f, 2f, true));
            if (_flame != null) _flame.Play();
            sound.Play2D(Synth.Sound.Whoosh, 0.5f);
            yield return Say("Rondom jou loopt de levensdraad van Luc. Elke stap is een jaar. Draai mee.", 5.6f);

            _polyp.gameObject.SetActive(true);
            _polypRides = true;
            StartHeart(1.0f, _polyp);
            yield return Say("Luc is zevenenvijftig. En in zijn darm groeit, onopgemerkt, een poliep.", 5.6f);

            // Naar de vork – het moment van de envelop
            yield return AdvanceTo(ForkT, 0.3f);
            sound.PlayAt(Synth.Sound.Chime, _envelope.transform.position, 0.6f);
            yield return Say("En dan… de envelop.", 3f);
            yield return Say(good
                ? "Jij gaf de envelop aan Luc. Vijf minuten, een staafje, de brievenbus."
                : "De envelop belandde in de vuilbak. Niemand die het merkte.", 5.5f);

            yield return WaitForPull("Trek aan de draad om te zien wat er gebeurt (trekker).", "Klik om aan de draad te trekken.", 8f);

            // Spanning, dan stilte
            sound.Play2D(Synth.Sound.Riser, 0.85f);
            _thread.SetTremble(0.03f);
            StartHeart(0.55f, _polyp);
            yield return new WaitForSeconds(2.8f);
            _thread.SetTremble(0f);
            _heartInterval = 0f;
            sound.FadeOut(_pad, 0.3f);
            sound.FadeOut(_air, 0.3f);
            yield return new WaitForSeconds(0.9f);

            if (good) yield return GoodBreak(); else yield return BadBreak();
        }

        private IEnumerator BadBreak()
        {
            Vector3 forkWorld = _thread.WorldAt(ForkT);

            // DONDER van boven, bliksem, flits, de draad knapt en glipt uit je hand
            sound.Play2D(Synth.Sound.Thunder, 0.8f);
            sound.PlayAt(Synth.Sound.Thunder, new Vector3(0f, 14f, 0f), 0.7f, 0.9f, 3f, 60f);
            sound.PlayAt(Synth.Sound.Snap, forkWorld, 1f, 1f, 1f, 40f);
            Haptic(1f, 0.5f);
            StartCoroutine(Lightning(forkWorld));
            ScreenFader.Instance.SetImmediate(0.85f, Color.white);
            StartCoroutine(ScreenFader.Instance.Fade(0f, 0.7f, Color.white));
            Fx.Burst(forkWorld, 140, new Color(1f, 0.45f, 0.15f), 2.2f, 0.035f, 0.6f, 0.05f, 1.6f);
            _thread.SetEnd(DeathT);
            _thread.HideTether();
            StartCoroutine(_thread.Snap(ForkT, ThreadDead));
            StartCoroutine(FadeProp(_envelope.GetComponent<Renderer>(), 0f, 0.8f));
            _bead.gameObject.SetActive(false);

            // Wat had kunnen zijn: een flauwe grijze schim van de rest van de draad
            _ghost = new GameObject("Wat had kunnen zijn").AddComponent<TimelineThread>();
            _ghost.transform.SetParent(_world, false);
            _ghost.radius = 0.006f;
            _ghost.Init(Path, DeathT + 0.15f, T(AgeEnd), new Color(0.35f, 0.33f, 0.32f), 0.5f);
            _ghost.SetAlpha(0.35f);

            // De sfeer kantelt: as rondom, donder in de verte, een dreun
            var dm = _dust.main; dm.startColor = new Color(0.55f, 0.2f, 0.15f, 0.5f);
            _drone = sound.Loop(Synth.Sound.Drone, 0.7f, 3f);
            StartCoroutine(DistantThunder());
            var ash = Fx.NewSystem("As", null, new Vector3(0f, 9f, 0f));
            var am = ash.main; am.loop = true; am.duration = 5f; am.startLifetime = 16f; am.startSpeed = 0.15f;
            am.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.03f); am.startColor = new Color(0.5f, 0.35f, 0.3f, 0.6f);
            am.gravityModifier = 0.015f; am.simulationSpace = ParticleSystemSimulationSpace.World;
            var ae = ash.emission; ae.rateOverTime = 90f;
            var ashape = ash.shape; ashape.shapeType = ParticleSystemShapeType.Box; ashape.scale = new Vector3(22f, 1f, 22f);
            ash.Play();
            foreach (var tab in _tableaux) foreach (var f in tab.figures) f.SetColor(Color.Lerp(GoldFigure.Gold, GoldFigure.Ash, 0.5f));

            // De poliep zakt door de vloer en groeit onder je voeten
            _polypRides = false;
            StartCoroutine(MoveTo(_polyp, new Vector3(0f, -2.4f, 0f), 3f));
            StartCoroutine(ScaleTo(_polyp, 0.4f, 3f));
            yield return new WaitForSeconds(2.8f);

            StartHeart(1.0f, _polyp);
            yield return Say("Luc voelt niets. Onder hem groeit de poliep, jaar na jaar.", 5f);

            // De tijd loopt verder over de dode draad; de toekomst valt tot stof
            var ember = _bead;
            ember.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", new Color(0.6f, 0.15f, 0.08f));
            ember.gameObject.SetActive(true);
            yield return AdvanceTo(T(58), 0.3f);
            StartCoroutine(ScaleTo(_polyp, 0.9f, 2f));
            yield return CrumbleTableau(Find(58));
            yield return Say("Een toekomst die stilletjes verdwijnt.", 3.6f);

            yield return AdvanceTo(T(60) - 0.1f, 0.3f);
            StartCoroutine(ScaleTo(_polyp, 1.6f, 2f));
            StartHeart(1.4f, _polyp);
            yield return CrumbleTableau(Find(60));
            yield return Say("Darmkanker doet lang geen pijn.", 3.6f);

            // Het gerafelde einde; achter je valt de rest uiteen
            yield return AdvanceTo(DeathT, 0.25f);
            ember.gameObject.SetActive(false);
            StartCoroutine(ScaleTo(_polyp, 2.4f, 3f));
            StartHeart(1.9f, _polyp);
            foreach (int a in new[] { 62, 65, 70 }) { StartCoroutine(CrumbleTableau(Find(a))); yield return new WaitForSeconds(0.8f); }
            for (int a = 61; a <= AgeEnd; a++) StartCoroutine(FadeGroup(_yearLabels[a - Age0], 0.12f, 2f));
            yield return new WaitForSeconds(2f);

            // Het hart onder je stopt
            _heartInterval = 0f;
            sound.FadeOut(_drone, 2.5f);
            yield return new WaitForSeconds(2.6f);
            StartCoroutine(ScaleTo(_polyp, 0f, 2f));

            // Rouwkaart aan het einde van de draad
            var card = WorldUI.CreateCanvas("Rouwkaart", _world, new Vector2(700, 460), 0.0016f);
            card.transform.localPosition = Path(DeathT) * 1.15f + Vector3.up * 0.55f;
            card.gameObject.AddComponent<Billboard>();
            WorldUI.AddPanel(card.transform, new Color(0.02f, 0.02f, 0.02f, 0.95f), Vector2.zero, Vector2.one);
            WorldUI.AddPanel(card.transform, new Color(0.85f, 0.62f, 0.25f, 1f), new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.06f));
            WorldUI.AddText(card.transform, "In liefdevolle herinnering", 40, new Color(0.9f, 0.8f, 0.6f), TextAnchor.MiddleCenter, new Vector2(0, 0.62f), new Vector2(1, 0.9f));
            WorldUI.AddText(card.transform, "Luc", 96, new Color(1f, 0.85f, 0.55f), TextAnchor.MiddleCenter, new Vector2(0, 0.22f), new Vector2(1, 0.65f), default, default, FontStyle.Bold);
            var cg = card.GetComponent<CanvasGroup>(); cg.alpha = 0f;
            sound.PlayAt(Synth.Sound.Chime, card.transform.position, 0.3f, 0.5f);
            yield return FadeGroup(cg, 1f, 2.5f);
            yield return new WaitForSeconds(1.5f);
            yield return Say("Tegen dat Luc iets voelde, was het te laat.", 4.6f);
            yield return Say("Vanaf vijftig krijg je elke twee jaar zo'n envelop. Gratis.", 5f);
            yield return Say("Maar dit verhaal is nog niet af.", 3.6f);

            sound.PlayAt(Synth.Sound.Thunder, OnCircle(180f, 20f, 10f), 0.5f, 0.7f, 5f, 80f);
            yield return ScreenFader.Instance.Fade(1f, 2.5f, Color.black);
            sound.FadeOut(_air, 1f);
            SceneFlow.ReturnToIrl();
        }

        private IEnumerator GoodBreak()
        {
            Vector3 polypWorld = _polyp.position;

            // Een gouden arts verschijnt naast de poliep en haalt hem weg
            Vector3 polypLocal = _polyp.localPosition;
            // Buiten de ring, met zijn rechterarm (lokaal +X) naar binnen, naar de poliep
            float docAngle = Mathf.Atan2(polypLocal.x, polypLocal.z) * Mathf.Rad2Deg;
            var docT = new Tableau { age = 0 };
            var doc = GoldFigure.Create(figureModel, GoldFigure.Pose.Reach, 1.75f, _world, OnCircle(docAngle, 2.3f), docAngle + 90f,
                                        new Color(0.85f, 0.95f, 1f), 0f);
            Join(doc, GoldFigure.Anchor.RightHand, polypWorld);
            docT.figures.Add(doc);
            sound.PlayAt(Synth.Sound.Whoosh, doc.transform.position + Vector3.up, 0.7f, 1.2f);
            yield return doc.Ignite(1.3f, 1f);

            var loop = new GameObject("Lus");
            loop.transform.SetParent(_world, false);
            loop.transform.localPosition = polypLocal;
            loop.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(0.85f, 1f, 40);
            loop.AddComponent<MeshRenderer>().sharedMaterial = WorldUI.Unlit(new Color(0.85f, 0.95f, 1f), false, true);
            float t = 0f;
            while (t < 1.1f)
            {
                t += Time.deltaTime;
                loop.transform.localScale = Vector3.one * Mathf.Lerp(0.16f, 0.03f, Mathf.SmoothStep(0, 1, t / 1.1f));
                loop.transform.rotation = Quaternion.LookRotation(_cam.position - loop.transform.position) * Quaternion.Euler(90f, t * 200f, 0f);
                yield return null;
            }

            // POP → glinsters, de draad wordt goud, FANFARE, vuurwerk rondom
            sound.PlayAt(Synth.Sound.Pop, polypWorld, 1f);
            sound.Play2D(Synth.Sound.Chime, 0.8f);
            Haptic(0.5f, 0.2f);
            Fx.Burst(polypWorld, 200, new Color(1f, 0.85f, 0.4f), 1.6f, 0.04f, -0.05f, 0.05f, 2.2f);
            Destroy(loop);
            _polyp.gameObject.SetActive(false);
            _polypRides = false;
            ScreenFader.Instance.SetImmediate(0.45f, new Color(1f, 0.85f, 0.5f));
            StartCoroutine(ScreenFader.Instance.Fade(0f, 1.2f, new Color(1f, 0.85f, 0.5f)));
            sound.Play2D(Synth.Sound.Fanfare, 0.95f);
            StartCoroutine(_thread.ColorTo(ThreadGold, 2.5f));
            StartCoroutine(GoldWave());
            StartCoroutine(Fireworks(10));
            var dm = _dust.main; dm.startColor = new Color(1f, 0.85f, 0.45f, 0.75f);
            yield return new WaitForSeconds(2.2f);
            _pad = sound.Loop(Synth.Sound.PadBright, 0.5f, 6f);
            _air = sound.Loop(Synth.Sound.Air, 0.3f, 4f);
            yield return Say("Er zat bloed in de staal dat niemand kon zien. Bij de coloscopie werd de poliep weggenomen, nog vóór het kanker werd.", 7.5f);
            StartCoroutine(doc.FadeTo(0f, 2f));

            // De toekomst licht op, rondom je
            yield return LightStop(58, "Een jaar later wordt Luc opa.");
            yield return LightStop(60, "Zestig. Het hele gezin is er.");
            StartCoroutine(Fireworks(4));
            yield return LightStop(62, "Zondagse wandelingen, hand in hand.");
            yield return LightStop(65, "Gewoon… tijd. Samen.");
            yield return LightStop(70, "Zeventig.");

            // De draad spiraalt omhoog naar een vlam boven je hoofd – kijk omhoog
            var spiral = new List<Vector3>();
            float a0 = AngleOf(T(AgeEnd));
            for (int i = 1; i <= 60; i++)
            {
                float k = i / 60f;
                float ang = a0 + k * 720f;
                spiral.Add(OnCircle(ang, Mathf.Lerp(RingRadius, 0.15f, k * k), Mathf.Lerp(RingHeight, 7f, k)));
            }
            sound.Play2D(Synth.Sound.Riser, 0.5f);
            float g = 0f;
            while (g < 3.5f)
            {
                g += Time.deltaTime;
                int n = Mathf.Clamp(Mathf.RoundToInt(spiral.Count * g / 3.5f), 1, spiral.Count);
                _thread.SetExtra(spiral.GetRange(0, n));
                yield return null;
            }
            var sky = Fx.NewSystem("Vlam_Boven", _world, new Vector3(0f, 7.1f, 0f));
            ConfigureFlame(sky, 4f);
            sky.Play();
            sound.PlayAt(Synth.Sound.Chime, new Vector3(0f, 7f, 0f), 1f, 0.8f, 3f, 40f);
            Fx.Burst(new Vector3(0f, 7.2f, 0f), 300, new Color(1f, 0.8f, 0.4f), 3f, 0.06f, 0.15f, 0.2f, 2.6f);
            StartCoroutine(Fireworks(10, true));
            yield return Say("Kijk omhoog.", 2.6f);

            // De familie rondom je zwaait (levend)
            var live = new List<GoldFigure>();
            float[] heights = { 1.75f, 1.68f, 1.1f, 1.62f, 1.72f, 1.0f };
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f + 30f;
                var f = GoldFigure.CreateLive(figureModel, waveClip, heights[i], _world, OnCircle(ang, 2.9f), FaceCenter(ang), GoldFigure.Gold, i * 0.45f, 0f);
                live.Add(f);
                StartCoroutine(f.Ignite(1.5f, 1f));
            }
            yield return Say("Dertien jaar extra, door één test van vijf minuten.", 5f);
            yield return Say("Vanaf vijftig krijg je elke twee jaar zo'n envelop. Gratis.", 5f);
            yield return Say("Jij hield de draad vast.", 4f);

            sound.FadeOut(_pad, 3f);
            sound.FadeOut(_air, 3f);
            yield return ScreenFader.Instance.Fade(1f, 3f, new Color(1f, 0.92f, 0.75f));
            ScreenFader.Instance.SetImmediate(1f, Color.black);
            SceneFlow.ReturnToIrl();
        }

        /// <summary>Een golf van goud die rond de hele ring loopt.</summary>
        private IEnumerator GoldWave()
        {
            var bead = new GameObject("Goudgolf").transform;
            bead.SetParent(_world, false);
            bead.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere(0.5f, 10, 14, FaceUV.Tiled(1f));
            bead.gameObject.AddComponent<MeshRenderer>().sharedMaterial = HoloMaterial(new Color(1f, 0.9f, 0.6f), 1f);
            bead.localScale = Vector3.one * 0.12f;
            float t = 0f;
            while (t < 2.4f)
            {
                t += Time.deltaTime;
                float k = t / 2.4f;
                bead.localPosition = Path(Mathf.Lerp(ForkT, T(AgeEnd), k));
                yield return null;
            }
            Fx.Burst(bead.position, 120, new Color(1f, 0.85f, 0.45f), 1.2f, 0.04f, 0f, 0.1f, 1.6f);
            Destroy(bead.gameObject);
        }

        private IEnumerator LightStop(int age, string text)
        {
            yield return AdvanceTo(T(age), 0.4f);
            var tab = Find(age);
            if (tab != null)
            {
                sound.PlayAt(Synth.Sound.Chime, TableauWorld(tab) + Vector3.up * 0.3f, 0.8f, 1f + (age - 58) * 0.03f);
                Fx.Burst(TableauWorld(tab), 90, new Color(1f, 0.85f, 0.45f), 0.8f, 0.03f, -0.03f, 0.5f, 2f);
                if (age == 70 && _flame != null) _flame.Play();
            }
            StartCoroutine(ShowTableau(tab, 1f, 1.4f, true));
            yield return Say(text, 4f);
        }
    }
}
