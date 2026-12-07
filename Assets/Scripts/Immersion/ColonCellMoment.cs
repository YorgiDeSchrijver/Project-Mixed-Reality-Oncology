using System.Collections.Generic;
using Oncologie.IRL;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Abstract moment bij elke poliep: de speler bekijkt de poliep van dichtbij in het donker.
/// Rondom (360°) liggen vier kijkpunten die je activeert door ernaar te kijken. Vooraan de poliep zelf, rechts
/// zijn cellen (die pas delen als je kijkt). Achter en links verschilt het per stadium, in lijn met het verhaal:
///  1: wat voelt Luc (niets)       en een gezonde cel
///  2: onzichtbaar bloed           en de stoelgangtest
///  3: weghalen bij coloscopie     en gezonde tegenover kwaadaardige cel
///  4: door de darmwand groeien    en uitzaaien
/// Alle uitleg staat hier (de dialoog in de darm staat uit). De vraag volgt in dezelfde omgeving, nadat alles ontdekt is. De speler kan rondlopen (thumbstick of WASD).
/// Geen automatische camerabeweging, geen textures, instancing voor de cellen.
/// De wereld rondom (WorldStyle) is instelbaar; kijkpunten en uitleg blijven in elke wereld hetzelfde:
///  - Tissue: een ring van weefselcellen die opzij geduwd wordt door de groeiende tumor.
///  - Cosmos: een sterrenhemel met een spiraal van cellen; zieke cellen breken uit hun baan.
///  - Bloodstream: je staat in een draaiende bloedstroom; dieper drijven er kankercellen mee.
///  - Membrane: je staat binnenin één grote cel; de wand gaat bulten en de kern zwelt.
/// </summary>
public class ColonCellMoment : MonoBehaviour
{
    // Nieuwe werelden alleen achteraan toevoegen: scènes bewaren de keuze als getal.
    public enum WorldStyle { Tissue, Cosmos, Bloodstream, Membrane }

    [Header("Referenties (leeg = automatisch zoeken)")]
    public ColonStory story;
    public ColonPathRider rider;
    public ColonQuestionPanel questionPanel;

    [Header("Wereld")]
    [Tooltip("Hoe de abstracte wereld rond de poliep eruitziet")]
    public WorldStyle worldStyle = WorldStyle.Tissue;

    [Header("Overgang")]
    [Tooltip("Seconden om naar donker te gaan (en weer terug)")]
    public float fadeSeconds = 0.8f;

    [Header("Opstelling")]
    [Tooltip("Afstand (m) van het startpunt tot de vier kijkpunten")]
    public float focusDistance = 2f;
    [Tooltip("Hoogte (m) van het grote poliepmodel")]
    public float polypSize = 0.9f;
    [Tooltip("Straal (m) van de eerste cel")]
    public float firstCellRadius = 0.28f;

    [Header("Kijken")]
    [Tooltip("Seconden kijken om een kijkpunt te activeren")]
    public float dwellSeconds = 1.2f;
    [Tooltip("Hoe precies je moet kijken (graden)")]
    public float gazeAngle = 18f;
    [Tooltip("Na zoveel seconden komt de vraag ook als niet alles ontdekt is")]
    public float maxExploreSeconds = 60f;

    [Header("Rondlopen")]
    [Tooltip("Snelheid (m/s) met de linker thumbstick of WASD")]
    public float walkSpeed = 1.2f;
    [Tooltip("Hoever (m) de speler van het startpunt mag")]
    public float walkRadius = 2.8f;

    [System.Serializable]
    public class StageTexts
    {
        [Tooltip("Volgorde: vooraan (poliep), rechts (cellen), achter, links")]
        public string[] titles = new string[4];
        [TextArea(2, 4)] public string[] explanations = new string[4];
    }

    [Header("Teksten per stadium (index 0 = stadium 1)")]
    public StageTexts[] stageTexts =
    {
        new StageTexts
        {
            titles = new[] { "Dit is de poliep", "De cellen in de poliep", "Wat voelt Luc?", "Een gezonde cel" },
            explanations = new[]
            {
                "Een klein bobbeltje aan de binnenkant van de darm.\nHier groeien de cellen net iets te snel.",
                "Ze delen vaker dan nodig is.\nZo groeit het bobbeltje, heel langzaam.",
                "Niets. Een beginnende poliep\ngeeft meestal geen enkel signaal.",
                "Ze deelt alleen als het nodig is\nen stopt daarna."
            }
        },
        new StageTexts
        {
            titles = new[] { "De poliep groeit", "De cellen in de poliep", "Bloed dat je niet ziet", "De stoelgangtest" },
            explanations = new[]
            {
                "Ze is groter dan eerst\nen de wand errond is rood en ontstoken.",
                "Ze blijven delen,\nook als dat niet nodig is.",
                "Een poliep kan heel lichtjes bloeden.\nTe weinig om zelf op te merken.",
                "De test spoort kleine beetjes bloed op\ndie je met het blote oog niet ziet."
            }
        },
        new StageTexts
        {
            titles = new[] { "Niet meer onschuldig", "De cellen in de poliep", "Weghalen", "Gezond of kwaadaardig?" },
            explanations = new[]
            {
                "In deze poliep zijn sommige cellen\nkwaadaardig geworden.",
                "Ze delen snel\nen groeien kriskras door elkaar.",
                "Tijdens een coloscopie kan de arts\nzo'n poliep vaak in één keer weghalen.",
                "De ene cel is regelmatig met een kleine kern,\nde andere grillig met grote kernen."
            }
        },
        new StageTexts
        {
            titles = new[] { "Een tumor", "De cellen in de tumor", "Door de darmwand", "Uitzaaien" },
            explanations = new[]
            {
                "De poliep is uitgegroeid tot kanker.\nHet weefsel errond sterft af.",
                "Ze delen ongeremd\nen verdringen alles rondom.",
                "De tumor groeit\ndoor de lagen van de darmwand heen.",
                "Kankercellen kunnen via bloed of lymfe\nop andere plaatsen terechtkomen."
            }
        }
    };

    [Header("Per stadium (index 0 = stadium 1)")]
    [Tooltip("Aantal delingen: 3 = 8 cellen, 7 = 128 cellen")]
    public int[] divisions = { 3, 4, 6, 7 };
    [Tooltip("Seconden per deling")]
    public float[] secondsPerDivision = { 2.2f, 1.8f, 1.3f, 1f };
    [Tooltip("Hoe ongeordend de kluwen is (0..1)")]
    public float[] chaos = { 0.1f, 0.35f, 0.7f, 1f };

    [Header("Kleuren")]
    public Color healthy = new Color(1f, 0.66f, 0.58f);
    public Color healthyCore = new Color(0.75f, 0.28f, 0.36f);
    public Color firstCell = new Color(1f, 0.5f, 0.75f);
    public Color tumour = new Color(0.85f, 0.06f, 0.1f);
    public Color tumourCore = new Color(0.28f, 0.01f, 0.12f);

    [Header("Weefsel zoals onder de microscoop (H&E-kleuring)")]
    [Tooltip("Roze bindweefsel tussen de crypten")]
    public Color stroma = new Color(0.86f, 0.6f, 0.8f);
    [Tooltip("Bleke slijmbekercellen in een gezonde crypte")]
    public Color mucin = new Color(0.95f, 0.9f, 0.98f);
    [Tooltip("Donkere, volle cellen van een ontspoorde crypte")]
    public Color dysplastic = new Color(0.55f, 0.28f, 0.62f);
    public Color nucleus = new Color(0.3f, 0.12f, 0.45f);
    public Color nucleolus = new Color(0.12f, 0.04f, 0.22f);
    [Tooltip("Kleine blauwe ontstekingscellen in het bindweefsel")]
    public Color lymphocyte = new Color(0.22f, 0.2f, 0.55f);

