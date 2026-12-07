using System;
using System.Collections;
using System.Collections.Generic;
using Oncologie.Core;
using Oncologie.IRL;
using Oncologie.Timeline;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Oncologie.UI
{
    /// <summary>
    /// Startscherm (scène Start_Menu): een rustige donkere ruimte met de titel, een grote "Start de ervaring"
    /// en een rij hoofdstukken om tijdens de demo meteen naar een deel te springen.
    /// Werkt in VR (richten + trekker/grip, via XRSimpleInteractable) en op desktop (klikken).
    /// Alles wordt runtime opgebouwd; teksten en volgorde staan in BuildCards().
    /// </summary>
    public class StartMenu : MonoBehaviour
    {
        [Tooltip("Darm-scène voor het hoofdstuk 'Darm' (zoals ExperienceFlowManager.colonScene in de keuken).")]
        public string colonScene = "Colon_Immersive_Walk";
        public string title = "De envelop";
        public string subtitle = "Een VR-ervaring over het bevolkingsonderzoek dikkedarmkanker";

        private class Card
        {
            public Transform root;
            public Action action;
            public float hover;
        }

        private readonly List<Card> _cards = new List<Card>();
        private bool _busy;
        private Transform _cam;

        private IEnumerator Start()
        {
            ScreenFader.Instance.SetImmediate(1f, Color.black);
            SetupDarkness();
            yield return null;
            var cam = WorldUI.MainCamera();
            _cam = cam != null ? cam.transform : null;

            BuildRoom();
            BuildCards();

            var music = gameObject.AddComponent<AudioSource>();
            music.clip = Synth.CreateClip(Synth.Sound.PadBright);
            music.loop = true; music.volume = 0.22f; music.Play();

            yield return ScreenFader.Instance.Fade(0f, 1.5f, Color.black);
            HintDisplay.Show(PlayerRigSelector.IsVR
                ? "Richt op een kaartje en druk op de trekker."
                : "Klik op een kaartje.  (Tijdens de demo: M = terug naar dit menu)");
        }

        private static void SetupDarkness()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.25f, 0.24f, 0.22f);
            RenderSettings.fog = false;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = new Color(0.02f, 0.02f, 0.03f);
            }
        }

        private void BuildRoom()
        {
            var disc = new GameObject("Vloer");
            disc.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Cylinder(2.2f, 2.2f, 0.04f, 64, FaceUV.Tiled(1f), FaceUV.Tiled(1f));
            disc.AddComponent<MeshRenderer>().sharedMaterial = WorldUI.Unlit(new Color(0.06f, 0.055f, 0.06f), false);
            disc.transform.position = new Vector3(0f, -0.04f, 0f);
            var rim = new GameObject("Vloer_Rand");
            rim.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Ring(2.16f, 2.22f, 96);
            rim.AddComponent<MeshRenderer>().sharedMaterial = WorldUI.Unlit(new Color(0.9f, 0.62f, 0.22f), false);
            rim.transform.position = new Vector3(0f, 0.003f, 0f);

            var dust = Fx.NewSystem("Stof", transform, new Vector3(0f, 2f, 0f));
            var m = dust.main;
            m.loop = true; m.prewarm = true; m.duration = 10f; m.startLifetime = 14f;
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.03f);
            m.startColor = new Color(1f, 0.78f, 0.4f, 0.5f);
            m.maxParticles = 400;
            var em = dust.emission; em.rateOverTime = 25f;
            var sh = dust.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(10f, 5f, 10f);
            dust.Play();

            // Titel
            var t = PaperPanel("Titel", new Vector3(0f, 2.15f, 2.6f), new Vector2(1500, 420), 0.0014f, "Verteller", false);
            WorldUI.AddText(t, title, 150, Ink, TextAnchor.MiddleCenter, new Vector2(0.04f, 0.38f), new Vector2(0.96f, 0.92f), default, default, FontStyle.Bold);
            WorldUI.AddText(t, subtitle, 52, Ink, TextAnchor.MiddleCenter, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.36f));
        }

        private void BuildCards()
        {
            AddCard("Start de ervaring", "Van het begin, in de keuken", new Vector3(0f, 1.35f, 1.75f), new Vector2(1000, 300), 0.0013f, "Luc",
                () => { SceneFlow.ResetSession(); SceneFlow.ReloadIrl(); });

            var chapters = new (string, string, Action)[]
            {
                ("1  Keuken", "de verjaardag", () => { SceneFlow.ResetSession(); SceneFlow.ReloadIrl(); }),
                ("2  Darm", "de wandeling", () => { SceneFlow.ResetSession(); SceneFlow.LoadColon(ScreeningChoice.IgnoredTrash, colonScene); }),
                ("3  Jaren", "zonder test", () => { SceneFlow.ResetSession(); SceneFlow.LoadYears(ScreeningChoice.IgnoredTrash); }),
                ("4  Zwarte kamer", "terugspoelen", () => { SceneFlow.ResetSession(); SceneFlow.LoadTimeline(SceneFlow.TimelinePart.Rewind, ScreeningChoice.IgnoredTrash); }),
                ("5  Tweede kans", "de test doen", () => { SceneFlow.ResetSession(); SceneFlow.StartSecondChance(); }),
                ("6  Jaren", "met test", () => { SceneFlow.ResetSession(); SceneFlow.LoadYears(ScreeningChoice.InsistedKeys); }),
            };
            float spread = 22f;
            for (int i = 0; i < chapters.Length; i++)
            {
                float a = (i - (chapters.Length - 1) * 0.5f) * spread * Mathf.Deg2Rad;
                var pos = new Vector3(Mathf.Sin(a) * 1.9f, 0.88f, Mathf.Cos(a) * 1.9f);
                var c = chapters[i];
                AddCard(c.Item1, c.Item2, pos, new Vector2(520, 260), 0.0011f, "Verteller", c.Item3);
            }
        }

        private static readonly Color Ink = new Color(0.17f, 0.14f, 0.12f);

        private Transform PaperPanel(string name, Vector3 pos, Vector2 size, float scale, string tapeSpeaker, bool tilt)
        {
            var style = SubtitleView.Active != null ? SubtitleView.Active.Style : SubtitleStyle.CreateDefault();
            var root = new GameObject(name).transform;
            root.position = pos;
            Vector3 look = pos - new Vector3(0f, pos.y, 0f);
            root.rotation = Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look.normalized : Vector3.forward);
            var canvas = WorldUI.CreateCanvas("Papier", root, size, scale);
            canvas.GetComponent<CanvasGroup>().alpha = 1f;
            if (tilt) canvas.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-1.5f, 1.5f));
            var paper = WorldUI.AddPanel(canvas.transform, style.paper, Vector2.zero, Vector2.one);
            paper.sprite = PaperSprites.Paper; paper.type = Image.Type.Sliced;
            var tape = WorldUI.AddPanel(canvas.transform, style.TapeFor(tapeSpeaker), new Vector2(0.38f, 0.9f), new Vector2(0.62f, 1.06f));
            tape.sprite = PaperSprites.Tape; tape.type = Image.Type.Sliced;
            return canvas.transform;
        }

        private void AddCard(string label, string sub, Vector3 pos, Vector2 size, float scale, string tape, Action action)
        {
            var canvasT = PaperPanel("Kaart_" + label, pos, size, scale, tape, true);
            WorldUI.AddText(canvasT, label, (int)(size.y * 0.3f), Ink, TextAnchor.MiddleCenter, new Vector2(0.05f, 0.42f), new Vector2(0.95f, 0.88f), default, default, FontStyle.Bold);
            WorldUI.AddText(canvasT, sub, (int)(size.y * 0.15f), Ink, TextAnchor.MiddleCenter, new Vector2(0.05f, 0.1f), new Vector2(0.95f, 0.42f));

            var root = canvasT.parent;
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(size.x * scale, size.y * scale, 0.03f);
            root.gameObject.AddComponent<XRSimpleInteractable>();           // eerst VR …
            var click = root.gameObject.AddComponent<ClickableObject>();     // … dan klikken
            click.hint = label.Trim();
            var card = new Card { root = root, action = action };
            click.onClicked.AddListener(() => Choose(card));
            _cards.Add(card);
        }

        private void Choose(Card card)
        {
            if (_busy) return;
            _busy = true;
            HintDisplay.Hide();
            StartCoroutine(Go(card));
        }

        private IEnumerator Go(Card card)
        {
            card.root.localScale = Vector3.one * 1.08f;
            yield return ScreenFader.Instance.Fade(1f, 0.8f, Color.black);
            card.action();
        }

        private void Update()
        {
            if (_cam == null) return;
            // zacht oplichten van het kaartje waar je naar kijkt/richt
            Transform looked = null;
            if (Physics.Raycast(_cam.position, _cam.forward, out var hit, 6f)) looked = hit.collider.transform;
            foreach (var c in _cards)
            {
                c.hover = Mathf.MoveTowards(c.hover, looked == c.root ? 1f : 0f, Time.deltaTime * 6f);
                if (!_busy) c.root.localScale = Vector3.one * (1f + 0.05f * c.hover);
            }
        }
    }

    /// <summary>
    /// Demo-sneltoets, overal: M (desktop) of beide grips 2 seconden ingedrukt (VR) → terug naar het startmenu.
    /// Doet niets als Start_Menu niet in Build Settings staat.
    /// </summary>
    public class DemoMenuShortcut : MonoBehaviour
    {
        private float _held;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindAnyObjectByType<DemoMenuShortcut>() != null) return;
            var go = new GameObject("[Demo] terug naar menu");
            DontDestroyOnLoad(go);
            go.AddComponent<DemoMenuShortcut>();
        }

        private void Update()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == SceneFlow.MenuScene) { _held = 0f; return; }
            bool both = false;
            var devs = new List<UnityEngine.XR.InputDevice>();
            UnityEngine.XR.InputDevices.GetDevicesWithCharacteristics(UnityEngine.XR.InputDeviceCharacteristics.Controller, devs);
            int grips = 0;
            foreach (var d in devs)
                if (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out bool g) && g) grips++;
            both = grips >= 2;
            _held = both ? _held + Time.unscaledDeltaTime : 0f;
            if (Input.GetKeyDown(KeyCode.M) || _held > 2f)
            {
                _held = 0f;
                SceneFlow.LoadMenu();
            }
        }
    }
}
