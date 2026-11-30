using System.Collections;
using System.Collections.Generic;
using Oncologie.Core;
using Oncologie.Dialogue;
using Oncologie.IRL;
using UnityEngine;
using UnityEngine.UI;

namespace Oncologie.Timeline
{
    /// <summary>
    /// "De Draad" – de abstracte zwarte kamer.
    ///
    /// PROLOOG (de haak, ± 45 s, vóór de keuken): een gouden Luc in het donker, verbonden met jouw pols door één rode draad.
    ///   Diep in zijn buik klopt een rood puntje. Zijn toekomst licht op langs de draad. "Vandaag beslist iemand hoe lang
    ///   die draad nog is. Die iemand… ben jij." → de keuken.
    /// FINALE (na de darm): je schuift langs de draad vooruit door de tijd. Bij de vork (het moment van de envelop) BREEKT het:
    ///   - slecht: stilte → donderslag, bliksem, de draad knapt en glipt uit je hand, de toekomst valt tot stof, de poliep groeit,
    ///     het hart vertraagt en stopt, een rouwkaart.
    ///   - goed: stilte → een gouden arts neemt de poliep weg, de draad wordt goud, fanfare en vuurwerk, de toekomst licht op
    ///     tot een kaars van 75 waar de draad omheen klimt.
    /// Daarna terug naar de keuken (bestaande outro).
    ///
    /// Comfort in VR: de speler staat stil op een schijf; de wereld schuift traag en vloeiend naar hem toe (zoals een trein).
    /// Test: Tab = menu (1 slecht, 2 goed, 3 proloog, 4 keuken, F = 4× sneller).
    /// </summary>
    public class TimelineDirector : MonoBehaviour
    {
        [Tooltip("Luc's model (Ready Player Me FBX, Humanoid). Wordt gebruikt voor alle gouden silhouetten.")]
        public GameObject figureModel;
        public TimelineAudio sound;

        [Header("Test in de editor")]
        [Tooltip("Als de scène los gestart wordt (niet via SceneFlow).")]
        public SceneFlow.TimelinePart defaultPart = SceneFlow.TimelinePart.Prologue;
        public ScreeningChoice defaultChoice = ScreeningChoice.IgnoredTrash;

        private static readonly Color NarratorColor = new Color(1f, 0.82f, 0.35f);
        private static readonly Color ThreadRed = new Color(1f, 0.12f, 0.08f);
        private static readonly Color ThreadGold = new Color(1f, 0.78f, 0.3f);
        private static readonly Color ThreadDead = new Color(0.25f, 0.06f, 0.05f);

        // Tijdlijn (lokale z in de wereld): 65 = 0, vork = 5, daarna 3,5 m per jaar
        private const float ForkZ = 5f;
        private static float YearZ(int year) => year <= 65 ? 0f : 9f + (year - 66) * 3.5f;
        private const float CandleZ = 44.5f;

        private Transform _world, _cam, _hand;
        private TimelineThread _thread;
        private float _now;
        private bool _fast, _menu;
        private Transform _polyp;
        private Material _polypMat;
        private bool _polypFollows;
        private float _heartInterval;
        private Coroutine _heartRoutine;
        private AudioSource _pad, _air, _drone;
        private ParticleSystem _dust;

        private class Tableau
        {
            public int year;
            public float z;
            public readonly List<GoldFigure> figures = new List<GoldFigure>();
            public readonly List<Renderer> props = new List<Renderer>();
            public CanvasGroup label;
        }