    [Header("Binnenin een cel")]
    public Color cytoplasm = new Color(0.97f, 0.78f, 0.85f);
    public Color mitochondrion = new Color(0.95f, 0.55f, 0.25f);
    public Color golgi = new Color(0.9f, 0.3f, 0.38f);
    public Color reticulum = new Color(0.35f, 0.6f, 0.85f);
    public Color lysosome = new Color(0.98f, 0.82f, 0.35f);

    const int MaxGenerations = 7;
    const int MaxInstances = 1023;   // maximum van DrawMeshInstanced; een volle reeks wordt meteen getekend
    const int CryptRows = 3, CryptsPerRow = 16, GobletsPerCrypt = 9, StromaCells = 170;
    const int Specks = 120, FreeCells = 40, MaxBuds = 4;
    const float TissueRadius = 4.4f;
    const int Polyp = 0, Cells = 1, Behind = 2, Left = 3, PointCount = 4;
    static readonly int ColorId = Shader.PropertyToID("_Color");

    enum Phase { Off, ToDark, Inside, FromDark }

    // membranen (doorschijnend), kernen en organellen (effen), en de cellen van de crypten (doorschijnend, minder driehoeken)
    class Batch
    {
        public readonly Matrix4x4[] matrices = new Matrix4x4[MaxInstances];
        public readonly Vector4[] colors = new Vector4[MaxInstances];
        public int count;
        public Mesh mesh;
        public Material material;
    }

    class Point
    {
        public Vector3 position;
        public Canvas canvas;
        public CanvasGroup group;
        public Text title, body;
        public RectTransform fill;
        public float gaze;
        public bool found;
        public float since;     // seconden sinds ontdekt
    }

    readonly Batch membranes = new Batch();
    readonly Batch cores = new Batch();
    readonly Batch goblets = new Batch();
    readonly Point[] points = new Point[PointCount];
    // boom van delingen: knoop i splitst in 2i+1 en 2i+2
    readonly Vector3[] nodes = new Vector3[(1 << (MaxGenerations + 1)) - 1];
    readonly List<Renderer> world = new List<Renderer>();
    readonly List<Renderer> hidden = new List<Renderer>();

    Mesh cellMesh, coreMesh;
    Material cellMaterial, coreMaterial, darkMaterial;
    MaterialPropertyBlock block;
    GameObject darkQuad;
    Canvas hud;
    Text hudText;
    ColonVignette vignette;
    Camera cam;
    InputAction moveAction;
    PolypStation[] stations = new PolypStation[0];
    Transform bigPolyp, smallPolyp;
    Vector3 smallPolypScale, smallPolypPosition;
    Vector3 returnHead;
    bool walking;

    Phase phase = Phase.Off;
    int stage;          // 1..4 zolang er een poliep verteld wordt, anders 0
    int shownStage;
    int found;
    float dark;         // 0 = helder, 1 = zwart
    float time;         // seconden sinds het moment begon
    Vector3 origin, forwardDir, rightDir;

    StageTexts Texts => stageTexts[Mathf.Clamp(shownStage - 1, 0, stageTexts.Length - 1)];

    /// <summary>Zolang dit waar is, wacht ColonStory met de vraag.</summary>
    bool StillExploring() => enabled && stage > 0 && (phase != Phase.Inside || (found < PointCount && time < maxExploreSeconds));

    void Awake()
    {
        moveAction = new InputAction("CelLopen", InputActionType.Value);
        moveAction.AddBinding("<XRController>{LeftHand}/thumbstick");
        moveAction.AddBinding("<Gamepad>/leftStick");
        moveAction.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
    }

    void Start()
    {
        if (story == null) story = FindAnyObjectByType<ColonStory>();
        if (rider == null) rider = FindAnyObjectByType<ColonPathRider>();
        if (questionPanel == null) questionPanel = FindAnyObjectByType<ColonQuestionPanel>();
        cam = rider != null && rider.head != null ? rider.head : Camera.main;

        Shader cellShader = Resources.Load<Shader>("ColonCell");
        Shader coreShader = Resources.Load<Shader>("ColonAbstract");
        Shader darkShader = Resources.Load<Shader>("ColonVignette");
        if (story == null || cam == null || cellShader == null || coreShader == null || darkShader == null)
        {
            Debug.LogError("ColonCellMoment: ColonStory, camera of shaders niet gevonden.");
            enabled = false;
            return;
        }

        story.onStoryStarted.AddListener(OnStoryStarted);
        story.onStoryFinished.AddListener(OnStoryFinished);
        story.holdQuestion = StillExploring;

        cellMaterial = new Material(cellShader) { enableInstancing = true };
        coreMaterial = new Material(coreShader) { enableInstancing = true };
        block = new MaterialPropertyBlock();
        cellMesh = Icosphere(2);
        coreMesh = Icosphere(1);
        membranes.mesh = cellMesh; membranes.material = cellMaterial;
        cores.mesh = coreMesh; cores.material = coreMaterial;
        goblets.mesh = coreMesh; goblets.material = cellMaterial;
        for (int i = 0; i < PointCount; i++) points[i] = CreatePoint(i);
        CreateHud();
        CreateDarkQuad(darkShader);
        CollectWorld();
    }

    void OnStoryStarted(string key)
    {
        stage = 0;
        foreach (var s in story.stations)
            if (s.sequenceKey == key) stage = s.stage;
    }

    void OnStoryFinished(string key) { stage = 0; }

    // ---------- opbouw ----------
    void CreateDarkQuad(Shader shader)
    {
        // dezelfde shader als het vignet, maar dan over het hele beeld en zwart
        darkMaterial = new Material(shader);
        darkMaterial.SetColor("_Color", Color.black);
        darkMaterial.SetFloat("_Inner", -2f);
        darkMaterial.SetFloat("_Softness", 1f);
        darkMaterial.renderQueue += 5;   // boven het vignet, onder tekst en panelen

        darkQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        darkQuad.name = "ColonCellMomentFade";
        Destroy(darkQuad.GetComponent<Collider>());
        darkQuad.transform.SetParent(cam.transform, false);
        float z = Mathf.Max(0.1f, cam.nearClipPlane * 2f);
        darkQuad.transform.localPosition = new Vector3(0f, 0f, z);
        darkQuad.transform.localScale = Vector3.one * z * 8f;
        var r = darkQuad.GetComponent<MeshRenderer>();
        r.sharedMaterial = darkMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        darkQuad.SetActive(false);
    }

    Point CreatePoint(int index)
    {
        var p = new Point();
        p.canvas = WorldUI.CreateCanvas("Kijkpunt" + index, transform, new Vector2(1100, 300), 0.001f);
        p.group = p.canvas.GetComponent<CanvasGroup>();
        var root = p.canvas.transform;
        p.title = WorldUI.AddText(root, "", 64, new Color(1f, 0.85f, 0.45f), TextAnchor.LowerCenter,
            new Vector2(0f, 0.62f), Vector2.one, default, default, FontStyle.Bold);
        // voortgangsbalk die volloopt terwijl je kijkt
        WorldUI.AddPanel(root, new Color(1f, 1f, 1f, 0.15f), new Vector2(0.3f, 0.55f), new Vector2(0.7f, 0.58f));
        var holder = WorldUI.AddPanel(root, Color.clear, new Vector2(0.3f, 0.55f), new Vector2(0.7f, 0.58f)).transform;
        p.fill = WorldUI.AddPanel(holder, new Color(1f, 0.85f, 0.45f), Vector2.zero, new Vector2(0f, 1f)).rectTransform;
        p.body = WorldUI.AddText(root, "", 40, new Color(1f, 0.95f, 0.93f), TextAnchor.UpperCenter,
            Vector2.zero, new Vector2(1f, 0.5f));
        WorldUI.MakeOverlay(p.canvas);
        p.canvas.gameObject.SetActive(false);
        return p;
    }

