using System.Collections;
using System.Collections.Generic;
using Oncologie.Dialogue;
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
    [Tooltip("Een verteller zegt waar je bent en leest de uitleg bij elk kijkpunt voor (ondertitel + stem)")]
    public bool narrate = true;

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
    public Color stroma = new Color(0.78f, 0.42f, 0.6f);
    [Tooltip("Bleke slijmbekercellen in een gezonde crypte")]
    public Color mucin = new Color(0.95f, 0.9f, 0.98f);
    [Tooltip("Zieke (ontspoorde) cellen in de wand: donkerrood, zoals de tumor elders in het moment")]
    public Color dysplastic = new Color(0.6f, 0.05f, 0.07f);
    [Tooltip("Kernen van zieke cellen: bijna zwart")]
    public Color dysplasticNucleus = new Color(0.07f, 0.01f, 0.02f);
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

    [Header("Cryptenwand (wereld Tissue)")]
    [Tooltip("Afstand (m) tussen twee crypten op de wand")]
    public float cryptSpacing = 1.2f;
    [Tooltip("Straal (m) van een crypt-opening")]
    public float cryptRadius = 0.36f;
    [Tooltip("Hoe diep (m) een crypte de wand in loopt")]
    public float cryptDepth = 0.9f;
    [Tooltip("Van welke hoogte tot welke hoogte (graden) de koepel loopt")]
    public Vector2 wallElevation = new Vector2(-38f, 62f);
    [Tooltip("Kleur van de binnenkant van een crypte (wordt dieper donkerder)")]
    public Color cryptWall = new Color(0.5f, 0.2f, 0.42f);
    [Tooltip("Slijm dat uit gezonde crypten komt")]
    public Color mucus = new Color(0.88f, 0.9f, 1f, 0.45f);

    const int MaxGenerations = 7;
    const int MaxInstances = 1023;   // maximum van DrawMeshInstanced; een volle reeks wordt meteen getekend
    const int WallSegments = 14, TubeRings = 5, CellRings = 2, CellsPerRing = 7, EpitheliumNuclei = 8;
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
    bool StillExploring() => enabled && stage > 0
        && (phase != Phase.Inside || (found < PointCount && time < maxExploreSeconds) || narrator != null);

    // ---------- verteller (zoals in de keuken: ondertitel + Vlaamse stem uit Resources/Voices) ----------
    // Elke vaste zin die aan Narrate meegegeven wordt en elke uitleg bij een kijkpunt krijgt automatisch een stem via
    // Tools/generate_voices.py (sleutel = MD5 van "Verteller|tekst", zie VoiceLibrary).
    readonly Queue<string> narration = new Queue<string>();
    Coroutine narrator;

    void Narrate(string text)
    {
        if (!narrate || string.IsNullOrEmpty(text)) return;
        narration.Enqueue(text.Trim());
        if (narrator == null) narrator = StartCoroutine(NarrateQueue());
    }

    // Zinnen netjes na elkaar, nooit door elkaar heen
    IEnumerator NarrateQueue()
    {
        while (narration.Count > 0)
        {
            string text = narration.Dequeue();
            float seconds = 1.5f + text.Length * 0.055f;   // leestijd als er (nog) geen stem is
            var dm = DialogueManager.Instance;
            if (dm != null)
                dm.PlaySingleLine(new DialogueLine("Verteller", DialogueManager.NarratorColor, text, seconds - 0.4f) { pauseAfter = 0.2f });
            yield return new WaitForSeconds(Mathf.Max(seconds, VoiceLibrary.Length("Verteller", text) + 0.6f));
        }
        narrator = null;
    }

    void StopNarration()
    {
        narration.Clear();
        if (narrator != null) { StopCoroutine(narrator); narrator = null; }
        if (DialogueManager.Instance != null) DialogueManager.Instance.StopCurrent();
    }

    // De uitleg bij een kijkpunt staat op twee regels; voorlezen als één zin
    static string Spoken(string text) => string.IsNullOrEmpty(text) ? "" : text.Replace("\n", " ").Trim();

    bool worldIntroDone;   // de uitleg over de wereld alleen bij de eerste poliep

    // Bij het binnengaan: de eerste keer zeggen waar je bent, daarna per stadium iets anders
    void NarrateWorld()
    {
        if (!worldIntroDone)
        {
            worldIntroDone = true;
            switch (worldStyle)
            {
                case WorldStyle.Cosmos: Narrate("Zo klein zijn cellen: hier lijkt elke cel een ster."); break;
                case WorldStyle.Bloodstream: Narrate("Je staat nu in het bloed dat langs de darm stroomt."); break;
                case WorldStyle.Membrane: Narrate("Je staat nu binnenin één cel van de darmwand."); break;
                default: Narrate("We zoomen in op de darmwand, duizenden keren vergroot. Elk putje is een crypte vol cellen."); break;
            }
        }
        switch (shownStage)
        {
            case 1: Narrate("Kijk rond. Er zijn vier dingen te ontdekken."); break;
            case 2: Narrate("Een volgende poliep, een stuk groter dan de vorige. Kijk wat er veranderd is."); break;
            case 3: Narrate("Deze poliep is gevaarlijker geworden. Kijk goed rond."); break;
            default: Narrate("Dit is geen poliep meer, maar een tumor. Kijk wat hij met de darm doet."); break;
        }
    }

    // Als alles ontdekt is: per stadium een andere afsluiter
    void NarrateDone()
    {
        switch (shownStage)
        {
            case 1: Narrate("Je hebt alles ontdekt. Tijd voor een vraag."); break;
            case 2: Narrate("Goed gezien. De dokter heeft een vraag voor je."); break;
            case 3: Narrate("Dat was alles hier. Wat denk jij?"); break;
            default: Narrate("Je hebt alles gezien. Nog één vraag."); break;
        }
    }

    // Extra uitleg die de verteller na de tekst van een kijkpunt geeft (niet op het scherm).
    // Volgorde per stadium zoals de kijkpunten: vooraan (poliep), rechts (cellen), achter, links.
    // Inhoud nog te laten nalezen door de studenten geneeskunde/verpleegkunde, net als de vragen.
    static readonly string[][] DefaultExtras =
    {
        new[]
        {
            "De meeste poliepen blijven onschuldig. Maar sommige groeien in tien jaar of langer uit tot kanker.",
            "Bij elke deling kan er een klein foutje bijkomen. Zo ontspoort een cel stap voor stap.",
            "Daarom is wachten op klachten geen goed idee. Bij dikkedarmkanker merk je in het begin vaak niets.",
            "Een gezonde cel heeft een rem. Bij een poliep begint die rem te haperen."
        },
        new[]
        {
            "Hoe groter een poliep, hoe groter de kans dat er kwaadaardige cellen in ontstaan.",
            "Roken, veel rood vlees en weinig bewegen maken de kans op darmkanker groter.",
            "Dat bloed zit verstopt in de stoelgang. Daarom kun je het niet zelf zien.",
            "In Vlaanderen krijg je tussen vijftig en vierenzeventig jaar om de twee jaar gratis zo'n test thuisgestuurd."
        },
        new[]
        {
            "Toch is het nog niet te laat. Vindt de arts de poliep nu, dan kan hij hem meestal meteen weghalen.",
            "Kankercellen luisteren niet meer naar het signaal om te stoppen met delen.",
            "Een coloscopie is een onderzoek met een dunne camera. Vaak krijg je een roesje en voel je er weinig van.",
            "Het weggenomen weefsel wordt onder de microscoop bekeken. Zo weet de arts zeker wat het was."
        },
        new[]
        {
            "Hoe vroeger kanker ontdekt wordt, hoe groter de kans op genezing.",
            "Een tumor maakt zelfs eigen bloedvaten aan, zodat hij kan blijven groeien.",
            "Groeit de tumor door de darmwand, dan wordt de behandeling zwaarder: meestal een operatie, soms ook chemotherapie.",
            "Dikkedarmkanker zaait het vaakst uit naar de lever en de longen."
        }
    };

    string Extra(int point)
    {
        int s = Mathf.Clamp(shownStage - 1, 0, DefaultExtras.Length - 1);
        return point >= 0 && point < DefaultExtras[s].Length ? DefaultExtras[s][point] : "";
    }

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
        Shader wallShader = Resources.Load<Shader>("ColonWall");
        if (story == null || cam == null || cellShader == null || coreShader == null || darkShader == null || wallShader == null)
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
        CreateWall(wallShader);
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

        // de omlijning van de volgende poliep tekent door alles heen: niet tonen zolang het moment bezig is
        PolypStation.HideOutlines = phase != Phase.Off;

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
        NarrateWorld();

        // de cryptenwand hangt af van het stadium: opbouwen nu het beeld nog zwart is
        if (worldStyle == WorldStyle.Tissue)
        {
            BuildWall();
            wallObject.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(forwardDir, Vector3.up));
            wallObject.SetActive(true);
        }
    }

    void Leave()
    {
        StopNarration();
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
        if (wallObject != null) wallObject.SetActive(false);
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
            // eerst de tekst op het kijkpunt, dan iets extra dat alleen de verteller vertelt
            Narrate(Spoken(p.body.text));
            Narrate(Extra(System.Array.IndexOf(points, p)));
            if (found == PointCount) NarrateDone();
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
            default: DrawMucus(now); DrawFreeCells(now); DrawSpecks(now); break;   // de wand zelf is een vaste mesh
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

    // ---------- cryptenwand: een vaste koepel rondom de speler ----------
    // Darmslijmvlies zoals onder de microscoop, maar in 3D: crypten zijn buisjes die de wand in lopen, bekleed met
    // slijmbekercellen (kern aan de buitenkant), met een kransje epitheelkernen rond elke opening.
    // Hoger stadium en dicht bij de tumor (rechts): de crypten ontsporen (dysplasie).
    // Eén mesh en één draw call; opgebouwd bij het binnengaan, terwijl het beeld zwart is.
    readonly List<Vector3> wallVertices = new List<Vector3>();
    readonly List<Vector3> wallNormals = new List<Vector3>();
    readonly List<Color> wallColors = new List<Color>();
    readonly List<int> wallTriangles = new List<int>();
    readonly List<Vector3> cryptDirs = new List<Vector3>();
    readonly List<Vector3> mucusMouths = new List<Vector3>();   // wereldruimte
    readonly List<Vector3> mucusOut = new List<Vector3>();
    GameObject wallObject;
    Mesh wallMesh;
    Material wallMaterial;

    static readonly Vector3[] IcoVerts = BuildIcoVerts();
    static readonly int[] IcoTris =
    {
        0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
        3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
    };
    static readonly Vector3[] OctaVerts = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
    static readonly int[] OctaTris = { 0,2,4, 2,1,4, 1,3,4, 3,0,4, 2,0,5, 1,2,5, 3,1,5, 0,3,5 };

    static Vector3[] BuildIcoVerts()
    {
        float p = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var v = new[]
        {
            new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
            new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
            new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1)
        };
        for (int i = 0; i < v.Length; i++) v[i] = v[i].normalized;
        return v;
    }

    static float Hash01(int n)
    {
        float v = Mathf.Sin(n * 12.9898f) * 43758.5453f;
        return v - Mathf.Floor(v);
    }

    void CreateWall(Shader shader)
    {
        wallMaterial = new Material(shader);
        wallMesh = new Mesh { name = "Cryptenwand", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        wallObject = new GameObject("Cryptenwand");
        wallObject.AddComponent<MeshFilter>().sharedMesh = wallMesh;
        var r = wallObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = wallMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        wallObject.SetActive(false);
    }

    void BuildWall()
    {
        wallVertices.Clear(); wallNormals.Clear(); wallColors.Clear(); wallTriangles.Clear();
        cryptDirs.Clear(); mucusMouths.Clear(); mucusOut.Clear();

        // crypten in rijen op gelijke hoogte, per rij zoveel als er passen (lokaal: +z = vooruit, +x = rechts)
        float step = cryptSpacing / TissueRadius;
        float bottom = wallElevation.x * Mathf.Deg2Rad, top = wallElevation.y * Mathf.Deg2Rad;
        int rows = Mathf.Max(1, Mathf.RoundToInt((top - bottom) / (step * 0.866f)));
        for (int row = 0; row <= rows; row++)
        {
            float elevation = Mathf.Lerp(bottom, top, row / (float)rows);
            int count = Mathf.Max(3, Mathf.RoundToInt(2f * Mathf.PI * Mathf.Cos(elevation) / step));
            for (int c = 0; c < count; c++)
            {
                float azimuth = (c + 0.5f * (row & 1) + (Hash01(row * 131 + c) - 0.5f) * 0.2f) / count * Mathf.PI * 2f;
                float e = elevation + (Hash01(row * 71 + c * 13) - 0.5f) * step * 0.15f;
                cryptDirs.Add(new Vector3(Mathf.Sin(azimuth) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(azimuth) * Mathf.Cos(e)));
            }
        }

        Quaternion toWorld = Quaternion.LookRotation(forwardDir, Vector3.up);
        float stageSick = (shownStage - 1) / 3f;
        for (int i = 0; i < cryptDirs.Count; i++) AddCrypt(i, stageSick, toWorld);

        wallMesh.Clear();
        wallMesh.SetVertices(wallVertices);
        wallMesh.SetNormals(wallNormals);
        wallMesh.SetColors(wallColors);
        wallMesh.SetTriangles(wallTriangles, 0);
        wallMesh.RecalculateBounds();
    }

    // Een punt op de bobbelige koepel (doorlopende golving, zodat aangrenzende tegels precies aansluiten)
    static Vector3 Surface(Vector3 p)
    {
        Vector3 q = p.normalized;
        float bump = 0.05f * Mathf.Sin(q.x * 6.1f + q.y * 3.7f) * Mathf.Sin(q.z * 5.3f - q.y * 4.1f)
                   + 0.015f * Mathf.Sin(q.x * 17f + q.z * 13f);
        return q * (TissueRadius + bump);
    }

    // Kleur van het slijmvlies op deze plek: vloeiend wisselend, zodat tegels naadloos in elkaar overlopen
    Color TissueColor(Vector3 p)
    {
        Vector3 q = p.normalized;
        float v = 0.9f + 0.1f * Mathf.Sin(q.x * 4.3f + q.z * 3.1f) * Mathf.Sin(q.y * 5.7f - q.x * 2.2f);
        return stroma * v;
    }

    void AddCrypt(int i, float stageSick, Quaternion toWorld)
    {
        const float R = TissueRadius;
        Vector3 d = cryptDirs[i];
        Vector3 t1 = Vector3.Cross(Vector3.up, d);
        t1 = t1.sqrMagnitude > 1e-4f ? t1.normalized : Vector3.right;
        Vector3 t2 = Vector3.Cross(d, t1);
        float hash = Hash01(i * 7 + 3);

        // de tumor zit rechts, bij de delende cellen: daar en bij hogere stadia ontsporen de crypten
        float near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.95f, d.x));
        float dys = Mathf.Clamp01(stageSick * (0.3f + 0.7f * hash) * 0.8f + near * (0.1f + stageSick));
        float r = cryptRadius * (1f + 0.15f * (hash - 0.5f)) * (1f - 0.2f * dys);
        Color lip = Color.Lerp(stroma, Color.white, 0.18f);

        // 1. slijmvlies: van de (iets opgekrulde) rand van de opening tot halfweg elke buur
        int start = wallVertices.Count;
        for (int s = 0; s < WallSegments; s++)
        {
            float a = s / (float)WallSegments * Mathf.PI * 2f;
            Vector3 w = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
            float outer = cryptSpacing;
            for (int j = 0; j < cryptDirs.Count; j++)
            {
                if (j == i) continue;
                float cos = Vector3.Dot(d, cryptDirs[j]);
                if (cos < 0.9f) continue;
                Vector3 u = (cryptDirs[j] - d * cos).normalized;
                float along = Vector3.Dot(w, u);
                if (along > 0.05f) outer = Mathf.Min(outer, Mathf.Acos(Mathf.Min(1f, cos)) * R * 0.5f / along);
            }
            // flinke overlap: geen kieren tussen de tegels; ze hebben dezelfde golving en kleur, dus de overlap valt niet op
            outer = Mathf.Max(outer * 1.25f, r * 1.5f);

            Vector3 rim = Surface(d * R + w * r);
            AddWallVertex(rim - rim.normalized * 0.035f, -rim.normalized, lip);
            Vector3 middle = Surface(d * R + w * r * 1.4f);
            AddWallVertex(middle, -middle.normalized, TissueColor(middle));
            Vector3 edge = Surface(d * R + w * outer);
            AddWallVertex(edge, -edge.normalized, TissueColor(edge));
        }
        for (int s = 0; s < WallSegments; s++)
        {
            int a = start + s * 3, b = start + (s + 1) % WallSegments * 3;
            AddQuad(a, b, b + 1, a + 1);
            AddQuad(a + 1, b + 1, b + 2, a + 2);
        }

        // 2. het buisje: van de opening de wand in, taps, dieper donkerder, met een ronde bodem
        Color deep = cryptWall * 0.06f;
        int tube = wallVertices.Count;
        for (int k = 0; k <= TubeRings; k++)
        {
            float t = k / (float)TubeRings;
            Vector3 centre = d * (R - 0.035f + t * cryptDepth);
            float radius = r * (1f - 0.18f * t);
            // zieke crypten: de binnenwand kleurt roodzwart
            Color color = Color.Lerp(Color.Lerp(cryptWall, dysplastic * 0.35f, dys * 0.8f), deep, Mathf.Pow(t, 0.8f));
            for (int s = 0; s < WallSegments; s++)
            {
                float a = s / (float)WallSegments * Mathf.PI * 2f;
                Vector3 w = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
                AddWallVertex(centre + w * radius, -w, color);
            }
        }
        for (int k = 0; k < TubeRings; k++)
            for (int s = 0; s < WallSegments; s++)
            {
                int a = tube + k * WallSegments + s, b = tube + k * WallSegments + (s + 1) % WallSegments;
                AddQuad(a, b, b + WallSegments, a + WallSegments);
            }
        int tip = wallVertices.Count;
        AddWallVertex(d * (R - 0.035f + cryptDepth + r * 0.3f), -d, deep);
        int last = tube + TubeRings * WallSegments;
        for (int s = 0; s < WallSegments; s++)
        {
            wallTriangles.Add(last + s); wallTriangles.Add(last + (s + 1) % WallSegments); wallTriangles.Add(tip);
        }

        // 3. slijmbekercellen in de bovenste ringen van het buisje (dieper zie je ze toch niet), kern aan de wandkant
        for (int k = 0; k < CellRings; k++)
        {
            float t = (k + 0.5f) / CellRings * 0.55f;
            Vector3 centre = d * (R + t * cryptDepth);
            float radius = r * (1f - 0.18f * t);
            float shade = 1f - 0.6f * t;
            for (int c = 0; c < CellsPerRing; c++)
            {
                float a = (c + 0.5f * (k & 1)) / CellsPerRing * Mathf.PI * 2f + hash * 6.28f + dys * 0.4f * Mathf.Sin(c * 2.3f + k);
                Vector3 w = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
                Vector3 tangent = Vector3.Cross(d, w);
                float width = 2f * Mathf.PI * radius / CellsPerRing * 0.46f * (1f - 0.25f * dys);
                bool sick = Hash01(i * 31 + k * 7 + c) < dys;
                AddShape(IcoVerts, IcoTris, centre + w * radius * (0.68f - 0.12f * dys),
                    w * radius * (0.26f + 0.16f * dys), d * 0.09f, tangent * width,
                    (sick ? dysplastic : mucin) * shade);

                // kernen: bij dysplasie groot en dubbel gestapeld
                float grow = 1f + 1.2f * dys;
                Color core = Color.Lerp(nucleus, dysplasticNucleus, dys) * shade;
                Vector3 basal = centre + w * radius * 0.94f;
                AddShape(OctaVerts, OctaTris, basal, w * 0.03f * grow, d * 0.04f * grow, tangent * 0.035f * grow, core);
                if (dys > 0.45f)
                    AddShape(OctaVerts, OctaTris, centre + w * radius * 0.76f, w * 0.028f * grow, d * 0.036f * grow, tangent * 0.032f * grow, core);
            }
        }

        // 4. kransje epitheelkernen rond de opening en af en toe een ontstekingscel
        for (int n = 0; n < EpitheliumNuclei; n++)
        {
            float a = (n + hash) / EpitheliumNuclei * Mathf.PI * 2f;
            Vector3 w = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
            Vector3 p = Surface(d * R + w * r * 1.25f);
            Vector3 n0 = -p.normalized;
            AddShape(OctaVerts, OctaTris, p + n0 * 0.012f, w * 0.02f, n0 * 0.012f, Vector3.Cross(d, w) * 0.03f, nucleus);
        }
        if (Hash01(i * 11 + 4) < 0.5f + 0.5f * stageSick)
        {
            float a = Hash01(i * 3 + 9) * Mathf.PI * 2f;
            Vector3 p = Surface(d * R + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * r * 1.8f);
            AddShape(OctaVerts, OctaTris, p - p.normalized * 0.015f, t1 * 0.025f, d * 0.02f, t2 * 0.025f, lymphocyte);
        }

        // 5. gezonde crypten maken slijm
        if (dys < 0.25f && Hash01(i * 13 + 5) < 0.35f)
        {
            mucusMouths.Add(origin + toWorld * (d * (R - 0.05f)));
            mucusOut.Add(toWorld * -d);
        }
    }

    void AddWallVertex(Vector3 position, Vector3 normal, Color color)
    {
        wallVertices.Add(position);
        wallNormals.Add(normal);
        wallColors.Add(color.linear);
    }

    void AddQuad(int a, int b, int c, int d)
    {
        wallTriangles.Add(a); wallTriangles.Add(b); wallTriangles.Add(c);
        wallTriangles.Add(a); wallTriangles.Add(c); wallTriangles.Add(d);
    }

    // Een vervormde vorm (icosaëder of octaëder) met drie assen; de normalen volgen de vorm
    void AddShape(Vector3[] verts, int[] tris, Vector3 centre, Vector3 a0, Vector3 a1, Vector3 a2, Color color)
    {
        int start = wallVertices.Count;
        Vector3 n0 = a0.normalized, n1 = a1.normalized, n2 = a2.normalized;
        foreach (var v in verts)
            AddWallVertex(centre + a0 * v.x + a1 * v.y + a2 * v.z, (n0 * v.x + n1 * v.y + n2 * v.z).normalized, color);
        foreach (int t in tris) wallTriangles.Add(start + t);
    }

    // Slijmdruppels die traag uit gezonde crypten naar de speler toe drijven
    void DrawMucus(float now)
    {
        for (int i = 0; i < mucusMouths.Count; i++)
        {
            float k = Mathf.Repeat(now * 0.12f + Hash01(i * 17 + 1), 1f);
            float size = 0.06f * Mathf.Sin(k * Mathf.PI) * (0.7f + 0.6f * Hash01(i * 5 + 2));
            if (size < 0.005f) continue;
            Vector3 position = mucusMouths[i] + mucusOut[i] * (0.05f + 0.5f * k) + Vector3.up * (0.04f * Mathf.Sin(now + i));
            Add(goblets, position, size, mucus);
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
        PolypStation.HideOutlines = false;
        if (phase == Phase.Inside) Leave();
        if (darkQuad != null) darkQuad.SetActive(false);
        phase = Phase.Off;
        dark = 0f;
    }

    void OnDestroy()
    {
        PolypStation.HideOutlines = false;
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
        if (wallObject != null) Destroy(wallObject);
        if (wallMesh != null) Destroy(wallMesh);
        if (wallMaterial != null) Destroy(wallMaterial);
    }
}