        private readonly List<Tableau> _tableaux = new List<Tableau>();
        private readonly List<Transform> _yearMarkers = new List<Transform>();
        private readonly List<CanvasGroup> _yearLabels = new List<CanvasGroup>();
        private GameObject _envelope, _candle;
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
                // desktop: een "pols" rechtsonder in beeld
                _hand = new GameObject("Wrist (desktop)").transform;
                _hand.SetParent(_cam, false);
                _hand.localPosition = new Vector3(-0.22f, -0.48f, 0.55f); // linksonder, dicht bij de draad: kort en grotendeels buiten beeld
            }
        }

        // =====================================================================
        // Wereld opbouwen
        // =====================================================================

        private void BuildWorld(SceneFlow.TimelinePart part)
        {
            _world = new GameObject("World (schuift door de tijd)").transform;

            // Platform onder de speler (beweegt niet)
            var disc = new GameObject("Platform");
            disc.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Cylinder(1.3f, 1.3f, 0.04f, 48, FaceUV.Tiled(1f), FaceUV.Tiled(1f));
            disc.AddComponent<MeshRenderer>().sharedMaterial = WorldUI.Unlit(new Color(0.015f, 0.012f, 0.02f), false);
            disc.transform.position = new Vector3(0f, -0.04f, 0f);
            var rim = new GameObject("Platform_Rim");
            rim.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(1.26f, 1.31f, 72);
            rim.AddComponent<MeshRenderer>().sharedMaterial = WorldUI.Unlit(new Color(0.9f, 0.62f, 0.22f), false);
            rim.transform.position = new Vector3(0f, 0.003f, 0f);

            // Gouden stof dat door de ruimte zweeft (beweegt mee met de tijd → je voelt de snelheid)
            _dust = Fx.NewSystem("Dust", _world, new Vector3(0f, 3f, 20f));
            var main = _dust.main;
            main.loop = true; main.prewarm = true; main.duration = 10f;
            main.startLifetime = 16f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.04f);
            main.startColor = new Color(1f, 0.75f, 0.35f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 900;
            var em = _dust.emission; em.rateOverTime = 50f;
            var sh = _dust.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 9f, 90f);
            _dust.Play();

            // De draad
            _thread = new GameObject("Levensdraad").AddComponent<TimelineThread>();
            _thread.transform.SetParent(_world, false);
            _thread.Init(ThreadRed, part == SceneFlow.TimelinePart.Prologue ? 4.0f : 42f);
            _thread.Hand = _hand;

            // Jaartallen
            for (int year = 65; year <= 75; year++)
            {
                float z = YearZ(year);
                var m = new GameObject("Jaar_" + year).transform;
                m.SetParent(_world, false);
                m.localPosition = _thread.PointAt(z);
                var ring = new GameObject("Ring");
                ring.transform.SetParent(m, false);
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ring.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(0.045f, 0.06f, 32);
                var rr = ring.AddComponent<MeshRenderer>(); rr.sharedMaterial = WorldUI.Unlit(new Color(1f, 0.75f, 0.3f), false, true);
                var lab = MakeLabel(m, year.ToString(), new Vector3(0f, 0.22f, 0f), 64, 0.0016f);
                lab.alpha = 0.85f;
                _yearMarkers.Add(m);
                _yearLabels.Add(lab);
            }

            // De envelop boven de vork
            _envelope = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(_envelope.GetComponent<Collider>());
            _envelope.name = "Envelop";
            _envelope.transform.SetParent(_world, false);
            _envelope.transform.localPosition = _thread.PointAt(ForkZ) + new Vector3(0.35f, 0.75f, 0f);
            _envelope.transform.localScale = new Vector3(0.32f, 0.21f, 0.012f);
            _envelope.GetComponent<Renderer>().sharedMaterial = GoldMaterial(ThreadGold, 0.3f);

            BuildTableaux(part);

            // De poliep (rood bolletje dat klopt)
            var p = new GameObject("Poliep");
            p.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere(0.5f, 12, 16, FaceUV.Tiled(1f));
            _polypMat = GoldMaterial(new Color(1f, 0.08f, 0.06f), 0.7f);
            p.AddComponent<MeshRenderer>().sharedMaterial = _polypMat;
            _polyp = p.transform;
            _polyp.SetParent(_world, false);
            _polyp.localScale = Vector3.one * 0.035f;
            _polyp.gameObject.SetActive(false);

            SetNow(part == SceneFlow.TimelinePart.Finale ? -2.5f : 0f);
        }

        private static Material GoldMaterial(Color c, float fill)
        {
            var m = new Material(Resources.Load<Shader>("IRL/Hologram"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Fill", fill);
            m.SetFloat("_Lines", 0f);
            m.SetFloat("_ScanY", -100f);
            return m;
        }

        private GoldFigure Fig(Tableau t, GoldFigure.Pose pose, float height, Vector3 pos, float yaw)
        {
            var f = GoldFigure.Create(figureModel, pose, height, _world, pos, yaw, GoldFigure.Gold, 0f);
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
            r.sharedMaterial = GoldMaterial(c, fill);
            t.props.Add(r);
            return r;
        }

        private static Vector3 Dir(float yaw, Vector3 local) => Quaternion.Euler(0f, yaw, 0f) * local;

        private void BuildTableaux(SceneFlow.TimelinePart part)
        {
            // 65: verjaardag – Luc en zijn taart (in de proloog staat Luc centraal, dus daar niet)
            if (part == SceneFlow.TimelinePart.Finale)
            {
                var t = new Tableau { year = 65, z = 1.2f };
                var luc = new Vector3(2.0f, 0f, 1.6f);
                Fig(t, GoldFigure.Pose.Stand, 1.75f, luc, -120f);
                Prop(t, PrimitiveType.Cylinder, luc + Dir(-120f, new Vector3(0f, 0.95f, 0.45f)), new Vector3(0.3f, 0.06f, 0.3f), Quaternion.identity, GoldFigure.Gold);
                _tableaux.Add(t);
            }

            // 66: Luc wordt opa – een baby in zijn armen
            {
                var t = new Tableau { year = 66, z = YearZ(66) };
                var pos = new Vector3(2.1f, 0f, YearZ(66) + 0.6f);
                float yaw = -125f;
                Fig(t, GoldFigure.Pose.Hold, 1.75f, pos, yaw);
                Prop(t, PrimitiveType.Capsule, pos + Dir(yaw, new Vector3(0f, 1.12f, 0.3f)), new Vector3(0.13f, 0.14f, 0.13f), Quaternion.Euler(0f, yaw, 90f), GoldFigure.Gold, 0.5f);
                _tableaux.Add(t);
            }

            // 68: hand in hand met het kleinkind
            {
                var t = new Tableau { year = 68, z = YearZ(68) };
                var pos = new Vector3(-2.6f, 0f, YearZ(68) + 0.6f);
                float yaw = 125f;
                Fig(t, GoldFigure.Pose.HandDown, 1.75f, pos, yaw);
                Fig(t, GoldFigure.Pose.Wave, 1.0f, pos + Dir(yaw, new Vector3(-0.5f, 0f, 0.05f)), yaw);
                _tableaux.Add(t);
            }

            // 70: zeventig – het hele gezin juicht
            {
                var t = new Tableau { year = 70, z = YearZ(70) };
                var pos = new Vector3(2.5f, 0f, YearZ(70) + 0.8f);
                float yaw = -120f;
                Fig(t, GoldFigure.Pose.Cheer, 1.75f, pos, yaw);
                Fig(t, GoldFigure.Pose.Wave, 1.68f, pos + Dir(yaw, new Vector3(0.85f, 0f, -0.25f)), yaw - 15f);
                Fig(t, GoldFigure.Pose.Stand, 1.62f, pos + Dir(yaw, new Vector3(-0.85f, 0f, -0.2f)), yaw + 15f);
                Fig(t, GoldFigure.Pose.Cheer, 1.05f, pos + Dir(yaw, new Vector3(-0.45f, 0f, 0.55f)), yaw);
                t.label = MakeLabel(_world, "70", pos + Vector3.up * 2.45f, 220, 0.003f);
                _tableaux.Add(t);
            }

            // 73: samen op een bankje
            {
                var t = new Tableau { year = 73, z = YearZ(73) };
                var pos = new Vector3(-2.4f, 0f, YearZ(73) + 0.6f);
                float yaw = 120f;
                var luc = Fig(t, GoldFigure.Pose.Sit, 1.75f, pos, yaw);
                Fig(t, GoldFigure.Pose.Sit, 1.68f, pos + Dir(yaw, new Vector3(-0.62f, 0f, 0f)), yaw);
                float seat = Mathf.Max(0.35f, luc.HipHeight - 0.06f);
                Prop(t, PrimitiveType.Cube, pos + Dir(yaw, new Vector3(-0.31f, seat - 0.04f, -0.08f)), new Vector3(1.6f, 0.05f, 0.42f), Quaternion.Euler(0f, yaw, 0f), GoldFigure.Gold, 0.25f);
                _tableaux.Add(t);
            }

            // 75: de kaars, met iedereen eromheen
            {
                var t = new Tableau { year = 75, z = CandleZ };
                _candle = Prop(t, PrimitiveType.Cylinder, new Vector3(0f, 1.25f, CandleZ), new Vector3(0.36f, 1.25f, 0.36f), Quaternion.identity, GoldFigure.Gold, 0.3f).gameObject;
                _flame = Fx.NewSystem("Vlam", _world, new Vector3(0f, 2.55f, CandleZ));
                var fm = _flame.main;
                fm.loop = true; fm.duration = 2f; fm.startLifetime = 0.9f; fm.startSpeed = 0.35f;
                fm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f); fm.startColor = new Color(1f, 0.6f, 0.2f, 1f);
                fm.simulationSpace = ParticleSystemSimulationSpace.World;
                var fe = _flame.emission; fe.rateOverTime = 45f;
                var fs = _flame.shape; fs.shapeType = ParticleSystemShapeType.Cone; fs.angle = 6f; fs.radius = 0.03f;
                var fsz = _flame.sizeOverLifetime; fsz.enabled = true; fsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
                t.label = MakeLabel(_world, "75", new Vector3(0f, 3.2f, CandleZ), 260, 0.0035f);
                float[] angles = { -55f, -30f, 30f, 55f, -12f };
                GoldFigure.Pose[] poses = { GoldFigure.Pose.Wave, GoldFigure.Pose.Cheer, GoldFigure.Pose.Wave, GoldFigure.Pose.Stand, GoldFigure.Pose.Wave };
                float[] heights = { 1.75f, 1.68f, 1.62f, 1.7f, 1.1f };
                for (int i = 0; i < angles.Length; i++)
                {
                    var off = Quaternion.Euler(0f, angles[i], 0f) * new Vector3(0f, 0f, -2.2f);
                    Fig(t, poses[i], heights[i], new Vector3(off.x, 0f, CandleZ + off.z), 180f + angles[i] * 0.6f);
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

        /// <summary>Schuift de tijd vloeiend (ease-in/out) naar <paramref name="z"/>. Jaartallen die je passeert tikken.</summary>
        private IEnumerator TravelTo(float z, float metersPerSecond = 0.9f)
        {
            float from = _now, dist = Mathf.Abs(z - from);
            float dur = Mathf.Max(0.8f, dist / metersPerSecond * 1.35f), t = 0f;
            int nextYear = 0;
            for (int y = 65; y <= 75; y++) if (YearZ(y) > from + 0.01f) { nextYear = y; break; }
            while (t < dur)
            {
                t += Time.deltaTime;
                SetNow(Mathf.Lerp(from, z, Mathf.SmoothStep(0f, 1f, t / dur)));
                if (nextYear > 0 && nextYear <= 75 && _now + 0.5f >= YearZ(nextYear))
                {
                    var marker = _yearMarkers[nextYear - 65];
                    sound.PlayAt(Synth.Sound.Bell1 + (nextYear - 65) % 6, marker.position, 0.45f);
                    nextYear++;
                }
                yield return null;
            }
            SetNow(z);
        }

        private void Update()
        {
            if (_polyp != null && _polypFollows)
                _polyp.localPosition = _thread.PointAt(_now + 1.6f) + new Vector3(0.18f, -0.1f, 0f);
            // Jaartallen die je bijna passeert vervagen, zodat er nooit een reuzecijfer vlak voor je neus hangt
            for (int i = 0; i < _yearLabels.Count; i++)
                _yearLabels[i].alpha = 0.85f * Mathf.Clamp01((YearZ(65 + i) - _now - 0.6f) / 1.5f);
            if (_envelope != null)
                _envelope.transform.localRotation = Quaternion.Euler(0f, Time.time * 35f, 8f * Mathf.Sin(Time.time));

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
            GUILayout.Label("<b>DE DRAAD – zwarte kamer</b>");
            GUILayout.Label("1 = finale slecht      2 = finale goed");
            GUILayout.Label("3 = proloog (haak)    4 = naar de keuken");
            GUILayout.Label($"F = 4× sneller ({(_fast ? "aan" : "uit")})");
            GUILayout.EndArea();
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

        private Tableau Find(int year) => _tableaux.Find(t => t.year == year);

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

        private void SetPropsAlpha(Tableau t, float a)
        {
            foreach (var r in t.props) r.sharedMaterial.SetFloat("_Alpha", a);
            if (t.label != null) t.label.alpha = a;
        }

        private IEnumerator CrumbleTableau(Tableau t)
        {
            if (t == null) yield break;
            Vector3 at = t.figures.Count > 0 ? t.figures[0].transform.position + Vector3.up : _world.TransformPoint(new Vector3(0, 1, t.z));
            sound.PlayAt(Synth.Sound.Crumble, at, 0.9f, 0.9f);
            foreach (var f in t.figures) StartCoroutine(f.Crumble(2.2f));
            foreach (var r in t.props) StartCoroutine(FadeProp(r, 0f, 1.5f));
            if (t.label != null) StartCoroutine(FadeGroup(t.label, 0f, 1.5f));
            yield return new WaitForSeconds(2.2f);
        }

        private void StartHeart(float interval)
        {
            _heartInterval = interval;
            if (_heartRoutine == null) _heartRoutine = StartCoroutine(HeartLoop());
        }

        private IEnumerator HeartLoop()
        {
            while (_heartInterval > 0f)
            {
                Vector3 at = _polyp != null && _polyp.gameObject.activeInHierarchy ? _polyp.position : (_cam != null ? _cam.position : Vector3.zero);
                sound.PlayAt(Synth.Sound.Heartbeat, at, 0.9f, 1f, 1f, 30f);
                if (_polyp != null) StartCoroutine(PolypPulse());
                yield return new WaitForSeconds(_heartInterval);
            }
            _heartRoutine = null;
        }

        private IEnumerator PolypPulse()
        {
            Vector3 s0 = _polyp.localScale;
            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.deltaTime;
                _polyp.localScale = s0 * (1f + 0.18f * Mathf.Sin(t / 0.35f * Mathf.PI));
                yield return null;
            }
            _polyp.localScale = s0;
        }

        private IEnumerator ScalePolyp(float to, float duration)
        {
            float from = _polyp.localScale.x, t = 0f;
            while (t < duration) { t += Time.deltaTime; _polyp.localScale = Vector3.one * Mathf.Lerp(from, to, t / duration); yield return null; }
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
                yield return new WaitForSeconds(Random.Range(5f, 9f));
                var dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 25f;
                sound.PlayAt(Synth.Sound.Thunder, dir + Vector3.up * 10f, 0.55f, Random.Range(0.7f, 0.95f), 5f, 80f);
            }
        }

        private IEnumerator Fireworks(int count)
        {
            Color[] cols = { new Color(1f, 0.8f, 0.35f), new Color(1f, 0.95f, 0.8f), new Color(1f, 0.55f, 0.25f) };
            for (int i = 0; i < count; i++)
            {
                Vector3 at = _cam.position + new Vector3(Random.Range(-7f, 7f), Random.Range(5f, 9f), Random.Range(6f, 16f));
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
            _air = sound.Loop(Synth.Sound.Air, 0.35f, 4f);
            _pad = sound.Loop(Synth.Sound.Pad, 0.55f, 6f);
            _thread.SetAlpha(0f);
            foreach (var m in _yearMarkers) m.gameObject.SetActive(false);
            foreach (var tab in _tableaux) SetPropsAlpha(tab, 0f);
            _envelope.SetActive(false);
            yield return ScreenFader.Instance.Fade(0f, 3f, Color.black);

            // Luc, met de rug naar je toe, aan het einde van jouw draad
            var lucT = new Tableau { year = 65, z = 4f };
            var luc = GoldFigure.Create(figureModel, GoldFigure.Pose.Stand, 1.75f, _world, new Vector3(-0.25f, 0f, 4.6f), 0f, GoldFigure.Gold, 0f);
            lucT.figures.Add(luc);
            sound.PlayAt(Synth.Sound.Whoosh, luc.transform.position + Vector3.up, 0.6f);
            yield return luc.Ignite(2.5f, 1f);
            yield return Say("Dit is Luc.", 3f);

            // Hij draait zich om
            float t = 0f;
            while (t < 2.4f)
            {
                t += Time.deltaTime;
                luc.transform.localRotation = Quaternion.Euler(0f, Mathf.SmoothStep(0f, 180f, t / 2.4f), 0f);
                yield return null;
            }
            var label65 = MakeLabel(_world, "65", new Vector3(-0.25f, 2.35f, 4.6f), 160, 0.0025f);
            StartCoroutine(FadeGroup(label65, 1f, 1.5f));
            sound.PlayAt(Synth.Sound.Bell1, luc.transform.position + Vector3.up * 2f, 0.6f);
            yield return Say("Vandaag wordt hij vijfenzestig. Hij voelt zich kerngezond.", 4.6f);

            // Het rode puntje in zijn buik
            _polyp.gameObject.SetActive(true);
            _polyp.localPosition = new Vector3(-0.2f, 1.0f, 4.48f);
            _polyp.localScale = Vector3.one * 0.045f;
            StartCoroutine(luc.FadeTo(0.55f, 1.5f)); // iets doorschijnender, zodat je het puntje ziet
            StartHeart(1.0f);
            yield return Say("Maar diep vanbinnen groeit iets wat hij niet voelt.", 5.2f);

            // De draad tussen jou en hem
            StartCoroutine(FadeThread(1f, 1.5f));
            sound.Play2D(Synth.Sound.Chime, 0.5f);
            yield return Say("Er loopt een draad tussen jullie.", 3.6f);

            // Zijn toekomst licht op langs de draad
            StartCoroutine(_thread.GrowTo(42f, 6f));
            StartCoroutine(FadeGroup(label65, 0f, 1f));
            for (int i = 0; i < _yearMarkers.Count; i++) _yearMarkers[i].gameObject.SetActive(i > 0);
            Coroutine line = StartCoroutine(Say("Aan die draad hangt zijn hele toekomst.", 6.5f));
            int[] years = { 66, 68, 70, 73, 75 };
            for (int i = 0; i < years.Length; i++)
            {
                var tab = Find(years[i]);
                if (tab == null) continue;
                StartCoroutine(ShowTableau(tab, 0.55f, 1.6f, true));
                if (tab.figures.Count > 0) sound.PlayAt(Synth.Sound.Bell2 + i, tab.figures[0].transform.position + Vector3.up, 0.6f);
                if (years[i] == 75 && _flame != null) _flame.Play();
                yield return new WaitForSeconds(1.15f);
            }
            yield return line;

            // De draad begint te trillen
            sound.Play2D(Synth.Sound.Riser, 0.7f);
            _thread.SetTremble(0.02f);
            StartHeart(0.6f);
            yield return Say("Vandaag beslist iemand hoe lang die draad nog is.", 4.6f);
            _thread.SetTremble(0.045f);

            // Alles dooft, behalve de draad. Stilte.
            sound.FadeOut(_pad, 1.2f);
            _heartInterval = 0f;
            foreach (var tab in _tableaux) StartCoroutine(ShowTableau(tab, 0f, 1.2f, false));
            StartCoroutine(luc.FadeTo(0f, 1.2f));
            _polyp.gameObject.SetActive(false);
            _thread.SetTremble(0f);
            yield return new WaitForSeconds(1.4f);
            yield return Say("Die iemand… ben jij.", 3.6f);

            // De draad trekt: je wordt de keuken in getrokken
            sound.Play2D(Synth.Sound.Whoosh, 1f, 0.8f);
            StartCoroutine(ScreenFader.Instance.Fade(1f, 1.3f, Color.black));
            yield return TravelTo(_now + 9f, 7f);
            sound.FadeOut(_air, 1f);
            yield return ScreenFader.Instance.ShowTitle("De Draad", "Een verhaal over vijf minuten.", 2.8f);
            yield return new WaitForSeconds(0.4f);
            SceneFlow.ResetSession();
            SceneFlow.ReloadIrl();
        }

        private IEnumerator FadeThread(float to, float duration)
        {
            float t = 0f;
            while (t < duration) { t += Time.deltaTime; _thread.SetAlpha(Mathf.Lerp(1f - to, to, t / duration)); yield return null; }
            _thread.SetAlpha(to);
        }

        // =====================================================================
        // FINALE – de breuk
        // =====================================================================

        private IEnumerator Finale(bool good)
        {
            _air = sound.Loop(Synth.Sound.Air, 0.35f, 3f);
            _pad = sound.Loop(Synth.Sound.Pad, 0.55f, 5f);
            foreach (var tab in _tableaux) foreach (var f in tab.figures) f.SetAlpha(0f);
            foreach (var tab in _tableaux) SetPropsAlpha(tab, 0f);
            yield return ScreenFader.Instance.Fade(0f, 3f, Color.black);

            yield return Say("Terug uit de darm. Nu kijken we vooruit.", 4f);
            // De toekomst verschijnt als spookbeelden langs de draad
            foreach (var tab in _tableaux) StartCoroutine(ShowTableau(tab, tab.year == 65 ? 1f : 0.22f, 2f, true));
            sound.Play2D(Synth.Sound.Whoosh, 0.5f);
            yield return Say("Dit is de levensdraad van Luc. Elke stap is een jaar.", 5f);

            // De poliep reist met je mee
            _polyp.gameObject.SetActive(true);
            _polyp.localScale = Vector3.one * 0.04f;
            _polypFollows = true;
            StartHeart(1.0f);
            yield return TravelTo(1.5f);
            yield return Say("Luc wordt vijfenzestig. En in zijn darm groeit, onopgemerkt, een poliep.", 5.5f);

            // Naar de vork – het moment van de envelop
            yield return TravelTo(ForkZ - 1.6f, 0.8f);
            sound.PlayAt(Synth.Sound.Chime, _envelope.transform.position, 0.6f);
            yield return Say("En dan… de envelop.", 3f);
            yield return Say(good
                ? "Jij gaf de envelop aan Luc. Vijf minuten, een staafje, de brievenbus."
                : "De envelop belandde in de vuilbak. Niemand die het merkte.", 5.5f);

            // Spanning
            sound.Play2D(Synth.Sound.Riser, 0.85f);
            _thread.SetTremble(0.03f);
            StartHeart(0.55f);
            yield return new WaitForSeconds(3.4f);
            _thread.SetTremble(0f);
            _heartInterval = 0f;
            sound.FadeOut(_pad, 0.3f);
            sound.FadeOut(_air, 0.3f);
            yield return new WaitForSeconds(0.9f); // ademloze stilte

            if (good) yield return GoodBreak(); else yield return BadBreak();
        }

        private IEnumerator BadBreak()
        {
            Vector3 forkWorld = _thread.transform.TransformPoint(_thread.PointAt(ForkZ));

            // DONDER + bliksem + witte flits, de draad knapt
            sound.Play2D(Synth.Sound.Thunder, 1f);
            sound.PlayAt(Synth.Sound.Snap, forkWorld, 1f, 1f, 1f, 40f);
            StartCoroutine(Lightning(forkWorld));
            ScreenFader.Instance.SetImmediate(0.85f, Color.white);
            StartCoroutine(ScreenFader.Instance.Fade(0f, 0.7f, Color.white));
            Fx.Burst(forkWorld, 140, new Color(1f, 0.45f, 0.15f), 2.2f, 0.035f, 0.6f, 0.05f, 1.6f);
            _thread.SetEnd(YearZ(69) + 0.5f); // de rest van de draad is gerafeld kort
            _thread.HideTether();             // de draad glipt uit je hand
            StartCoroutine(_thread.Snap(ForkZ, ThreadDead));
            StartCoroutine(FadeProp(_envelope.GetComponent<Renderer>(), 0f, 0.8f));

            // De sfeer kantelt
            var dm = _dust.main; dm.startColor = new Color(0.55f, 0.2f, 0.15f, 0.5f);
            _drone = sound.Loop(Synth.Sound.Drone, 0.7f, 3f);
            StartCoroutine(DistantThunder());
            var ash = Fx.NewSystem("As", null, new Vector3(0f, 7f, 4f));
            var am = ash.main; am.loop = true; am.duration = 5f; am.startLifetime = 14f; am.startSpeed = 0.15f;
            am.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.03f); am.startColor = new Color(0.5f, 0.35f, 0.3f, 0.6f);
            am.gravityModifier = 0.015f; am.simulationSpace = ParticleSystemSimulationSpace.World;
            var ae = ash.emission; ae.rateOverTime = 60f;
            var ashape = ash.shape; ashape.shapeType = ParticleSystemShapeType.Box; ashape.scale = new Vector3(18f, 1f, 18f);
            ash.Play();
            foreach (var tab in _tableaux) foreach (var f in tab.figures) f.SetColor(Color.Lerp(GoldFigure.Gold, GoldFigure.Ash, 0.5f));
            yield return new WaitForSeconds(2.8f);

            StartHeart(1.0f);
            yield return Say("Luc voelt niets. De poliep groeit, jaar na jaar.", 4.5f);

            yield return TravelTo(YearZ(66) - 1.8f, 0.8f);
            StartCoroutine(ScalePolyp(0.09f, 2f));
            yield return CrumbleTableau(Find(66));
            yield return Say("Een toekomst die stilletjes verdwijnt.", 3.6f);

            yield return TravelTo(YearZ(68) - 1.8f, 0.8f);
            StartCoroutine(ScalePolyp(0.18f, 2f));
            StartHeart(1.3f);
            yield return CrumbleTableau(Find(68));
            yield return Say("Darmkanker doet lang geen pijn.", 3.6f);

            // Het gerafelde einde van de draad
            yield return TravelTo(YearZ(69) - 1.2f, 0.7f);
            StartCoroutine(ScalePolyp(0.32f, 3f));
            StartHeart(1.8f);
            foreach (int y in new[] { 70, 73, 75 }) { StartCoroutine(CrumbleTableau(Find(y))); yield return new WaitForSeconds(0.7f); }
            if (_flame != null) _flame.Stop();
            yield return new WaitForSeconds(2f);

            // Het hart stopt
            _heartInterval = 0f;
            sound.FadeOut(_drone, 2.5f);
            yield return new WaitForSeconds(2.6f);
            _polypFollows = false;
            StartCoroutine(ScalePolyp(0f, 1.5f));

            // Rouwkaart aan het einde van de draad
            var card = WorldUI.CreateCanvas("Rouwkaart", _world, new Vector2(700, 460), 0.0016f);
            card.transform.localPosition = _thread.PointAt(YearZ(69) + 1.4f) + new Vector3(0.55f, 0.45f, 0f);
            card.gameObject.AddComponent<Billboard>();
            WorldUI.AddPanel(card.transform, new Color(0.02f, 0.02f, 0.02f, 0.95f), Vector2.zero, Vector2.one);
            WorldUI.AddPanel(card.transform, new Color(0.85f, 0.62f, 0.25f, 1f), new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.06f));
            WorldUI.AddText(card.transform, "In liefdevolle herinnering", 40, new Color(0.9f, 0.8f, 0.6f), TextAnchor.MiddleCenter, new Vector2(0, 0.62f), new Vector2(1, 0.9f));
            WorldUI.AddText(card.transform, "Luc", 96, new Color(1f, 0.85f, 0.55f), TextAnchor.MiddleCenter, new Vector2(0, 0.22f), new Vector2(1, 0.65f), default, default, FontStyle.Bold);
            var cg = card.GetComponent<CanvasGroup>(); cg.alpha = 0f;
            sound.Play2D(Synth.Sound.Chime, 0.25f, 0.5f);
            yield return FadeGroup(cg, 1f, 2.5f);
            yield return new WaitForSeconds(1.5f);
            yield return Say("Tegen dat Luc iets voelde, was het te laat.", 4.6f);
            yield return Say("Vanaf vijftig krijg je elke twee jaar zo'n envelop. Gratis.", 5f);
            yield return Say("Maar dit verhaal is nog niet af.", 3.6f);

            sound.PlayAt(Synth.Sound.Thunder, _cam.position + new Vector3(0f, 10f, 20f), 0.5f, 0.7f, 5f, 80f);
            yield return ScreenFader.Instance.Fade(1f, 2.5f, Color.black);
            sound.FadeOut(_air, 1f);
            SceneFlow.ReturnToIrl();
        }

        private IEnumerator GoodBreak()
        {
            Vector3 polypWorld = _polyp.position;

            // Een gouden arts verschijnt naast de draad en neemt de poliep weg
            var docT = new Tableau { year = 0, z = ForkZ };
            var doc = GoldFigure.Create(figureModel, GoldFigure.Pose.Reach, 1.75f, _world, _polyp.localPosition + new Vector3(-0.95f, -_polyp.localPosition.y, 0.35f), 158f, new Color(0.85f, 0.95f, 1f), 0f);
            docT.figures.Add(doc);
            sound.PlayAt(Synth.Sound.Whoosh, doc.transform.position + Vector3.up, 0.7f, 1.2f);
            yield return doc.Ignite(1.3f, 1f);

            // De lus (snaar) trekt zich samen rond de poliep
            var loop = new GameObject("Snaar");
            loop.transform.SetParent(_polyp.parent, false);
            loop.transform.localPosition = _polyp.localPosition;
            loop.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(0.85f, 1f, 40);
            loop.AddComponent<MeshRenderer>().sharedMaterial = WorldUI.Unlit(new Color(0.85f, 0.95f, 1f), false, true);
            float t = 0f;
            while (t < 1.1f)
            {
                t += Time.deltaTime;
                float s = Mathf.Lerp(0.16f, 0.03f, Mathf.SmoothStep(0, 1, t / 1.1f));
                loop.transform.localScale = Vector3.one * s;
                loop.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, t * 200f, 0f);
                yield return null;
            }

            // POP → gouden glinsters, de draad wordt goud, FANFARE
            sound.PlayAt(Synth.Sound.Pop, polypWorld, 1f);
            sound.Play2D(Synth.Sound.Chime, 0.8f);
            Fx.Burst(polypWorld, 200, new Color(1f, 0.85f, 0.4f), 1.6f, 0.04f, -0.05f, 0.05f, 2.2f);
            Destroy(loop);
            _polyp.gameObject.SetActive(false);
            _polypFollows = false;
            ScreenFader.Instance.SetImmediate(0.45f, new Color(1f, 0.85f, 0.5f));
            StartCoroutine(ScreenFader.Instance.Fade(0f, 1.2f, new Color(1f, 0.85f, 0.5f)));
            sound.Play2D(Synth.Sound.Fanfare, 0.95f);
            StartCoroutine(_thread.ColorTo(ThreadGold, 2.5f));
            StartCoroutine(Fireworks(9));
            var dm = _dust.main; dm.startColor = new Color(1f, 0.85f, 0.45f, 0.75f);
            yield return new WaitForSeconds(2.2f);
            _pad = sound.Loop(Synth.Sound.PadBright, 0.5f, 6f);
            _air = sound.Loop(Synth.Sound.Air, 0.3f, 4f);
            yield return Say("Er zat bloed in de staal dat niemand kon zien. Bij de coloscopie werd de poliep weggenomen, nog vóór het kanker werd.", 7.5f);
            StartCoroutine(doc.FadeTo(0f, 2f));

            // De toekomst licht op
            yield return LightStop(66, "Een jaar later wordt Luc opa.");
            yield return LightStop(68, "Zondagse wandelingen, hand in hand.");
            yield return LightStop(70, "Zeventig. Het hele gezin is er.");
            StartCoroutine(Fireworks(4));
            yield return LightStop(73, "Gewoon… tijd. Samen.");

            // De kaars: de draad klimt eromheen en ontsteekt de vlam
            yield return TravelTo(CandleZ - 4.6f, 0.8f);
            StartCoroutine(ShowTableau(Find(75), 1f, 2f, true));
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
            yield return Say("Vijfenzeventig. Tien jaar extra, door één test van vijf minuten.", 5.5f);
            yield return Say("Vanaf vijftig krijg je elke twee jaar zo'n envelop. Gratis.", 5f);
            yield return Say("Jij hield de draad vast.", 4f);

            sound.FadeOut(_pad, 3f);
            sound.FadeOut(_air, 3f);
            yield return ScreenFader.Instance.Fade(1f, 3f, new Color(1f, 0.92f, 0.75f));
            ScreenFader.Instance.SetImmediate(1f, Color.black);
            SceneFlow.ReturnToIrl();
        }

        private IEnumerator LightStop(int year, string line)
        {
            yield return TravelTo(YearZ(year) - 1.8f, 0.9f);
            var tab = Find(year);
            if (tab != null && tab.figures.Count > 0)
            {
                sound.PlayAt(Synth.Sound.Chime, tab.figures[0].transform.position + Vector3.up * 1.5f, 0.7f, 1f + (year - 66) * 0.04f);
                Fx.Burst(tab.figures[0].transform.position + Vector3.up * 1.2f, 90, new Color(1f, 0.85f, 0.45f), 0.8f, 0.03f, -0.03f, 0.5f, 2f);
            }
            StartCoroutine(ShowTableau(tab, 1f, 1.4f, true));
            yield return Say(line, 4f);
        }
    }
}