    void CreateHud()
    {
        hud = WorldUI.CreateCanvas("PoliepHud", transform, new Vector2(1100, 150), 0.0009f);
        hudText = WorldUI.AddText(hud.transform, "", 44, new Color(1f, 0.95f, 0.93f), TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, default, default, FontStyle.Bold);
        WorldUI.MakeOverlay(hud);
        hud.gameObject.SetActive(false);
    }

    // Alles wat bij de darm hoort en tijdens het moment weg moet
    void CollectWorld()
    {
        var wall = FindAnyObjectByType<ColonWallMotion>();
        if (wall != null) world.AddRange(wall.GetComponentsInChildren<Renderer>(true));
        foreach (var name in new[] { "Colon_EndFunnel_Start", "Colon_EndFunnel_End" })
        {
            var go = GameObject.Find(name);
            if (go != null) world.AddRange(go.GetComponentsInChildren<Renderer>(true));
        }
        stations = FindObjectsByType<PolypStation>(FindObjectsInactive.Include);
        foreach (var st in stations)
            world.AddRange((st.modelRoot != null ? st.modelRoot : st.transform).GetComponentsInChildren<Renderer>(true));
    }

    // Kopie van het poliepmodel van dit stadium, op maat geschaald en met de voet op 'foot'
    Transform ClonePolyp(int wantedStage, float size, Vector3 foot)
    {
        foreach (var st in stations)
        {
            if (st == null || st.stage != wantedStage || st.modelRoot == null) continue;
            var go = Instantiate(st.modelRoot.gameObject, foot, Quaternion.identity);
            go.name = "PoliepDetail";
            go.transform.localScale = st.modelRoot.lossyScale;
            go.SetActive(true);
            foreach (var attached in go.GetComponentsInChildren<WallAttached>(true)) Destroy(attached);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return go.transform;
            foreach (var r in renderers) r.enabled = true;
            Bounds b = Encapsulate(renderers);
            float factor = size / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.y, b.size.z));
            go.transform.localScale *= factor;
            b = Encapsulate(renderers);
            go.transform.position += foot - new Vector3(b.center.x, b.min.y, b.center.z);

