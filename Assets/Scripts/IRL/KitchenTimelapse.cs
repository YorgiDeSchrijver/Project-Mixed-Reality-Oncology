using System;
using System.Collections;
using System.Collections.Generic;
using Oncologie.Core;
using Oncologie.Dialogue;
using Oncologie.Timeline;
using Oncologie.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Oncologie.IRL
{
    /// <summary>
    /// "De keuken door de jaren" (scène Keuken_Tijdsprong, na de darm, vóór de outro).
    ///
    /// Je staat terug in dezelfde keuken, en de tijd gaat er vooruit: de dagen en nachten wisselen door het raam,
    /// de klok aan de muur draait, de kalender bladert de maanden om. Wat er in die jaren gebeurt, zie je als
    /// korte gouden (goed) of koude (slecht) "herinneringen" in de keuken zelf. Geen abstracte symbolen:
    ///  - GOED (2 jaar): Luc doet de test aan tafel, wordt opa bij het raam, de keuken wordt kleurrijker
    ///    (tekening en nieuwe brief op de koelkast, bloemen). Op het einde zwaait Luc naar je.
    ///  - SLECHT (3 jaar): donder bij de start. Luc voelt niets; later staat hij krom van de pijn bij het aanrecht,
    ///    medicijnen op tafel, zijn stoel met een dekentje en zijn lege plek.
    /// Eindigt in exact de toestand waarmee de outro in IRL_Kitchen begint, en laadt die dan.
    /// Test: Tab = menu (1 slecht, 2 goed, 4 keuken, F = 4× sneller).
    /// </summary>
    public class KitchenTimelapse : MonoBehaviour
    {
        [Tooltip("De (uitgeschakelde) ExperienceFlowManager van deze kopie van de keuken: levert alle verwijzingen.")]
        public ExperienceFlowManager flow;
        [Tooltip("Luc's model (Humanoid) voor de gouden/koude herinneringen.")]
        public GameObject figureModel;
        public ScreeningChoice defaultChoice = ScreeningChoice.IgnoredTrash;

        [Header("Kalender")]
        public int startYear = 2026;
        public int startMonth = 6; // juni: Luc's verjaardag

        private static readonly string[] Months = { "januari", "februari", "maart", "april", "mei", "juni", "juli", "augustus", "september", "oktober", "november", "december" };
        private static readonly Color NarratorColor = new Color(1f, 0.82f, 0.35f);
        private static readonly Color Cold = new Color(0.55f, 0.68f, 0.85f);

        private TimelineAudio _sound;
        private Material _sky;
        private float _skyExp0 = 1f;
        private Color _ambSky, _ambEq, _ambGround, _sunColor0;
        private float _sun0, _lamp0;
        private Volume _grade;
        private Text _calMonth, _calYear;
        private Transform _calendar;
        private Transform _hourHand, _minuteHand;
        private int _shownMonth = -1;
        private bool _menu, _fast;
        /// <summary>De goede jaren als verbeelding ("wat als hij de test had gedaan?"), na het ziekenhuis.</summary>
        private bool _whatIf;
        private float _heartInterval;
        private Transform _heartSource;

        private class Beat
        {
            public float month;
            public bool atNight;
            public Action action;
            public bool done;
        }

        // =====================================================================
        // Opstart
        // =====================================================================

        private IEnumerator Start()
        {
            if (flow == null) flow = FindAnyObjectByType<ExperienceFlowManager>(FindObjectsInactive.Include);
            var choice = SceneFlow.PlayerChoice != ScreeningChoice.None ? SceneFlow.PlayerChoice : defaultChoice;
            bool good = choice == ScreeningChoice.InsistedKeys;
            _whatIf = SceneFlow.ConsumeWhatIf() && good;

            ScreenFader.Instance.SetImmediate(1f, Color.black);
            yield return null; // rig-keuze is dan gebeurd

            // Keuken zoals je ze verliet: verjaardag, kaarsjes branden, Luc aan het hoofd van de tafel
            if (flow.envelope != null) flow.envelope.gameObject.SetActive(false);
            if (flow.lighter != null) flow.lighter.gameObject.SetActive(false);
            if (flow.infoCard != null) flow.infoCard.SetActive(false);
            if (flow.setBirthday != null) flow.setBirthday.SetActive(true);
            if (flow.setGrey != null) flow.setGrey.SetActive(false);
            if (flow.setFuture != null) flow.setFuture.SetActive(false);
            if (flow.candles != null) flow.candles.LightAll();
            if (flow.luc != null) flow.luc.gameObject.SetActive(true);
            if (flow.rewindClock != null) flow.rewindClock.SetClickable(false);

            // Net uit de darm? Eerst de "uit de darm"-overgang (zie ColonExitTransition; doet niets als ze niet gevraagd werd)
            yield return ColonExitTransition.PlayIfPending(flow);

            CaptureLighting();
            BuildCalendar();
            BuildClockHands();
            _grade = MakeGreyGrade();

            _sound = gameObject.AddComponent<TimelineAudio>();
            _sound.Prewarm(Synth.Sound.Tick, Synth.Sound.Pad, Synth.Sound.PadBright, Synth.Sound.Drone, Synth.Sound.Thunder,
                           Synth.Sound.Heartbeat, Synth.Sound.Chime, Synth.Sound.Whoosh, Synth.Sound.Air);

            yield return good ? Good() : Bad();
        }

        // =====================================================================
        // GOED – twee jaar
        // =====================================================================

        private IEnumerator Good()
        {
            var air = _sound.Loop(Synth.Sound.Air, 0.25f, 3f);
            StartCoroutine(Ticking(1f, 6f));
            yield return ScreenFader.Instance.Fade(0f, 2.5f, _whatIf ? Color.white : Color.black);
            LookHint.Show(_calendar, 8f, "kalender");
            if (_whatIf) yield return Say("Stel dat Luc die dag de test had gedaan. Kijk naar de klok en de kalender aan de muur.", 5.5f);
            else yield return Say("Deze keer doet Luc de test. Kijk naar de klok en de kalender aan de muur.", 5f);
            yield return Say("De tijd gaat verder.", 3f);

            var pad = _sound.Loop(Synth.Sound.PadBright, 0.45f, 4f);
            GoldFigure testGhost = null, opaGhost = null;
            var beats = new List<Beat>
            {
                new Beat { month = 0.2f, atNight = true, action = BirthdayOver },
                new Beat { month = 0.5f, action = () =>
                    {
                        // Een week later: Luc doet de test, aan tafel
                        testGhost = Ghost(GoldFigure.Pose.Hold, new Vector3(-0.95f, 0f, -0.4f), new Vector3(-0.1f, 0f, 0f), GoldFigure.Gold);
                        HoldProp(testGhost, PrimitiveType.Cube, new Vector3(0.22f, 0.11f, 0.01f));
                        StartCoroutine(Say("Een week later: Luc doet de test. Vijf minuten, gewoon thuis.", 4.5f));
                    } },
                new Beat { month = 3f, action = () => { if (testGhost != null) StartCoroutine(FadeOutGhost(testGhost)); } },
                new Beat { month = 11f, action = () =>
                    {
                        // Een jaar later: Luc wordt opa, bij het raam boven de spoelbak
                        opaGhost = Ghost(GoldFigure.Pose.Hold, new Vector3(-2.9f, 0f, 1.45f), new Vector3(-0.1f, 0f, -1.6f), GoldFigure.Gold);
                        HoldProp(opaGhost, PrimitiveType.Capsule, new Vector3(0.13f, 0.15f, 0.13f), true);
                        StartCoroutine(Say("Een jaar later wordt Luc opa.", 4f));
                    } },
                new Beat { month = 16f, action = () => { if (opaGhost != null) StartCoroutine(FadeOutGhost(opaGhost)); } },
                new Beat { month = 19f, atNight = true, action = () => { if (flow.setFuture != null) flow.setFuture.SetActive(true); } },
            };
            yield return TimeFlow(24, 24f, 9, false, beats);

            // Op het einde zwaait Luc naar je
            if (flow.luc != null) flow.luc.PlayGesture("Wave");
            _sound.PlayAt(Synth.Sound.Chime, flow.luc != null ? flow.luc.transform.position + Vector3.up * 1.6f : Vector3.zero, 0.6f);
            yield return new WaitForSeconds(3.5f);

            _sound.FadeOut(pad, 2f);
            _sound.FadeOut(air, 2f);
            if (_whatIf)
            {
                // Terug uit de verbeelding: wit, en dan de lege keuken
                yield return ScreenFader.Instance.Fade(1f, 2.5f, Color.white);
                SceneFlow.ReturnAloneAfterWhatIf();
                yield break;
            }
            yield return ScreenFader.Instance.Fade(1f, 2f, Color.black);
            SceneFlow.ReturnToIrl();
        }

        // =====================================================================
        // SLECHT – drie jaar
        // =====================================================================

        private IEnumerator Bad()
        {
            var air = _sound.Loop(Synth.Sound.Air, 0.25f, 3f);
            StartCoroutine(Ticking(1f, 6f));
            yield return ScreenFader.Instance.Fade(0f, 2.5f, Color.black);
            LookHint.Show(_calendar, 8f, "kalender");
            yield return Say("Terug in de keuken. Kijk naar de klok en de kalender aan de muur.", 5f);

            // De donder van de verkeerde keuze
            _sound.Play2D(Synth.Sound.Thunder, 0.9f);
            yield return Flicker();
            yield return Say("Luc deed de test niet. De tijd gaat verder.", 4f);

            var pad = _sound.Loop(Synth.Sound.Pad, 0.4f, 4f);
            AudioSource drone = null;
            GoldFigure painGhost = null;
            var beats = new List<Beat>
            {
                new Beat { month = 0.2f, atNight = true, action = BirthdayOver },
                new Beat { month = 2f, action = () => StartCoroutine(Say("Luc voelt niets. De maanden gaan voorbij.", 4f)) },
                new Beat { month = 18f, action = () =>
                    {
                        // Anderhalf jaar later: krom van de pijn bij het fornuis
                        painGhost = Ghost(GoldFigure.Pose.Hold, new Vector3(-3.45f, 0f, 0.65f), new Vector3(-0.1f, 0f, -1.6f), Cold);
                        StartHeart(1.1f, painGhost.transform);
                        drone = _sound.Loop(Synth.Sound.Drone, 0.35f, 4f);
                        _sound.FadeOut(pad, 4f);
                    } },
                new Beat { month = 25f, atNight = true, action = () =>
                    {
                        if (flow.setGrey != null) flow.setGrey.SetActive(true);
                        if (flow.luc != null) flow.luc.gameObject.SetActive(false); // zijn plek is leeg
                    } },
                new Beat { month = 27f, action = () => { if (painGhost != null) StartCoroutine(FadeOutGhost(painGhost)); _heartInterval = 1.6f; } },
                new Beat { month = 32f, atNight = true, action = () => { _heartInterval = 0f; } }, // het hart stopt; zijn plek blijft leeg
            };
            yield return TimeFlow(36, 28f, 11, true, beats);
            yield return new WaitForSeconds(3f);

            _sound.FadeOut(drone, 2f);
            _sound.FadeOut(air, 2f);
            yield return ScreenFader.Instance.Fade(1f, 2.5f, Color.black);
            SceneFlow.ReturnToIrl();
        }

        // =====================================================================
        // De tijd die voorbij vliegt
        // =====================================================================

        /// <summary>
        /// Laat <paramref name="months"/> maanden voorbijgaan in <paramref name="duration"/> seconden: traag starten, snel,
        /// traag eindigen. Dag en nacht wisselen (<paramref name="cycles"/> keer), de kalender bladert om, de klok draait.
        /// </summary>
        private IEnumerator TimeFlow(int months, float duration, int cycles, bool cold, List<Beat> beats)
        {
            float t = 0f;
            int ticksDone = 0;
            const int totalTicks = 140;
            while (t < duration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / duration);
                float e = p * p * (3f - 2f * p);
                float month = e * months;
                float day = 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * cycles * e);

                ApplyLight(day, cold ? Mathf.SmoothStep(0f, 1f, e) : 0f);
                if (_grade != null) _grade.weight = cold ? Mathf.SmoothStep(0.55f, 1f, e) : 0f;
                SetCalendar(Mathf.FloorToInt(month));
                if (_minuteHand != null) SetHand(_minuteHand, month * 360f * 3f);
                if (_hourHand != null) SetHand(_hourHand, month * 30f);

                int ticks = Mathf.FloorToInt(e * totalTicks);
                if (ticks > ticksDone && flow.rewindClock != null)
                {
                    ticksDone = ticks;
                    _sound.PlayAt(Synth.Sound.Tick, flow.rewindClock.transform.position, 0.35f, 1f, 1f, 15f);
                }

                foreach (var b in beats)
                    if (!b.done && month >= b.month && (!b.atNight || day < 0.2f)) { b.done = true; b.action(); }
                yield return null;
            }
            ApplyLight(1f, cold ? 1f : 0f);
            foreach (var b in beats) if (!b.done) { b.done = true; b.action(); }
        }

        private void BirthdayOver()
        {
            if (flow.candles != null) flow.candles.ExtinguishAll();
            if (flow.setBirthday != null) flow.setBirthday.SetActive(false);
        }

        private IEnumerator Ticking(float interval, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                if (flow.rewindClock != null) _sound.PlayAt(Synth.Sound.Tick, flow.rewindClock.transform.position, 0.4f, 1f, 1f, 15f);
                yield return new WaitForSeconds(interval);
                t += interval;
            }
        }

        private IEnumerator Flicker()
        {
            float lamp = flow.ceilingLamp != null ? flow.ceilingLamp.intensity : 0f;
            for (int i = 0; i < 3; i++)
            {
                if (flow.ceilingLamp != null) flow.ceilingLamp.intensity = 0.1f;
                if (flow.sun != null) flow.sun.intensity = _sun0 * 0.3f;
                yield return new WaitForSeconds(UnityEngine.Random.Range(0.05f, 0.12f));
                if (flow.ceilingLamp != null) flow.ceilingLamp.intensity = lamp;
                if (flow.sun != null) flow.sun.intensity = _sun0;
                yield return new WaitForSeconds(UnityEngine.Random.Range(0.08f, 0.2f));
            }
        }

        // =====================================================================
        // Licht: dag en nacht
        // =====================================================================

        private void CaptureLighting()
        {
            if (flow.sun != null) { _sun0 = flow.sun.intensity; _sunColor0 = flow.sun.color; }
            if (flow.ceilingLamp != null) _lamp0 = flow.ceilingLamp.intensity;
            _ambSky = RenderSettings.ambientSkyColor;
            _ambEq = RenderSettings.ambientEquatorColor;
            _ambGround = RenderSettings.ambientGroundColor;
            if (RenderSettings.skybox != null)
            {
                // kopie, zodat het skybox-materiaal in het project niet verandert
                _sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = _sky;
                if (_sky.HasProperty("_Exposure")) _skyExp0 = _sky.GetFloat("_Exposure");
            }
        }

        private void ApplyLight(float day, float cold)
        {
            float k = Mathf.Lerp(0.12f, 1f, day);
            if (flow.sun != null)
            {
                flow.sun.intensity = Mathf.Lerp(0.02f, Mathf.Lerp(_sun0, 0.55f, cold), day);
                flow.sun.color = Color.Lerp(_sunColor0, flow.greySun, cold);
            }
            if (flow.ceilingLamp != null) flow.ceilingLamp.intensity = Mathf.Lerp(_lamp0 * 1.1f, _lamp0 * Mathf.Lerp(0.6f, 0.4f, cold), day);
            RenderSettings.ambientSkyColor = _ambSky * k;
            RenderSettings.ambientEquatorColor = _ambEq * k;
            RenderSettings.ambientGroundColor = _ambGround * k;
            if (_sky != null && _sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", _skyExp0 * Mathf.Lerp(0.06f, 1f, day));
        }

        private Volume MakeGreyGrade()
        {
            var vol = gameObject.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 50;
            vol.weight = 0f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var ca = profile.Add<ColorAdjustments>(true);
            ca.saturation.Override(-80f);
            ca.postExposure.Override(-0.35f);
            ca.colorFilter.Override(new Color(0.88f, 0.92f, 1f));
            vol.profile = profile;
            return vol;
        }

        // =====================================================================
        // Kalender en klok
        // =====================================================================

        private void BuildCalendar()
        {
            // Aan dezelfde muur als de klok, links ervan (vanuit de kamer gezien), iets lager
            Vector3 n = ClockNormal();
            Vector3 left = Vector3.Cross(Vector3.up, n).normalized; // = links voor iemand die naar de muur kijkt
            Vector3 pos = new Vector3(-0.5f, 1.47f, 2.485f);
            if (flow.rewindClock != null) pos = flow.rewindClock.transform.position + n * 0.015f + Vector3.down * 0.38f + left * 0.5f;
            var c = WorldUI.CreateCanvas("Kalender", null, new Vector2(300, 380), 0.001f);
            c.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-n));
            _calendar = c.transform;
            WorldUI.AddPanel(c.transform, new Color(0.97f, 0.96f, 0.93f), Vector2.zero, Vector2.one);
            WorldUI.AddPanel(c.transform, new Color(0.78f, 0.16f, 0.14f), new Vector2(0f, 0.72f), Vector2.one);
            WorldUI.AddPanel(c.transform, new Color(0.2f, 0.2f, 0.2f), new Vector2(0.25f, 0.95f), new Vector2(0.3f, 1.02f));
            WorldUI.AddPanel(c.transform, new Color(0.2f, 0.2f, 0.2f), new Vector2(0.7f, 0.95f), new Vector2(0.75f, 1.02f));
            _calMonth = WorldUI.AddText(c.transform, "", 46, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 0.72f), new Vector2(1f, 0.95f), default, default, FontStyle.Bold);
            _calYear = WorldUI.AddText(c.transform, "", 110, new Color(0.15f, 0.15f, 0.15f), TextAnchor.MiddleCenter, new Vector2(0f, 0.08f), new Vector2(1f, 0.7f), default, default, FontStyle.Bold);
            SetCalendar(0);
        }

        private void SetCalendar(int monthOffset)
        {
            if (monthOffset == _shownMonth || _calMonth == null) return;
            bool flip = _shownMonth >= 0;
            _shownMonth = monthOffset;
            int m = startMonth - 1 + monthOffset;
            _calMonth.text = Months[m % 12];
            _calYear.text = (startYear + m / 12).ToString();
            if (flip && _sound != null) _sound.PlayAt(Synth.Sound.Tick, _calMonth.transform.position, 0.25f, 0.55f, 1f, 12f);
        }

        private void BuildClockHands()
        {
            if (flow.rewindClock == null) return;
            var r = flow.rewindClock.GetComponentInChildren<Renderer>();
            _clockNormal = ClockNormal();
            Vector3 center = r != null ? r.bounds.center : flow.rewindClock.transform.position;
            if (r != null) center += _clockNormal * (Vector3.Dot(r.bounds.extents, Abs(_clockNormal)) + 0.006f); // net voor de wijzerplaat
            var mat = WorldUI.Unlit(new Color(0.08f, 0.08f, 0.08f), false);
            _hourHand = MakeHand(center, 0.09f, 0.012f, mat);
            _minuteHand = MakeHand(center + _clockNormal * 0.003f, 0.13f, 0.008f, mat);
            SetHand(_hourHand, 0f);
            SetHand(_minuteHand, 0f);
        }

        private static Transform MakeHand(Vector3 center, float length, float width, Material mat)
        {
            var pivot = new GameObject("Wijzer").transform;
            pivot.position = center;
            var h = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(h.GetComponent<Collider>());
            h.transform.SetParent(pivot, false);
            h.transform.localPosition = new Vector3(0f, length * 0.5f, 0f);
            h.transform.localScale = new Vector3(width, length, 0.004f);
            h.GetComponent<Renderer>().sharedMaterial = mat;
            return pivot;
        }

        private Vector3 _clockNormal = Vector3.back;

        /// <summary>Richting waarin de wijzerplaat kijkt: de klok is een cilinder, dus zijn lokale "up" (IRLKitchenBuilder).</summary>
        private Vector3 ClockNormal() => flow != null && flow.rewindClock != null ? flow.rewindClock.transform.up : Vector3.back;

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        private void SetHand(Transform pivot, float degrees)
        {
            // draai rond de as loodrecht op de wijzerplaat
            pivot.rotation = Quaternion.LookRotation(-_clockNormal) * Quaternion.Euler(0f, 0f, -degrees);
        }

        // =====================================================================
        // Herinneringen (gouden / koude figuren in de keuken)
        // =====================================================================

        private GoldFigure Ghost(GoldFigure.Pose pose, Vector3 pos, Vector3 lookAt, Color color)
        {
            Vector3 d = lookAt - pos; d.y = 0f;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            var f = GoldFigure.Create(figureModel, pose, 1.75f, null, pos, yaw, color, 0f);
            _sound.PlayAt(Synth.Sound.Whoosh, pos + Vector3.up, 0.35f, 1.2f, 1f, 15f);
            _sound.PlayAt(Synth.Sound.Chime, pos + Vector3.up * 1.5f, 0.35f, color == Cold ? 0.6f : 1f, 1f, 15f);
            StartCoroutine(f.Ignite(1.6f, 0.85f));
            LookHint.Show(f.transform, 5f);
            return f;
        }

        private static void HoldProp(GoldFigure f, PrimitiveType type, Vector3 scale, bool lying = false)
        {
            Vector3 hands = (f.AnchorWorld(GoldFigure.Anchor.LeftHand) + f.AnchorWorld(GoldFigure.Anchor.RightHand)) * 0.5f;
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(f.transform, true);
            go.transform.position = hands + Vector3.up * 0.06f;
            go.transform.rotation = f.transform.rotation * (lying ? Quaternion.Euler(0f, 90f, 90f) : Quaternion.Euler(-20f, 0f, 0f));
            go.transform.localScale = scale;
            var m = new Material(Resources.Load<Shader>("IRL/Hologram"));
            m.SetColor("_BaseColor", GoldFigure.Gold);
            m.SetFloat("_Fill", 0.5f);
            m.SetFloat("_Lines", 0f);
            m.SetFloat("_ScanY", -100f);
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        private IEnumerator FadeOutGhost(GoldFigure f)
        {
            if (f == null) yield break;
            foreach (var r in f.GetComponentsInChildren<Renderer>())
                if (r.GetComponentInParent<GoldFigure>() == f && r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("M_Gold") == false)
                    StartCoroutine(FadeMat(r.sharedMaterial, 1.5f));
            yield return f.FadeTo(0f, 1.5f);
            f.gameObject.SetActive(false);
        }

        private static IEnumerator FadeMat(Material m, float duration)
        {
            float from = m.HasProperty("_Alpha") ? m.GetFloat("_Alpha") : 1f, t = 0f;
            while (t < duration) { t += Time.deltaTime; if (m.HasProperty("_Alpha")) m.SetFloat("_Alpha", from * (1f - t / duration)); yield return null; }
        }

        private void StartHeart(float interval, Transform source)
        {
            bool running = _heartInterval > 0f;
            _heartInterval = interval;
            _heartSource = source;
            if (!running) StartCoroutine(HeartLoop());
        }

        private IEnumerator HeartLoop()
        {
            while (_heartInterval > 0f)
            {
                if (_heartSource != null) _sound.PlayAt(Synth.Sound.Heartbeat, _heartSource.position + Vector3.up, 0.8f, 1f, 1f, 15f);
                yield return new WaitForSeconds(_heartInterval);
            }
        }

        private IEnumerator Say(string text, float seconds)
        {
            if (DialogueManager.Instance != null)
                DialogueManager.Instance.PlaySingleLine(new DialogueLine("Verteller", NarratorColor, text, seconds - 0.4f) { pauseAfter = 0.2f });
            yield return new WaitForSeconds(Mathf.Max(seconds, VoiceLibrary.Length("Verteller", text) + 0.6f));
        }

        // =====================================================================
        // Testmenu (desktop)
        // =====================================================================

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab)) _menu = !_menu;
            if (_menu)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) { Time.timeScale = 1f; SceneFlow.LoadYears(ScreeningChoice.IgnoredTrash); }
                if (Input.GetKeyDown(KeyCode.Alpha2)) { Time.timeScale = 1f; SceneFlow.LoadYears(ScreeningChoice.InsistedKeys); }
                if (Input.GetKeyDown(KeyCode.Alpha3)) { Time.timeScale = 1f; ColonExitTransition.RequestNext(); SceneFlow.LoadYears(ScreeningChoice.IgnoredTrash); }
                if (Input.GetKeyDown(KeyCode.Alpha4)) { Time.timeScale = 1f; SceneFlow.ResetSession(); SceneFlow.ReloadIrl(); }
                if (Input.GetKeyDown(KeyCode.H)) { Time.timeScale = 1f; SceneFlow.LoadHospital(); }
                if (Input.GetKeyDown(KeyCode.K)) { Time.timeScale = 1f; SceneFlow.LoadWhatIf(); }
            }
            if (Input.GetKeyDown(KeyCode.F)) { _fast = !_fast; Time.timeScale = _fast ? 4f : 1f; }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (_sky != null) Destroy(_sky);
        }

        private void OnGUI()
        {
            if (PlayerRigSelector.IsVR) return;
            if (!_menu)
            {
                GUI.Label(new Rect(10, 8, 300, 22), "<color=#ffffffaa>[Tab] testmenu</color>");
                return;
            }
            GUILayout.BeginArea(new Rect(10, 10, 340, 140), GUI.skin.box);
            GUILayout.Label("<b>KEUKEN DOOR DE JAREN</b>");
            GUILayout.Label("1 = slecht (3 jaar)     2 = goed (2 jaar)");
            GUILayout.Label("3 = slecht, met 'uit de darm'-overgang");
            GUILayout.Label($"4 = naar de keuken     F = 4× sneller ({(_fast ? "aan" : "uit")})");
            GUILayout.Label("H = ziekenhuis     K = wat als (goede jaren)");
            GUILayout.EndArea();
        }
    }
}