            // draaien gebeurt om een as door het midden, niet om de (verschoven) oorsprong van het model
            var pivot = new GameObject("PoliepDraaipunt").transform;
            pivot.position = foot;
            go.transform.SetParent(pivot, true);
            return pivot;
        }
        return null;
    }

    static Bounds Encapsulate(Renderer[] renderers)
    {
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    // ---------- verloop ----------
    void Update()
    {
        bool wanted = stage > 0;
        float step = Time.deltaTime / Mathf.Max(0.05f, fadeSeconds);

        switch (phase)
        {
            case Phase.Off:
                if (wanted) { phase = Phase.ToDark; time = 0f; found = 0; }
                break;

            case Phase.ToDark:
                dark = Mathf.MoveTowards(dark, 1f, step);
                if (!wanted) phase = Phase.FromDark;
                else if (dark >= 1f) Enter();
                break;

            case Phase.Inside:
                dark = Mathf.MoveTowards(dark, wanted ? 0f : 1f, step);
                if (!wanted && dark >= 1f) { Leave(); phase = Phase.FromDark; }
                break;

            case Phase.FromDark:
                dark = Mathf.MoveTowards(dark, 0f, step);
                if (dark <= 0f) phase = Phase.Off;
                break;
        }

        bool fading = dark > 0.001f;
        if (darkQuad.activeSelf != fading) darkQuad.SetActive(fading);
        if (fading) darkMaterial.SetFloat("_Opacity", dark);

        if (phase == Phase.Inside)
        {
            time += Time.deltaTime;
            Walk();
            Explore();
            AnimatePolyps();
            Draw();
        }
    }

    // Het beeld is zwart: darm verbergen en alles rondom de speler neerzetten (vast in de wereld)
    void Enter()
    {
        phase = Phase.Inside;
        time = 0f;
        found = 0;
        shownStage = Mathf.Clamp(stage, 1, 4);

        origin = cam.transform.position;
        Vector3 forward = cam.transform.forward;
        forward.y = 0f;
        forwardDir = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
        rightDir = Vector3.Cross(Vector3.up, forwardDir);

        // het pad loslaten zodat de speler vrij kan rondlopen
        returnHead = origin;
        walking = rider != null && rider.xrOrigin != null;
        if (walking) { rider.enabled = false; moveAction.Enable(); }

        hidden.Clear();
        foreach (var r in world)
            if (r != null && r.enabled) { r.enabled = false; hidden.Add(r); }

        // het vignet zou de kijkpunten bedekken: tijdens het moment even uit
        if (vignette == null) vignette = FindAnyObjectByType<ColonVignette>();
        if (vignette != null) vignette.enabled = false;

        points[Polyp].position = origin + forwardDir * focusDistance;
        points[Cells].position = origin + rightDir * focusDistance;
        points[Behind].position = origin - forwardDir * focusDistance;
        points[Left].position = origin - rightDir * focusDistance;

        for (int i = 0; i < PointCount; i++)
        {
            Point p = points[i];
            p.gaze = 0f; p.found = false; p.since = 0f;
            string title = Texts.titles[i];
            p.title.text = i == Polyp ? title + " (" + shownStage + " van 4)" : title;
            p.body.text = "Kijk hier";
            p.fill.anchorMax = new Vector2(0f, 1f);
            p.canvas.transform.position = p.position + Vector3.up * 0.8f;
            LookFrom(p.canvas.transform, origin);
            p.canvas.gameObject.SetActive(true);
        }
        hud.gameObject.SetActive(true);
        PlaceHud(true);
        UpdateHud();

        bigPolyp = ClonePolyp(shownStage, polypSize, points[Polyp].position + Vector3.down * 0.45f);
        // een kleine poliep achter je, behalve bij stadium 4 (daar zie je de doorsnede van de wand)
        smallPolyp = shownStage < 4
            ? ClonePolyp(shownStage, polypSize * 0.45f, points[Behind].position + Vector3.down * 0.35f)
            : null;
        if (smallPolyp != null) { smallPolypScale = smallPolyp.localScale; smallPolypPosition = smallPolyp.position; }

        BuildDivisions(Setting(chaos));
    }

    void Leave()
    {
        if (walking)
        {
            // terug naar de plek in de darm (gebeurt terwijl het beeld zwart is)
            walking = false;
            moveAction.Disable();
            if (rider != null && rider.xrOrigin != null && cam != null)
            {
                rider.xrOrigin.position += returnHead - cam.transform.position;
                rider.enabled = true;
            }
        }
        foreach (var r in hidden) if (r != null) r.enabled = true;
        hidden.Clear();
        if (vignette != null) vignette.enabled = true;
        foreach (var p in points) if (p != null && p.canvas != null) p.canvas.gameObject.SetActive(false);
        if (hud != null) hud.gameObject.SetActive(false);
        if (bigPolyp != null) Destroy(bigPolyp.gameObject);
        if (smallPolyp != null) Destroy(smallPolyp.gameObject);
        bigPolyp = smallPolyp = null;
    }

    void Walk()
    {
        if (!walking) return;
        Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        if (input.sqrMagnitude < 0.02f) return;

        Vector3 forward = cam.transform.forward;
        forward.y = 0f;
        forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : forwardDir;
        Vector3 head = cam.transform.position;
        Vector3 next = head + (forward * input.y + Vector3.Cross(Vector3.up, forward) * input.x) * (walkSpeed * Time.deltaTime);

        // binnen de ruimte blijven en niet dwars door de kijkpunten
        Vector3 fromStart = next - origin;
        fromStart.y = 0f;
        if (fromStart.magnitude > walkRadius) next -= fromStart - fromStart.normalized * walkRadius;
        foreach (var p in points)
        {
            Vector3 away = next - p.position;
            away.y = 0f;
            if (away.magnitude < 0.7f) next += away.normalized * 0.7f - away;
        }

        Vector3 move = next - head;
        move.y = 0f;
        rider.xrOrigin.position += move;
    }

    // Kijken activeert een kijkpunt. Tijdens de vraag staan de kijkpunten stil en uit beeld.
    void Explore()
    {
        bool asking = questionPanel != null && questionPanel.IsOpen;
        Vector3 eye = cam.transform.position;

        foreach (var p in points)
        {
            if (p.found) p.since += Time.deltaTime;
            p.group.alpha = asking ? 0f : 1f - dark;
            LookFrom(p.canvas.transform, eye);
            if (asking || p.found) continue;

            bool looking = Vector3.Angle(cam.transform.forward, p.position - eye) <= gazeAngle
                        || Vector3.Angle(cam.transform.forward, p.canvas.transform.position - eye) <= gazeAngle * 0.6f;
            p.gaze = Mathf.Clamp(p.gaze + (looking ? Time.deltaTime : -Time.deltaTime), 0f, dwellSeconds);
            p.fill.anchorMax = new Vector2(p.gaze / Mathf.Max(0.1f, dwellSeconds), 1f);

            if (p.gaze < dwellSeconds) continue;
            p.found = true;
            found++;
            p.body.text = Texts.explanations[System.Array.IndexOf(points, p)];
            UpdateHud();
        }

        hud.gameObject.SetActive(!asking);
        PlaceHud(false);
    }

    void UpdateHud()
    {
        hudText.text = found < PointCount
            ? "Je bekijkt een poliep van dichtbij\nKijk rondom je: " + found + " van " + PointCount + " ontdekt"
            : "Alles ontdekt";
    }

    // Zachte hulptekst laag in beeld die de kijkrichting volgt
    void PlaceHud(bool snap)
    {
        Vector3 forward = cam.transform.forward;
        forward.y = 0f;
        forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : forwardDir;
        Vector3 target = cam.transform.position + forward * 1.7f + Vector3.down * 0.68f;
        hud.transform.position = snap ? target : Vector3.Lerp(hud.transform.position, target, 1f - Mathf.Exp(-3f * Time.deltaTime));
        LookFrom(hud.transform, cam.transform.position);
    }

    static void LookFrom(Transform label, Vector3 eye)
    {
        Vector3 look = label.position - eye;
        look.y = 0f;
        if (look.sqrMagnitude > 1e-4f) label.rotation = Quaternion.LookRotation(look, Vector3.up);
    }

    void AnimatePolyps()
    {
        // de grote poliep draait traag rond zodra je hem bekijkt
        if (bigPolyp != null && points[Polyp].found) bigPolyp.Rotate(0f, 20f * Time.deltaTime, 0f, Space.World);

        // coloscopie (stadium 3): na het aansnoeren van de lus komt de poliep los en verdwijnt
        if (smallPolyp != null && shownStage == 3 && points[Behind].found)
        {
            float k = Mathf.SmoothStep(0f, 1f, (points[Behind].since - 2f) / 2.5f);
            smallPolyp.position = smallPolypPosition + Vector3.up * (0.6f * k);
            smallPolyp.localScale = smallPolypScale * (1f - k);
        }
    }

    float Setting(float[] perStage) => perStage[Mathf.Clamp(shownStage - 1, 0, perStage.Length - 1)];

    // Waar elke dochtercel terechtkomt. Geordend: om en om langs vaste assen. Chaotisch: willekeurige richtingen.
    void BuildDivisions(float disorder)
    {
        var rng = new System.Random(100 + shownStage);
        nodes[0] = Vector3.zero;
        int generation = 0;
        float distance = firstCellRadius * 0.9f;

        for (int i = 0; i < (1 << MaxGenerations) - 1; i++)
        {
            if (i >= (1 << (generation + 1)) - 1) { generation++; distance *= 0.82f; }
            Vector3 ordered = generation % 3 == 0 ? forwardDir : generation % 3 == 1 ? Vector3.up : rightDir;
            var random = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f);
            Vector3 axis = Vector3.Slerp(ordered, random.normalized, disorder).normalized;
            float reach = distance * (1f + ((float)rng.NextDouble() - 0.5f) * disorder);
            nodes[2 * i + 1] = nodes[i] + axis * reach;
            nodes[2 * i + 2] = nodes[i] - axis * reach;
        }
    }

    // ---------- tekenen ----------
    void Draw()
    {
        float now = Time.time;
        float disorder = Setting(chaos);
        int maxGeneration = Mathf.Min(MaxGenerations, divisions[Mathf.Clamp(shownStage - 1, 0, divisions.Length - 1)]);
        float progress = points[Cells].found
            ? Mathf.Clamp(points[Cells].since / Mathf.Max(0.2f, Setting(secondsPerDivision)), 0f, maxGeneration)
            : 0f;

        float pressure = progress / MaxGenerations;
        switch (worldStyle)
        {
            case WorldStyle.Cosmos: DrawCosmos(now, pressure); break;
            case WorldStyle.Bloodstream: DrawBloodstream(now, pressure); DrawSpecks(now); break;
            case WorldStyle.Membrane: DrawMembrane(now, pressure); break;
            default: DrawTissue(now, pressure); DrawFreeCells(now); DrawSpecks(now); break;
        }
        DrawCluster(now, disorder, maxGeneration, progress);
        DrawBehindAndLeft(now);
        DrawBase(Polyp, 0.55f, 0.45f);
        if (smallPolyp != null) DrawBase(Behind, 0.35f, 0.35f);
        DrawZoomTrail(now);
        DrawBuds(now, progress / Mathf.Max(1, maxGeneration));

        Flush(cores);
        Flush(goblets);
        Flush(membranes);
    }

    // Darmslijmvlies zoals onder de microscoop: crypten (rozetten van slijmbekercellen rond een holte)
    // op roze bindweefsel. Hoger stadium en dicht bij de tumor: de crypten ontsporen (dysplasie).
    // Een groeiende tumor duwt ze opzij.
    void DrawTissue(float now, float pressure)
    {
        Vector3 pushCentre = origin + rightDir * TissueRadius;
        float stageSick = (shownStage - 1) / 3f;
        float cryptRadius = TissueRadius * Mathf.PI / CryptsPerRow * 0.78f;

        for (int row = 0; row < CryptRows; row++)
            for (int column = 0; column < CryptsPerRow; column++)
            {
                int id = row * CryptsPerRow + column;
                float hash = Mathf.Repeat(id * 0.618034f, 1f);
                float angle = (column + (row & 1) * 0.5f) / CryptsPerRow * Mathf.PI * 2f;
                Vector3 outward = forwardDir * Mathf.Cos(angle) + rightDir * Mathf.Sin(angle);
                float height = (row - (CryptRows - 1) * 0.5f) * cryptRadius * 2.1f;
                Vector3 centre = origin + outward * TissueRadius + Vector3.up * height;

                Vector3 away = centre - pushCentre;
                float push = Mathf.Max(0f, 1f - away.magnitude / 1.8f) * pressure;
                centre += away.normalized * push * 0.6f;

                float dys = Mathf.Clamp01(stageSick * (0.35f + 0.65f * hash) * 0.85f + push * 1.2f);
                float radius = cryptRadius * (1f + 0.02f * Mathf.Sin(now * 0.9f + id)) * (1f + 0.3f * dys * (hash - 0.3f));
                DrawCrypt(centre, outward, radius, dys, now, id);
            }

        // ontstekingscellen in het bindweefsel; meer bij een ziekere darm
        int lymphocytes = Mathf.RoundToInt(StromaCells * (0.6f + 0.4f * stageSick));
        for (int i = 0; i < lymphocytes; i++)
        {
            float angle = i * 2.39996f;
            float height = (Mathf.Repeat(i * 0.7548f, 1f) - 0.5f) * cryptRadius * 6.4f;
            Vector3 outward = forwardDir * Mathf.Cos(angle) + rightDir * Mathf.Sin(angle);
            Vector3 position = origin + outward * (TissueRadius + 0.06f) + Vector3.up * height;
            Add(cores, position, 0.02f + 0.014f * Mathf.Repeat(i * 0.377f, 1f), lymphocyte);
        }
    }

    // Eén crypte, met de opening naar de speler gericht
    void DrawCrypt(Vector3 centre, Vector3 outward, float radius, float dys, float now, int id)
    {
        Vector3 facing = -outward;
        Vector3 side = Vector3.Cross(Vector3.up, outward).normalized;
        Quaternion flat = Quaternion.LookRotation(facing, Vector3.up);

        // roze bindweefsel achter de crypte, en de bleke holte in het midden (die dichtgroeit bij dysplasie)
        // groot genoeg om de gaten tussen de crypten te vullen; elk op een iets andere diepte, zodat ze niet flikkeren
        float back = 0.14f + 0.012f * Mathf.Repeat(id * 0.377f, 1f);
        AddTRS(cores, centre + outward * back, flat, new Vector3(radius * 1.55f, radius * 1.55f, 0.02f), stroma * 0.6f);
        float lumen = radius * 0.26f * (1f - 0.7f * dys);
        if (lumen > 0.01f) AddTRS(cores, centre + outward * 0.04f, flat, new Vector3(lumen, lumen, 0.015f), mucin * 0.85f);

        float length = radius * 0.42f;
        float width = radius * 0.2f * (1f - 0.4f * dys);              // ontspoord: smaller en dichter op elkaar
        Color cell = Color.Lerp(mucin, dysplastic, dys);
        cell.a = 0.95f;
        Color core = Color.Lerp(nucleus, tumourCore, dys * 0.6f);

        for (int g = 0; g < GobletsPerCrypt; g++)
        {
            float a = (g + Mathf.Repeat(id * 0.377f, 1f)) / GobletsPerCrypt * Mathf.PI * 2f
                      + dys * 0.35f * Mathf.Sin(g * 2.3f + id);
            Vector3 radial = side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
            Vector3 position = centre + radial * (radius * 0.55f * (1f + 0.08f * dys * Mathf.Sin(now * 1.5f + g + id)));
            Quaternion along = Quaternion.LookRotation(radial, facing);

            AddTRS(goblets, position, along, new Vector3(width, width * 0.7f, length * 0.5f), cell);

            // kern aan de buitenkant van de cel; bij dysplasie groot, langgerekt en dubbel gestapeld
            Vector3 basal = position + radial * (length * 0.48f);
            Vector3 size = new Vector3(width * 0.4f, width * 0.35f, width * 0.45f) * (1f + 1.2f * dys);
            AddTRS(cores, basal, along, size, core);
            if (dys > 0.45f) AddTRS(cores, basal - radial * (length * 0.3f), along, size * 0.9f, core);
        }
    }

    // De delende cellen: één cel die wacht tot je kijkt, daarna telkens elke cel in twee
    void DrawCluster(float now, float disorder, int maxGeneration, float progress)
    {
        Vector3 centre = points[Cells].position;
        int generation = Mathf.Min((int)progress, Mathf.Max(0, maxGeneration - 1));
        float split = Mathf.SmoothStep(0f, 1f, progress - generation);

        int first = (1 << (generation + 1)) - 1;     // eerste knoop van de volgende generatie
        int cells = 1 << (generation + 1);
        float childRadius = firstCellRadius * Mathf.Pow(0.85f, generation + 1);
        float parentRadius = childRadius / 0.85f;
        float sickness = Mathf.Clamp01(progress / MaxGenerations + disorder * 0.35f);

        for (int c = 0; c < cells; c++)
        {
            int node = first + c;
            float hash = Mathf.Repeat(node * 0.618034f, 1f);
            Vector3 local = Vector3.Lerp(nodes[(node - 1) / 2], nodes[node], split);
            // onrust: bij hogere stadia trillen en zwellen de cellen
            local += new Vector3(Mathf.Sin(now * 3f + node), Mathf.Sin(now * 2.3f + node * 2f), Mathf.Sin(now * 2.7f + node * 3f))
                     * 0.025f * disorder;
            float radius = Mathf.Lerp(parentRadius, childRadius, split)
                           * (1f + (hash - 0.5f) * 0.7f * disorder + 0.06f * Mathf.Sin(now * 2f + hash * 6.28f));
            // weinig cellen: met organellen; daarna alleen membraan en kern
            DrawCell(centre + local, radius, sickness, now, node, cells <= 8 ? 2 : 1);
        }
    }

    // Eén cel zoals in een schoolboek: doorschijnend membraan, kern met kernlichaampje,
    // en bij detail 2 ook mitochondriën, Golgi-apparaat, endoplasmatisch reticulum en lysosomen.
    // Kankercellen (sick) krijgen een grotere, scheve kern.
    void DrawCell(Vector3 centre, float radius, float sick, float now, int seed, int detail, float alpha = 1f)
    {
        float hash = Mathf.Repeat(seed * 0.618034f, 1f);
        Color membrane = Color.Lerp(cytoplasm, tumour, sick) * (0.85f + 0.3f * hash);
        membrane.a = alpha;
        Add(membranes, centre, radius, membrane);

        Vector3 view = cam.transform.position - centre;
        view = view.sqrMagnitude > 1e-4f ? view.normalized : -forwardDir;
        Vector3 u = Vector3.Cross(view, Mathf.Abs(view.y) > 0.95f ? Vector3.forward : Vector3.up).normalized;
        Vector3 v = Vector3.Cross(view, u);

        Vector3 shift = (u * Mathf.Sin(seed * 1.3f) + v * Mathf.Cos(seed * 2.1f)) * radius * (0.06f + 0.2f * sick);
        float nucleusRadius = radius * (0.32f + 0.22f * sick * (0.6f + 0.4f * hash));
        Vector3 nucleusCentre = centre + shift;
        Add(cores, nucleusCentre, nucleusRadius, Color.Lerp(nucleus, tumourCore, sick * 0.6f));
        // het kernlichaampje ligt op de kant naar de speler, zodat het zichtbaar is
        Add(cores, nucleusCentre + view * nucleusRadius * 0.75f, nucleusRadius * (0.3f + 0.15f * sick), nucleolus);

        if (detail < 2) return;
        float spin = seed * 1.7f + now * 0.08f;

        // mitochondriën: oranje boontjes langs de rand
        for (int m = 0; m < 3; m++)
        {
            float a = spin + m * 2.1f;
            Vector3 radial = u * Mathf.Cos(a) + v * Mathf.Sin(a);
            Vector3 tangent = -u * Mathf.Sin(a) + v * Mathf.Cos(a);
            AddTRS(cores, centre + radial * radius * 0.66f, Quaternion.LookRotation(tangent, view),
                new Vector3(radius * 0.11f, radius * 0.09f, radius * 0.25f), mitochondrion);
        }

        // Golgi-apparaat: drie gebogen staafjes naast de kern
        for (int layer = 0; layer < 3; layer++)
            for (int d = 0; d < 5; d++)
            {
                float a = spin + 1.05f + (d - 2) * 0.22f;
                float r = nucleusRadius * 1.3f + radius * 0.07f * layer;
                Add(cores, nucleusCentre + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r, radius * 0.05f, golgi);
            }

        // endoplasmatisch reticulum: een golvende blauwe band aan de andere kant van de kern
        for (int d = 0; d < 10; d++)
        {
            float a = spin + 3.4f + (d - 4.5f) * 0.2f;
            float r = nucleusRadius * 1.45f + radius * 0.04f * Mathf.Sin(d * 1.9f + now * 1.2f);
            Add(cores, nucleusCentre + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r, radius * 0.045f, reticulum);
        }

        // lysosomen: kleine gele bolletjes
        for (int l = 0; l < 4; l++)
        {
            float a = spin * 0.5f + l * 1.6f + 0.6f;
            Vector3 position = centre + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius * (0.45f + 0.1f * (l % 2)) + view * radius * 0.2f;
            Add(cores, position, radius * (0.055f + 0.015f * l), lysosome);
        }
    }

    // ---------- kijkpunt achter en links: per stadium iets anders ----------
    void DrawBehindAndLeft(float now)
    {
        Point behind = points[Behind], left = points[Left];
        float b = behind.found ? behind.since : -1f;   // -1 = nog niet bekeken
        float l = left.found ? left.since : -1f;
        switch (shownStage)
        {
            case 1: DrawNoSignal(behind.position, b); DrawHealthyCell(now); break;
            case 2: DrawBleeding(behind.position, b, now); DrawStoolTest(left.position, l, now); break;
            case 3: DrawSnare(behind.position, b); DrawComparison(left.position, l, now); break;
            default: DrawInvasion(behind.position, b, now); DrawSpreading(left.position, l, now); break;
        }
    }

    // Stadium 1: een signaal vertrekt vanuit de poliep en dooft uit voor het ergens aankomt
    void DrawNoSignal(Vector3 centre, float since)
    {
        if (since < 0f) return;
        for (int wave = 0; wave < 3; wave++)
        {
            float k = Mathf.Repeat(since * 0.35f + wave / 3f, 1f);
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2f;
                Vector3 position = centre + (rightDir * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * (0.2f + 0.35f * k);
                Add(cores, position, 0.014f * (1f - k), new Color(0.55f, 0.75f, 1f) * (1f - k));
            }
        }
    }

    // Stadium 2: heel kleine druppeltjes bloed vallen van de poliep
    void DrawBleeding(Vector3 centre, float since, float now)
    {
        if (since < 0f) return;
        for (int i = 0; i < 6; i++)
        {
            float k = Mathf.Repeat(now * 0.3f + i * 0.618f, 1f);
            Vector3 position = centre + rightDir * ((i - 2.5f) * 0.05f) + Vector3.up * (-0.1f - 0.55f * k * k);
            Add(cores, position, 0.016f * (1f - 0.6f * k), tumour);
        }
    }

    // Stadium 2: een testbuisje; de verborgen spoortjes bloed lichten op als je kijkt
    void DrawStoolTest(Vector3 centre, float since, float now)
    {
        var glass = new Color(0.7f, 0.85f, 0.95f, 0.7f);
        AddScaled(membranes, centre, new Vector3(0.14f, 0.42f, 0.14f), glass);
        AddScaled(cores, centre + Vector3.up * 0.46f, new Vector3(0.12f, 0.07f, 0.12f), new Color(0.2f, 0.6f, 0.45f));
        AddScaled(cores, centre + Vector3.down * 0.24f, new Vector3(0.08f, 0.1f, 0.08f), new Color(0.35f, 0.2f, 0.1f));
        float lit = since < 0f ? 0f : Mathf.Clamp01((since - 0.5f) / 1.5f);
        for (int i = 0; i < 9; i++)
        {
            Vector3 offset = new Vector3(Mathf.Sin(i * 2.4f) * 0.06f, -0.28f + i * 0.025f, Mathf.Cos(i * 2.4f) * 0.06f);
            Color color = Color.Lerp(new Color(0.3f, 0.15f, 0.08f), new Color(1f, 0.15f, 0.1f), lit);
            Add(cores, centre + offset, 0.009f + 0.012f * lit * (0.8f + 0.2f * Mathf.Sin(now * 4f + i)), color);
        }
    }

    // Stadium 3: een lus snoert zich rond de voet van de poliep en neemt hem mee
    void DrawSnare(Vector3 centre, float since)
    {
        if (since < 0f) return;
        float tighten = Mathf.SmoothStep(0f, 1f, since / 2f);
        float lift = Mathf.SmoothStep(0f, 1f, (since - 2f) / 2.5f);
        if (lift >= 0.99f) return;
        float radius = Mathf.Lerp(0.36f, 0.09f, tighten);
        Vector3 middle = centre + Vector3.up * (-0.28f + 0.6f * lift);
        for (int i = 0; i < 36; i++)
        {
            float a = i / 36f * Mathf.PI * 2f;
            Vector3 position = middle + (rightDir * Mathf.Cos(a) + forwardDir * Mathf.Sin(a)) * radius * (1f - lift);
            Add(cores, position, 0.013f * (1f - lift), new Color(0.8f, 0.9f, 1f));
        }
    }

    // Stadium 3: links een gezonde, regelmatige cel; rechts een grillige met grote kernen
    void DrawComparison(Vector3 centre, float since, float now)
    {
        float k = since < 0f ? 0f : Mathf.SmoothStep(0f, 1f, since / 1.5f);
        DrawCell(centre + forwardDir * -0.32f, 0.22f, 0f, now, 20, 2);

        Vector3 sick = centre + forwardDir * 0.32f;
        Color color = Color.Lerp(healthy, tumour, k);
        color.a = 1f;
        for (int i = 0; i < 4; i++)
        {
            float a = i * 2.1f;
            Vector3 lump = (forwardDir * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * (0.09f * k);
            float wobble = 1f + 0.12f * k * Mathf.Sin(now * 2.5f + i * 1.7f);
            Add(membranes, sick + lump, (0.14f + 0.025f * i * k) * wobble, color);
            Add(cores, sick + lump * 0.8f, 0.03f + 0.045f * k * (i % 2 == 0 ? 1f : 0.6f), Color.Lerp(nucleus, tumourCore, k));
        }
    }

    // Stadium 4: doorsnede van de darmwand in drie lagen; kankercellen dringen er stap voor stap door
    void DrawInvasion(Vector3 centre, float since, float now)
    {
        float depth = since < 0f ? 0f : Mathf.Clamp01(since / 5f);
        for (int row = 0; row < 3; row++)
            for (int column = -4; column <= 4; column++)
            {
                Vector3 position = centre + rightDir * (column * 0.15f) + Vector3.up * (0.2f - row * 0.2f);
                // een wig vanuit het midden die dieper gaat
                bool invaded = Mathf.Abs(column) <= 3 - row && depth * 3.2f > row + Mathf.Abs(column) * 0.3f;
                Color color = invaded ? tumour : Color.Lerp(healthy, healthyCore, row * 0.35f);
                color.a = 0.9f;
                float radius = 0.08f * (invaded ? 1.15f + 0.1f * Mathf.Sin(now * 3f + column + row) : 1f);
                Add(membranes, position, radius, color);
                Add(cores, position, radius * (invaded ? 0.55f : 0.3f), invaded ? tumourCore : healthyCore);
            }
    }

    // Stadium 4: een bloedvat waarin losgekomen kankercellen wegdrijven
    void DrawSpreading(Vector3 centre, float since, float now)
    {
        var wall = new Color(0.9f, 0.3f, 0.3f, 0.45f);
        for (int i = 0; i < 9; i++)
            AddScaled(membranes, centre + forwardDir * ((i - 4) * 0.17f), Vector3.one * 0.17f, wall);
        if (since < 0f) return;
        for (int i = 0; i < 4; i++)
        {
            float k = Mathf.Repeat(since * 0.18f + i * 0.25f, 1f);
            if (since * 0.18f < i * 0.25f) continue;   // ze komen een voor een los
            Vector3 position = centre + forwardDir * Mathf.Lerp(-0.7f, 0.7f, k) + Vector3.up * (0.03f * Mathf.Sin(now * 3f + i * 2f));
            float radius = 0.065f * Mathf.Clamp01(Mathf.Min(k, 1f - k) * 8f);
            Color color = tumour;
            color.a = 1f;
            Add(membranes, position, radius, color);
            Add(cores, position, radius * 0.55f, tumourCore);
        }
    }

    // Eén gezonde cel: deelt één keer netjes in twee en blijft dan rustig
    void DrawHealthyCell(float now)
    {
        Point p = points[Left];
        float split = p.found ? Mathf.SmoothStep(0f, 1f, (p.since - 0.5f) / 2.5f) : 0f;
        float radius = Mathf.Lerp(0.3f, 0.23f, split) * (1f + 0.04f * Mathf.Sin(now * 1.2f));
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 position = p.position + forwardDir * (side * 0.25f * split);
            DrawCell(position, radius, 0f, now, 30 + side, 2);
        }
    }

    // Een bultje darmwand onder de poliep, zodat duidelijk is dat hij uit de wand groeit
    void DrawBase(int point, float width, float depthBelow)
    {
        Vector3 position = points[point].position + Vector3.down * (depthBelow + 0.06f);
        AddScaled(cores, position, new Vector3(width, 0.09f, width), healthy * 0.55f);
    }

    // Spoor van lichtpuntjes van de poliep naar zijn cellen: "dit zit er in de poliep"
    void DrawZoomTrail(float now)
    {
        if (!points[Polyp].found) return;
        Vector3 from = points[Polyp].position, to = points[Cells].position;
        for (int i = 0; i < 24; i++)
        {
            float k = Mathf.Repeat(i / 24f + now * 0.08f, 1f);
            Vector3 position = Vector3.Slerp(from - origin, to - origin, k) + origin + Vector3.down * 0.25f;
            Add(cores, position, 0.018f, firstCell);
        }
    }

    // Losse gezonde cellen boven en onder de speler, zodat er ook daar iets te zien is
    void DrawFreeCells(float now)
    {
        for (int i = 0; i < FreeCells; i++)
        {
            float side = (i & 1) == 0 ? 1f : -1f;
            float hash = Mathf.Repeat(i * 0.618034f, 1f);
            float angle = i * 2.39996f + now * 0.025f * side;
            float distance = 0.6f + 3f * Mathf.Repeat(i * 0.377f, 1f);
            float height = side > 0f ? 1.5f + 1.4f * hash : -(1.5f + 0.5f * hash);
            Vector3 position = origin + new Vector3(Mathf.Cos(angle) * distance,
                height + 0.1f * Mathf.Sin(now * 0.5f + i), Mathf.Sin(angle) * distance);
            DrawCell(position, 0.08f + 0.09f * hash, 0f, now, 50 + i, 1, 0.8f);
        }
    }

    // Vanaf stadium 3 ontstaan er ook elders in het weefsel nieuwe haarden: de ziekte verspreidt zich
    void DrawBuds(float now, float progress)
    {
        int buds = shownStage >= 4 ? MaxBuds : shownStage == 3 ? 2 : 0;
        for (int b = 0; b < buds; b++)
        {
            float grow = Mathf.SmoothStep(0f, 1f, (progress - 0.5f - b * 0.1f) * 4f);
            if (grow <= 0f) continue;
            float angle = (45f + b * 90f) * Mathf.Deg2Rad;   // tussen de kijkpunten in
            Vector3 outward = forwardDir * Mathf.Cos(angle) + rightDir * Mathf.Sin(angle);
            Vector3 centre = origin + outward * (TissueRadius - 0.5f) + Vector3.up * (b % 2 == 0 ? 0.35f : -0.35f);
            for (int c = 0; c < 8; c++)
            {
                int node = 7 + c;   // dezelfde vorm als de derde deling
                float hash = Mathf.Repeat(node * 0.618034f + b * 0.21f, 1f);
                Vector3 position = centre + nodes[node] * grow;
                float radius = (0.12f + 0.07f * hash) * grow * (1f + 0.08f * Mathf.Sin(now * 2.5f + c + b));
                Color color = tumour;
                color.a = 1f;
                Add(membranes, position, radius, color);
                Add(cores, position, radius * 0.5f, tumourCore);
            }
        }
    }

    // Zwevende deeltjes geven diepte aan het donker
    void DrawSpecks(float now)
    {
        for (int i = 0; i < Specks; i++)
        {
            float y = 1f - 2f * (i + 0.5f) / Specks;
            float ring = Mathf.Sqrt(1f - y * y);
            float angle = i * 2.39996f + now * 0.02f;
            float distance = 1.4f + 2.6f * Mathf.Repeat(i * 0.618034f, 1f);
            Vector3 position = origin + new Vector3(Mathf.Cos(angle) * ring, y * 0.7f, Mathf.Sin(angle) * ring) * distance;
            position.y += 0.08f * Mathf.Sin(now * 0.4f + i);
            Add(cores, position, 0.006f + 0.006f * Mathf.Repeat(i * 0.37f, 1f), healthy * 0.7f);
        }
    }

    // ---------- andere werelden ----------
    const int Stars = 260, DiscCells = 110, FlowCells = 150, DomePoints = 380, Chromatin = 14;

    // Hoe ziek de wereld rondom is: hoger stadium en verder gedeelde cellen
    float Sickness(float pressure, float stageWeight, float pressureWeight)
        => Mathf.Clamp01((shownStage - 1) / 3f * stageWeight + pressure * pressureWeight);

    Vector3 Around(float angle, float distance, float height)
        => origin + (forwardDir * Mathf.Cos(angle) + rightDir * Mathf.Sin(angle)) * distance + Vector3.up * height;

    // Cosmos: sterren ver weg en een trage spiraal van cellen onder ooghoogte. Zieke cellen breken uit hun baan.
    void DrawCosmos(float now, float pressure)
    {
        float sick = Sickness(pressure, 0.6f, 0.6f);
        var star = new Color(0.85f, 0.9f, 1f);

        for (int i = 0; i < Stars; i++)
        {
            float hash = Mathf.Repeat(i * 0.618034f, 1f);
            float y = 1f - 1.5f * (i + 0.5f) / Stars;            // vooral boven de horizon
            float ring = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            float angle = i * 2.39996f;
            float distance = 6f + 2f * Mathf.Repeat(i * 0.377f, 1f);
            Vector3 position = origin + new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring) * distance;
            float twinkle = 0.7f + 0.3f * Mathf.Sin(now * (1f + 2f * hash) + i);
            Color color = hash < sick * 0.35f ? tumour : star;
            Add(cores, position, (0.012f + 0.012f * hash) * twinkle, color * twinkle);
        }

        for (int i = 0; i < DiscCells; i++)
        {
            float hash = Mathf.Repeat(i * 0.618034f + 0.3f, 1f);
            float distance = 2.6f + 1.8f * Mathf.Repeat(i * 0.377f, 1f);
            // drie armen; binnen sneller dan buiten, zoals een sterrenstelsel
            float angle = (i % 3) * 2.0944f + distance * 0.9f + now * 0.05f * (3.5f / distance);
            float height = -0.6f + 0.12f * Mathf.Sin(now * 0.4f + i);

            bool rogue = hash < sick * 0.4f;
            if (rogue)
            {
                angle += now * 0.15f * hash;
                distance += 0.4f * Mathf.Sin(now * 0.7f + i);
                height += 0.5f * Mathf.Sin(now * 0.5f + i * 1.3f);
            }

            float radius = (0.05f + 0.06f * hash) * (rogue ? 1.4f : 1f);
            Color color = rogue ? tumour : healthy * 0.8f;
            color.a = 0.9f;
            Vector3 position = Around(angle, distance, height);
            Add(membranes, position, radius, color);
            Add(cores, position, radius * (rogue ? 0.5f : 0.3f), rogue ? tumourCore : healthyCore);
        }
    }

    // Bloodstream: bloedcellen draaien in een stroom rond de speler. Vanaf stadium 3 drijven er kankercellen mee.
    void DrawBloodstream(float now, float pressure)
    {
        float speed = 0.1f + 0.06f * shownStage;
        float tumourShare = shownStage >= 4 ? 0.12f + 0.25f * pressure : shownStage == 3 ? 0.1f * pressure : 0f;
        var blood = new Color(0.8f, 0.2f, 0.16f);
        var white = new Color(0.95f, 0.92f, 0.88f);

        for (int i = 0; i < FlowCells; i++)
        {
            float hash = Mathf.Repeat(i * 0.618034f, 1f);
            float distance = 3f + 1.6f * Mathf.Repeat(i * 0.377f + 0.1f, 1f);
            float height = -1.2f + 3.2f * Mathf.Repeat(i * 0.7548f, 1f);
            float angle = i * 2.39996f + now * speed * (3.5f / distance);
            Vector3 position = Around(angle, distance, height + 0.05f * Mathf.Sin(now * 2f + i));

            if (hash < tumourShare)
            {
                float radius = 0.09f * (1f + 0.1f * Mathf.Sin(now * 3f + i));
                Color color = tumour;
                color.a = 1f;
                Add(membranes, position, radius, color);
                Add(cores, position, radius * 0.55f, tumourCore);
            }
            else if (hash > 0.94f)
            {
                Color color = white;
                color.a = 0.85f;
                Add(membranes, position, 0.075f, color);   // een witte bloedcel
            }
            else
            {
                // rode bloedcel: een plat schijfje
                float size = 0.06f + 0.015f * hash;
                Color color = blood * (0.75f + 0.25f * hash);
                color.a = 0.95f;
                AddScaled(membranes, position, new Vector3(size, size * 0.4f, size), color);
            }
        }
    }

    // Membrane: de speler staat binnenin één cel. De wand ademt, krijgt bulten en de kern boven je zwelt.
    void DrawMembrane(float now, float pressure)
    {
        float sick = Sickness(pressure, 0.7f, 0.5f);
        const float Radius = 4.2f;

        for (int i = 0; i < DomePoints; i++)
        {
            float y = 0.95f - 1.4f * (i + 0.5f) / DomePoints;   // van bijna recht boven tot iets onder de voeten
            float ring = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            float angle = i * 2.39996f;
            var dir = new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring);

            float bump = Mathf.PerlinNoise(dir.x * 2.2f + 10f, dir.z * 2.2f + dir.y * 1.7f + now * 0.05f);
            bump = Mathf.SmoothStep(0f, 1f, (bump - 0.45f) * 2.5f) * sick;
            float breathe = 1f + 0.03f * Mathf.Sin(now * 0.8f + dir.y * 4f);
            Vector3 position = origin + dir * (Radius * breathe + bump * 1.1f);

            Color color = Color.Lerp(healthy, tumour, Mathf.Clamp01(bump * 1.5f)) * 0.75f;
            Add(cores, position, 0.05f + 0.04f * bump, color);
        }

        // de kern: bij kankercellen groot en onrustig
        Vector3 nucleus = origin + Vector3.up * 2.8f;
        float size = (0.45f + 0.3f * sick) * (1f + 0.04f * Mathf.Sin(now * 1.1f));
        Color shell = Color.Lerp(healthyCore, tumourCore, sick);
        shell.a = 0.6f;
        Add(membranes, nucleus, size, shell);
        for (int i = 0; i < Chromatin; i++)
        {
            float a = i * 2.39996f + now * (0.2f + 0.6f * sick);
            float h = Mathf.Sin(i * 1.7f + now * 0.3f);
            Vector3 position = nucleus + new Vector3(Mathf.Cos(a), h * 0.6f, Mathf.Sin(a)) * size * 0.55f;
            Add(cores, position, 0.03f + 0.02f * sick, Color.Lerp(firstCell, tumour, sick));
        }
    }

    void Add(Batch batch, Vector3 position, float radius, Color color)
        => AddTRS(batch, position, Quaternion.identity, Vector3.one * radius, color);

    void AddScaled(Batch batch, Vector3 position, Vector3 scale, Color color)
        => AddTRS(batch, position, Quaternion.identity, scale, color);

    void AddTRS(Batch batch, Vector3 position, Quaternion rotation, Vector3 scale, Color color)
    {
        batch.matrices[batch.count] = Matrix4x4.TRS(position, rotation, scale);
        Vector4 linear = color.linear;
        linear.w = color.a;
        batch.colors[batch.count] = linear;
        if (++batch.count == MaxInstances) Flush(batch);
    }

    void Flush(Batch batch)
    {
        if (batch.count == 0) return;
        block.SetVectorArray(ColorId, batch.colors);
        Graphics.DrawMeshInstanced(batch.mesh, 0, batch.material, batch.matrices, batch.count, block,
            UnityEngine.Rendering.ShadowCastingMode.Off, false);
        batch.count = 0;
    }

    // Bol met straal 1 uit een onderverdeelde icosaëder (2 keer = 320 driehoeken)
    static Mesh Icosphere(int subdivisions)
    {
        float p = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var vertices = new List<Vector3>
        {
            new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
            new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
            new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1)
        };
        for (int i = 0; i < vertices.Count; i++) vertices[i] = vertices[i].normalized;

        var triangles = new List<int>
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };

        for (int s = 0; s < subdivisions; s++)
        {
            var next = new List<int>(triangles.Count * 4);
            for (int f = 0; f < triangles.Count; f += 3)
            {
                int a = triangles[f], b = triangles[f + 1], c = triangles[f + 2];
                int ab = Middle(vertices, a, b), bc = Middle(vertices, b, c), ca = Middle(vertices, c, a);
                next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            triangles = next;
        }

        var mesh = new Mesh { name = "ColonMomentCell" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(vertices);
        mesh.SetTriangles(triangles, 0);
        return mesh;
    }

    static int Middle(List<Vector3> vertices, int a, int b)
    {
        vertices.Add(((vertices[a] + vertices[b]) * 0.5f).normalized);
        return vertices.Count - 1;
    }

    void OnDisable()
    {
        if (phase == Phase.Inside) Leave();
        if (darkQuad != null) darkQuad.SetActive(false);
        phase = Phase.Off;
        dark = 0f;
    }

    void OnDestroy()
    {
        moveAction?.Dispose();
        if (story != null)
        {
            story.onStoryStarted.RemoveListener(OnStoryStarted);
            story.onStoryFinished.RemoveListener(OnStoryFinished);
            story.holdQuestion = null;
        }
        if (darkQuad != null) Destroy(darkQuad);
        if (darkMaterial != null) Destroy(darkMaterial);
        if (cellMaterial != null) Destroy(cellMaterial);
        if (coreMaterial != null) Destroy(coreMaterial);
        if (cellMesh != null) Destroy(cellMesh);
        if (coreMesh != null) Destroy(coreMesh);
    }
}
