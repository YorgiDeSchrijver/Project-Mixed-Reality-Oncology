using System.Collections.Generic;
using System.IO;
using System.Linq;
using Oncologie.Core;
using Oncologie.IRL;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Oncologie.IRL.MeshFactory;
using Highlighter = Oncologie.IRL.Highlighter;

/// <summary>
/// Bouwt de volledige IRL-keuken in IRL_Kitchen.unity met eigen low-poly meshes en de keuken-texturen/atlassen
/// uit Assets/Models/Kitchen. Opnieuw uitvoeren mag altijd: de vorige versie wordt eerst verwijderd.
/// Menu: Oncologie → Bouw IRL-keuken
/// </summary>
public static class IRLKitchenBuilder
{
    private const string GenDir = "Assets/Models/Kitchen/Generated";
    private const string MeshPath = GenDir + "/IRLKitchenMeshes.asset";
    private const string MatDir = "Assets/Models/Materials";
    private const string TexDir = "Assets/Models/Kitchen/Textures";
    private const string ResDir = "Assets/Resources/IRL";
    private const string RootName = "IRL_Kitchen_Set";

    // Binnenmaten van de open leefkeuken (m), zie docs/open_plan_sketch.svg: links de keuken, midden de eethoek,
    // rechts achter de grens (zitbank + hekje + zetel) de woonkamer. Achtermuur = +Z.
    private const float X0 = -4.5f, X1 = 4.0f, Z0 = -2.5f, Z1 = 2.5f, H = 2.6f, T = 0.12f;
    /// <summary>Grens tussen eethoek en woonkamer: de speler blijft links hiervan (onzichtbare muur).</summary>
    public const float BoundaryX = 1.6f;
    /// <summary>Koelkast tegen de linkermuur, voorkant naar +X (midden in z).</summary>
    private const float FridgeZ = -1.0f;
    /// <summary>Luc staat aan het hoofd van de tafel, met de rug naar de grens, en kijkt naar -X.</summary>
    private const float LucX = 1.1f;
    /// <summary>Middelpunt van de eettafel (vroeger (0.1, 0, -0.15)).</summary>
    private static readonly Vector3 TableC = new Vector3(-0.1f, 0f, 0f);
    /// <summary>Panoramische tuin-skybox: zo gedraaid dat je de tuin door het raam boven de spoelbak (+Z) ziet.</summary>
    private const float SkyRotation = 90f;

    private static Mesh _container;
    private static int _meshCount;
    private static readonly Dictionary<string, Material> M = new Dictionary<string, Material>();

    // ---- Atlas-uitsneden ----
    // T_KitchenAppliance
    private static readonly Rect A_HOB = Px(0, 0, 512, 512), A_OVEN = Px(512, 0, 1024, 512), A_WHITE = Px(0, 512, 256, 1024),
        A_MICRO = Px(512, 512, 1024, 768), A_BLACK = Px(520, 776, 760, 888);
    // T_KitchenSteel
    private static readonly Rect S_STEEL = Px(0, 0, 1024, 760), S_DRAIN = Px(384, 768, 512, 896), S_FILTER = Px(512, 768, 1024, 1024), S_DARK = Px(256, 768, 384, 896);
    // T_KitchenProps_Base_B
    private static readonly Rect P_TOWEL = Px(0, 0, 512, 512), P_CLOCK = Px(512, 0, 768, 256), P_PAINTING = Px(768, 0, 1024, 256),
        P_LEAF = Px(768, 256, 896, 512), P_MAT = Px(16, 512, 496, 760), P_POT = Px(896, 768, 1024, 896);
    // T_RoomTrim
    private static readonly Rect R_WHITE = Px(256, 512, 1024, 768), R_BLACK = Px(0, 256, 512, 512), R_BRUSHED = Px(512, 768, 1024, 1024);
    // T_Set_Birthday58_Atlas
    private static readonly Rect B_ENV = Px(0, 0, 768, 384), B_MARC = Px(768, 0, 1024, 384), B_REMINDER = Px(0, 384, 512, 576),
        B_CARD1 = Px(512, 384, 640, 576), B_CARD2 = Px(768, 384, 896, 576), B_GROCERY = Px(0, 576, 128, 768),
        B_FRITUUR = Px(128, 576, 256, 768), B_DRAWING = Px(256, 576, 384, 768), B_CAKE = Px(384, 576, 512, 768);
    private static Rect Sw(int x, int y) => Px(x + 10, y + 10, x + 54, y + 54, 1024, 0);
    private static Rect B_CREAM => Sw(512, 576);
    private static Rect B_RED => Sw(704, 576);
    private static Rect B_WHITE => Sw(768, 576);
    private static Rect B_YELLOW => Sw(640, 576);
    private static Rect B_BLUE => Sw(576, 640);
    private static Rect B_CORAL => Sw(832, 640);
    private static Rect B_TEAL => Sw(960, 640);
    private static Rect B_PINK => Sw(768, 768);
    private static Rect B_NAVYDOTS => Sw(896, 576);
    private static Rect B_GREEN => Sw(0, 960);
    private static Rect B_KRAFT => Sw(896, 832);
    private static Rect Letter(char c)
    {
        int i = "GELUKIVRJAD".IndexOf(c);
        return Px(i * 64, 768, i * 64 + 64, 896);
    }

    [MenuItem("Oncologie/Bouw IRL-keuken")]
    public static void Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "IRL_Kitchen")
        {
            EditorUtility.DisplayDialog("IRL-keuken", "Open eerst Assets/Scenes/IRL_Kitchen.unity.", "OK");
            return;
        }

        PrepareAssets();
        RemoveOld(scene);

        var root = new GameObject(RootName).transform;
        var room = Group("Room", root);
        var kitchen = Group("KitchenRun", root);
        var dining = Group("Dining", root);
        var decor = Group("Decor", root);
        var interact = Group("Interactables", root);
        var setBirthday = Group("Set_Birthday", root);
        var setGrey = Group("Set_Grey", root);
        var setFuture = Group("Set_Future", root);

        BuildRoom(room);
        BuildKitchenRun(kitchen);
        BuildDining(dining);
        var decorRefs = BuildDecor(decor);
        BuildBirthday(setBirthday, out var candles);
        BuildGrey(setGrey);
        BuildFuture(setFuture);
        var lights = BuildLights(root);
        var refs = BuildInteractables(interact, candles);
        var info = BuildInfoCard(root);

        setGrey.gameObject.SetActive(false);
        setFuture.gameObject.SetActive(false);

        WireScene(refs, decorRefs, candles, lights, setBirthday.gameObject, setGrey.gameObject, setFuture.gameObject, info);
        SetupEnvironment();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[IRLKitchenBuilder] Keuken gebouwd: {_meshCount} meshes, scene opgeslagen.");
    }

    // =====================================================================
    // ASSETS
    // =====================================================================

    private static void PrepareAssets()
    {
        Directory.CreateDirectory(GenDir);
        Directory.CreateDirectory(ResDir);
        AssetDatabase.Refresh();
        AssetDatabase.DeleteAsset(MeshPath);
        _container = null; _meshCount = 0;
        M.Clear();

        Lit("M_FloorTile", "FloorTile"); Lit("M_WallPlaster", "WallPlaster"); Lit("M_KitchenOak", "KitchenOak");
        Lit("M_Worktop", "Worktop"); Lit("M_KitchenAppliance", "KitchenAppliance"); Lit("M_KitchenSteel", "KitchenSteel");
        Lit("M_DiningOak", "DiningOak"); Lit("M_Rug", "Rug"); Lit("M_KitchenProps_Base_B", "KitchenProps_Base_B");
        Lit("M_Set_Birthday58_Atlas", "Set_Birthday58_Atlas");
        Lit("M_Ceiling", "Ceiling"); Lit("M_BacksplashTile", "BacksplashTile"); Lit("M_ChairFabric", "ChairFabric");
        Lit("M_RoomTrim", "RoomTrim");
        var shade = Lit("M_LampShade", "LightDiffuser"); shade.SetFloat("_Cull", 0f);

        var glass = LoadOrCreate("M_Glass", () =>
        {
            var g = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            g.SetColor("_BaseColor", new Color(0.85f, 0.93f, 1f, 0.12f));
            g.SetFloat("_Smoothness", 0.95f);
            MakeTransparent(g);
            return g;
        });
        M["M_Glass"] = glass;

        M["M_Flame"] = LoadOrCreate("M_Flame", () => UnlitMat(new Color(1f, 0.72f, 0.28f), false));
        M["M_Bulb"] = LoadOrCreate("M_Bulb", () => UnlitMat(new Color(1f, 0.93f, 0.8f), false));
        M["M_Highlight"] = LoadOrCreate("M_Highlight", () => { var h = UnlitMat(new Color(1f, 0.85f, 0.35f, 0.5f), true); h.SetFloat("_Cull", 0f); return h; });

        // Basis voor runtime-materialen (hologram, fade) → Resources zodat ze in een build zitten.
        if (AssetDatabase.LoadAssetAtPath<Material>(ResDir + "/M_UnlitTransparent.mat") == null)
            AssetDatabase.CreateAsset(UnlitMat(Color.white, true), ResDir + "/M_UnlitTransparent.mat");
        if (AssetDatabase.LoadAssetAtPath<Material>(ResDir + "/M_UnlitOpaque.mat") == null)
            AssetDatabase.CreateAsset(UnlitMat(Color.white, false), ResDir + "/M_UnlitOpaque.mat");

        M["Sky"] = LoadOrCreate("M_Sky_Garden", () =>
        {
            var s = new Material(Shader.Find("Skybox/Panoramic"));
            s.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_Backdrop_Birthday58.png"));
            s.SetFloat("_Mapping", 1f);
            s.SetFloat("_ImageType", 0f);
            s.SetFloat("_Exposure", 1.1f);
            s.SetFloat("_Rotation", 270f);
            return s;
        });
    }

    private static Material Lit(string name, string tex)
    {
        var m = LoadOrCreate(name, () =>
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var bc = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_{tex}_BaseColor.png");
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_{tex}_Normal.png");
            var ms = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/T_{tex}_MetallicSmoothness.png");
            if (bc != null) mat.SetTexture("_BaseMap", bc);
            if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); }
            if (ms != null) { mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Smoothness", 0.8f); }
            else mat.SetFloat("_Smoothness", 0.3f);
            return mat;
        });
        M[name] = m;
        return m;
    }

    private static Material LoadOrCreate(string name, System.Func<Material> create)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = create();
        m.name = name;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static Material UnlitMat(Color c, bool transparent)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", c);
        if (transparent) MakeTransparent(m);
        return m;
    }

    private static void MakeTransparent(Material m)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetShaderPassEnabled("DepthOnly", false);
        m.SetShaderPassEnabled("ShadowCaster", false);
    }

    // =====================================================================
    // OPRUIMEN
    // =====================================================================

    private static readonly string[] OldRoots =
    {
        RootName, "kitchen", "envelope", "lette_0", "Zone_Trash_Marker", "Rewind_System", "Transition_Fade_Canvas",
        "Kitchen_Ceiling_Light", "Kitchen_PlayerAnchor", "Player_Start", "Outro_Billboard", "TrashCan", "GiveZone", "TrashZone", "Zone_Keys_Marker"
    };

    private static readonly string[] OldComponents =
    {
        "ChoiceWindowManager", "ExperienceBootstrap", "CinematicTransitionDirector", "GreyscaleTransition",
        "ScreeningKitInteraction", "EnvelopeGiveInteraction", "ScreeningZoneVisualizer", "GazeTrigger",
        "ObjectGlowPulse", "InteractiveRewindClock", "PerspectiveSwitcher", "DevDesktopTester"
    };

    private static void RemoveOld(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (var r in scene.GetRootGameObjects())
            if (OldRoots.Contains(r.name)) Object.DestroyImmediate(r);

        foreach (var r in scene.GetRootGameObjects())
        {
            foreach (var t in r.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                foreach (var mb in t.GetComponents<MonoBehaviour>())
                    if (mb != null && OldComponents.Contains(mb.GetType().Name)) Object.DestroyImmediate(mb);
            }
        }
    }

    // =====================================================================
    // KAMER
    // =====================================================================

    private static void BuildRoom(Transform p)
    {
        var plaster = M["M_WallPlaster"]; var trim = M["M_RoomTrim"];
        float cz = (Z0 + Z1) * 0.5f, cx = (X0 + X1) * 0.5f, dz = Z1 - Z0, dx = X1 - X0;

        Box("Floor", p, new Vector3(cx, -0.05f, cz), new Vector3(dx + 2 * T, 0.1f, dz + 2 * T), M["M_FloorTile"], FaceUV.Tiled(1.8f));
        Box("Ceiling", p, new Vector3(cx, H + 0.05f, cz), new Vector3(dx + 2 * T, 0.1f, dz + 2 * T), M["M_Ceiling"], FaceUV.Tiled(2f));
        Box("Wall_Left", p, new Vector3(X0 - T / 2, H / 2, cz), new Vector3(T, H, dz), plaster, FaceUV.Tiled(2.4f));
        Box("Wall_Right", p, new Vector3(X1 + T / 2, H / 2, cz), new Vector3(T, H, dz), plaster, FaceUV.Tiled(2.4f));

        // Achtermuur: raam boven de spoelbak (x -3.6..-2.2, vanaf het werkblad)
        const float kwx0 = -3.6f, kwx1 = -2.2f, kwy0 = 0.95f, kwy1 = 2.15f;
        WallX("Wall_Back", p, Z1 + T / 2, (kwx0, kwx1, kwy0, kwy1));
        WindowZ("Window_Kitchen", p, kwx0, kwx1, kwy0, kwy1, Z1, -1f, false);

        // Voormuur: achterdeur (keuken) en tuinraam (woonkamer)
        const float dx0 = -2.8f, dx1 = -2.0f, dh = 2.1f, gwx0 = 2.3f, gwx1 = 3.6f, gwy0 = 0.6f, gwy1 = 2.15f;
        WallX("Wall_Front", p, Z0 - T / 2, (dx0, dx1, 0f, dh), (gwx0, gwx1, gwy0, gwy1));
        WindowZ("Window_Garden", p, gwx0, gwx1, gwy0, gwy1, Z0, 1f, true);

        var wf = FaceUV.Atlas(R_WHITE);
        Box("Door", p, new Vector3((dx0 + dx1) / 2, dh / 2, Z0 - 0.04f), new Vector3(dx1 - dx0 - 0.01f, dh - 0.01f, 0.04f), trim, wf);
        Box("Door_FrameA", p, new Vector3(dx0 - 0.03f, dh / 2, Z0 + 0.01f), new Vector3(0.06f, dh, 0.03f), trim, wf);
        Box("Door_FrameB", p, new Vector3(dx1 + 0.03f, dh / 2, Z0 + 0.01f), new Vector3(0.06f, dh, 0.03f), trim, wf);
        Box("Door_FrameTop", p, new Vector3((dx0 + dx1) / 2, dh + 0.03f, Z0 + 0.01f), new Vector3(dx1 - dx0 + 0.12f, 0.06f, 0.03f), trim, wf);
        Cyl("Door_Handle", p, new Vector3(dx1 - 0.1f, 1.02f, Z0 + 0.02f), 0.012f, 0.012f, 0.1f, M["M_KitchenSteel"], S_STEEL, S_STEEL, 10, new Vector3(90, 0, 0));

        // Plinten en plafondlijst (achter het keukenblok niet nodig)
        var bb = FaceUV.Atlas(R_WHITE);
        Box("Baseboard_FrontA", p, new Vector3((X0 + dx0) / 2, 0.04f, Z0 + 0.008f), new Vector3(dx0 - X0, 0.08f, 0.016f), trim, bb);
        Box("Baseboard_FrontB", p, new Vector3((dx1 + X1) / 2, 0.04f, Z0 + 0.008f), new Vector3(X1 - dx1, 0.08f, 0.016f), trim, bb);
        Box("Baseboard_Back", p, new Vector3((-1.2f + X1) / 2, 0.04f, Z1 - 0.008f), new Vector3(X1 + 1.2f, 0.08f, 0.016f), trim, bb);
        Box("Baseboard_Left", p, new Vector3(X0 + 0.008f, 0.04f, (Z0 + -1.77f) / 2), new Vector3(0.016f, 0.08f, -1.77f - Z0), trim, bb);
        Box("Baseboard_Right", p, new Vector3(X1 - 0.008f, 0.04f, cz), new Vector3(0.016f, 0.08f, dz), trim, bb);
        Box("Cornice_Front", p, new Vector3(cx, H - 0.03f, Z0 + 0.02f), new Vector3(dx, 0.06f, 0.04f), trim, bb);
        Box("Cornice_Back", p, new Vector3(cx, H - 0.03f, Z1 - 0.02f), new Vector3(dx, 0.06f, 0.04f), trim, bb);
        Box("Cornice_Left", p, new Vector3(X0 + 0.02f, H - 0.03f, cz), new Vector3(0.04f, 0.06f, dz), trim, bb);
        Box("Cornice_Right", p, new Vector3(X1 - 0.02f, H - 0.03f, cz), new Vector3(0.04f, 0.06f, dz), trim, bb);

        // De grens met de woonkamer: zitbank, hekje en zetel zijn props (KitchenPropsDresser) zonder colliders.
        // Deze onzichtbare muur houdt de speler (desktop én VR-locomotie) in keuken + eethoek.
        var wall = Obj("Grens_Woonkamer", p, new Vector3(BoundaryX - 0.05f, 0.5f, cz));
        var wc = wall.AddComponent<BoxCollider>();
        wc.size = new Vector3(0.1f, 1.0f, dz); // laag: een klik-straal naar de hond mag erover
    }

    /// <summary>Muur evenwijdig aan X op diepte <paramref name="z"/>, over de volle breedte, met rechthoekige openingen.</summary>
    private static void WallX(string n, Transform p, float z, params (float x0, float x1, float y0, float y1)[] holes)
    {
        var plaster = M["M_WallPlaster"];
        float a = X0 - T;
        int i = 0;
        foreach (var h in holes.OrderBy(o => o.x0))
        {
            if (h.x0 > a) Box($"{n}_{i++}", p, new Vector3((a + h.x0) / 2, H / 2, z), new Vector3(h.x0 - a, H, T), plaster, FaceUV.Tiled(2.4f));
            float w = h.x1 - h.x0, mx = (h.x0 + h.x1) / 2;
            if (h.y0 > 0f) Box($"{n}_{i++}", p, new Vector3(mx, h.y0 / 2, z), new Vector3(w, h.y0, T), plaster, FaceUV.Tiled(2.4f));
            Box($"{n}_{i++}", p, new Vector3(mx, (h.y1 + H) / 2, z), new Vector3(w, H - h.y1, T), plaster, FaceUV.Tiled(2.4f));
            a = h.x1;
        }
        Box($"{n}_{i}", p, new Vector3((a + X1 + T) / 2, H / 2, z), new Vector3(X1 + T - a, H, T), plaster, FaceUV.Tiled(2.4f));
    }

    /// <summary>Raamkader + glas in een muur evenwijdig aan X. <paramref name="inward"/>: richting van de kamer (+1 / -1 in z).</summary>
    private static void WindowZ(string n, Transform p, float x0, float x1, float y0, float y1, float zWall, float inward, bool sill)
    {
        var trim = M["M_RoomTrim"]; var wf = FaceUV.Atlas(R_WHITE);
        float mx = (x0 + x1) / 2, my = (y0 + y1) / 2, w = x1 - x0, zf = zWall - inward * 0.02f;
        if (sill) Box(n + "_Sill", p, new Vector3(mx, y0 - 0.02f, zWall + inward * 0.07f), new Vector3(w + 0.12f, 0.04f, 0.26f), trim, wf);
        Box(n + "_Top", p, new Vector3(mx, y1 - 0.03f, zf), new Vector3(w, 0.06f, 0.08f), trim, wf);
        Box(n + "_Bottom", p, new Vector3(mx, y0 + 0.03f, zf), new Vector3(w, 0.06f, 0.08f), trim, wf);
        Box(n + "_SideA", p, new Vector3(x0 + 0.03f, my, zf), new Vector3(0.06f, y1 - y0, 0.08f), trim, wf);
        Box(n + "_SideB", p, new Vector3(x1 - 0.03f, my, zf), new Vector3(0.06f, y1 - y0, 0.08f), trim, wf);
        Box(n + "_Mullion", p, new Vector3(mx, my, zf), new Vector3(0.05f, y1 - y0, 0.06f), trim, wf);
        Box(n + "_Transom", p, new Vector3(mx, y1 - 0.4f, zf), new Vector3(w, 0.05f, 0.06f), trim, wf);
        var glass = QuadObj(n + "_Glass", p, new Vector3(mx, my, zWall - inward * 0.03f), new Vector3(0, inward > 0 ? 180 : 0, 0), w, y1 - y0, M["M_Glass"], FaceUV.Tiled(1f));
        glass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // =====================================================================
    // KEUKEN: aanrecht onder het raam, kookplaat + koelkast langs de linkermuur, kookeiland
    // =====================================================================

    /// <summary>
    /// Een keukenblok wordt in een eigen assenstelsel ("frame") gebouwd: lokale x loopt langs de muur, de muur ligt op
    /// lokale z = 0 en de kamer op -z (fronten op z = -0.6). Zo dient dezelfde code voor de achtermuur en de linkermuur.
    /// </summary>
    private const float RunFront = -0.6f;

    private static Transform Frame(string n, Transform p, Vector3 pos, float yaw) => Obj(n, p, pos, new Vector3(0, yaw, 0)).transform;

    /// <summary>Frame tegen de achtermuur (lokaal = wereld, met z verschoven).</summary>
    private static Transform BackFrame(Transform p) => Frame("Frame_Achtermuur", p, new Vector3(0, 0, Z1), 0);
    /// <summary>Frame tegen de linkermuur: lokale x = wereld z, lokale -z = wereld +X.</summary>
    private static Transform LeftFrame(Transform p) => Frame("Frame_Linkermuur", p, new Vector3(X0, 0, 0), -90);
    /// <summary>Frame van de koelkast (linkermuur, rond FridgeZ): lokaal (0, y, -0.65) is het midden van de koelkastdeur.</summary>
    private static Transform FridgeFrame(Transform p) => Frame("Frame_Koelkast", p, new Vector3(X0, 0, FridgeZ), -90);

    private static void BuildKitchenRun(Transform p)
    {
        var oak = M["M_KitchenOak"]; var trim = M["M_RoomTrim"]; var steel = M["M_KitchenSteel"]; var app = M["M_KitchenAppliance"];

        void BaseRun(Transform f, string n, float a, float b)
        {
            float c = (a + b) / 2, w = b - a;
            Box(n + "_Carcass", f, new Vector3(c, 0.49f, -0.29f), new Vector3(w, 0.78f, 0.58f), trim, FaceUV.Atlas(R_WHITE));
            Box(n + "_Plinth", f, new Vector3(c, 0.05f, -0.27f), new Vector3(w, 0.1f, 0.54f), trim, FaceUV.Atlas(R_BLACK));
            Box(n + "_Worktop", f, new Vector3(c, 0.9f, -0.315f), new Vector3(w, 0.04f, 0.63f), M["M_Worktop"], FaceUV.Tiled(1.2f));
        }
        void Door(Transform f, string n, float x0, float x1, float y0, float y1, bool handleTop = true)
        {
            Box(n, f, new Vector3((x0 + x1) / 2, (y0 + y1) / 2, RunFront + 0.01f), new Vector3(x1 - x0 - 0.004f, y1 - y0 - 0.004f, 0.02f), oak, FaceUV.Tiled(0.9f));
            float hy = handleTop ? y1 - 0.06f : (y0 + y1) / 2;
            Box(n + "_Handle", f, new Vector3((x0 + x1) / 2, hy, RunFront - 0.012f), new Vector3(Mathf.Min(0.16f, (x1 - x0) * 0.5f), 0.012f, 0.02f), steel, FaceUV.Atlas(S_STEEL));
        }
        void Drawers(Transform f, string n, float x0, float x1)
        {
            Door(f, n + "_1", x0, x1, 0.62f, 0.87f, false);
            Door(f, n + "_2", x0, x1, 0.37f, 0.62f, false);
            Door(f, n + "_3", x0, x1, 0.11f, 0.37f, false);
        }
        void Upper(Transform f, string n, float x0, float x1, int doors)
        {
            Box(n + "_Carcass", f, new Vector3((x0 + x1) / 2, 1.825f, -0.17f), new Vector3(x1 - x0, 0.75f, 0.34f), trim, FaceUV.Atlas(R_WHITE));
            float w = (x1 - x0) / doors;
            for (int i = 0; i < doors; i++)
            {
                float a = x0 + i * w, b = a + w;
                Box($"{n}_Door{i}", f, new Vector3((a + b) / 2, 1.825f, -0.35f), new Vector3(w - 0.004f, 0.746f, 0.02f), oak, FaceUV.Tiled(0.9f));
                Box($"{n}_Handle{i}", f, new Vector3((a + b) / 2, 1.5f, -0.372f), new Vector3(0.14f, 0.012f, 0.02f), steel, FaceUV.Atlas(S_STEEL));
            }
        }

        // ---- Achtermuur (x -4.5..-1.2): spoelbak onder het raam, vaatwas ----
        var back = BackFrame(p);
        BaseRun(back, "Back", X0, -1.2f);
        Door(back, "Door_Corner", X0, -3.9f, 0.11f, 0.87f);
        Drawers(back, "Drawer_BackL", -3.9f, -3.5f);
        Door(back, "Door_Sink_L", -3.5f, -2.9f, 0.11f, 0.87f);
        Door(back, "Door_Sink_R", -2.9f, -2.3f, 0.11f, 0.87f);
        Door(back, "Door_Dishwasher", -2.3f, -1.7f, 0.11f, 0.87f);
        Drawers(back, "Drawer_BackR", -1.7f, -1.2f);
        Box("Sink_Rim", back, new Vector3(-2.9f, 0.926f, -0.32f), new Vector3(0.62f, 0.012f, 0.46f), steel, Faces(S_STEEL, S_STEEL, S_STEEL, S_STEEL, S_STEEL, S_STEEL));
        Box("Sink_Basin", back, new Vector3(-2.9f, 0.9335f, -0.32f), new Vector3(0.5f, 0.002f, 0.36f), steel, Faces(S_DARK, S_DARK, S_DRAIN, S_DARK, S_DARK, S_DARK));
        Cyl("Tap_Post", back, new Vector3(-2.9f, 0.932f, -0.1f), 0.016f, 0.014f, 0.32f, steel, S_STEEL, S_STEEL, 12);
        Box("Tap_Spout", back, new Vector3(-2.9f, 1.24f, -0.2f), new Vector3(0.022f, 0.022f, 0.22f), steel, FaceUV.Atlas(S_STEEL));
        Box("Backsplash_L", back, new Vector3((X0 - 3.6f) / 2, 1.185f, -0.006f), new Vector3(-3.6f - X0, 0.53f, 0.012f), M["M_BacksplashTile"], FaceUV.Tiled(0.6f));
        Box("Backsplash_R", back, new Vector3(-1.7f, 1.185f, -0.006f), new Vector3(1.0f, 0.53f, 0.012f), M["M_BacksplashTile"], FaceUV.Tiled(0.6f));
        Upper(back, "Upper_BackL", X0, -3.6f, 2);
        Upper(back, "Upper_BackR", -2.2f, -1.2f, 2);
        Box("Microwave", back, new Vector3(-1.95f, 1.07f, -0.23f), new Vector3(0.5f, 0.3f, 0.36f), app, Front(A_MICRO, A_BLACK));
        Box("CoffeeMachine", back, new Vector3(-1.38f, 1.08f, -0.18f), new Vector3(0.2f, 0.32f, 0.26f), app, FaceUV.Atlas(A_BLACK));
        // Koffiekan, theedoek, afwasrek, radio: Props_Neon (KitchenPropsDresser)

        // ---- Linkermuur (wereld z -0.6..1.9): oven + kookplaat + dampkap ----
        var left = LeftFrame(p);
        BaseRun(left, "Left", -0.6f, 1.87f);
        Door(left, "Door_LeftA", -0.6f, -0.15f, 0.11f, 0.87f);
        Drawers(left, "Drawer_Left", -0.15f, 0.35f);
        Door(left, "Drawer_Oven", 0.35f, 0.95f, 0.11f, 0.2f, false);
        Door(left, "Door_LeftB", 0.95f, 1.4f, 0.11f, 0.87f);
        Door(left, "Door_LeftC", 1.4f, 1.87f, 0.11f, 0.87f);
        Box("Oven", left, new Vector3(0.65f, 0.535f, RunFront + 0.01f), new Vector3(0.594f, 0.66f, 0.02f), app, Front(A_OVEN, A_BLACK));
        Box("Oven_Handle", left, new Vector3(0.65f, 0.78f, RunFront - 0.02f), new Vector3(0.46f, 0.015f, 0.02f), steel, FaceUV.Atlas(S_STEEL));
        Box("Hob", left, new Vector3(0.65f, 0.924f, -0.3f), new Vector3(0.58f, 0.008f, 0.5f), app, Faces(A_BLACK, A_BLACK, A_HOB, A_BLACK, A_BLACK, A_BLACK));
        Box("Hood_Canopy", left, new Vector3(0.65f, 1.62f, -0.25f), new Vector3(0.6f, 0.1f, 0.5f), steel, Faces(S_STEEL, S_STEEL, S_STEEL, S_FILTER, S_STEEL, S_STEEL));
        Box("Hood_Chimney", left, new Vector3(0.65f, 2.135f, -0.12f), new Vector3(0.3f, 0.93f, 0.24f), steel, FaceUV.Atlas(S_STEEL));
        Box("Backsplash_Left", left, new Vector3(0.635f, 1.185f, -0.006f), new Vector3(2.47f, 0.53f, 0.012f), M["M_BacksplashTile"], FaceUV.Tiled(0.6f));
        Upper(left, "Upper_LeftA", -0.6f, 0.35f, 2);
        Upper(left, "Upper_LeftB", 0.95f, 1.87f, 2);
        Cyl("Kettle", left, new Vector3(1.6f, 0.92f, -0.25f), 0.08f, 0.065f, 0.2f, steel, S_STEEL, S_STEEL, 18);

        // ---- Koelkast + hoge kast (linkermuur, z -1.77..-0.65) ----
        var fr = FridgeFrame(p);
        Box("Fridge", fr, new Vector3(0, 0.925f, -0.325f), new Vector3(0.7f, 1.85f, 0.65f), app, FaceUV.Atlas(A_WHITE));
        Box("Fridge_Split", fr, new Vector3(0, 1.22f, -0.6515f), new Vector3(0.69f, 0.006f, 0.004f), app, FaceUV.Atlas(A_BLACK));
        Box("Fridge_HandleTop", fr, new Vector3(-0.31f, 1.5f, -0.67f), new Vector3(0.02f, 0.4f, 0.03f), steel, FaceUV.Atlas(S_STEEL));
        Box("Fridge_HandleBottom", fr, new Vector3(-0.31f, 0.95f, -0.67f), new Vector3(0.02f, 0.3f, 0.03f), steel, FaceUV.Atlas(S_STEEL));
        Box("TallCabinet", fr, new Vector3(-0.56f, 1.1f, -0.31f), new Vector3(0.42f, 2.2f, 0.62f), oak, FaceUV.Tiled(0.9f));
        // Papieren op de koelkast (altijd)
        var atlas = M["M_Set_Birthday58_Atlas"];
        QuadObj("Fridge_GroceryList", fr, new Vector3(0.27f, 1.6f, -0.6525f), Vector3.zero, 0.1f, 0.15f, atlas, B_GROCERY);
        QuadObj("Fridge_Frituur", fr, new Vector3(-0.23f, 1.67f, -0.6525f), new Vector3(0, 0, 4), 0.1f, 0.15f, atlas, B_FRITUUR);
        Magnet(fr, new Vector3(0.27f, 1.66f, -0.66f), B_YELLOW);
        Magnet(fr, new Vector3(-0.23f, 1.73f, -0.66f), B_BLUE);

        // ---- Kookeiland (x -3.0..-1.9, z -0.4..1.0), barkrukken aan de eethoekkant (props) ----
        // Kast 2 cm smaller aan de kant van de fronten: de deurtjes/laden liggen er nu vóór i.p.v. in hetzelfde vlak
        // (anders flikkeren wit en eik door elkaar = "clipping")
        Box("Island_Carcass", p, new Vector3(-2.44f, 0.49f, 0.3f), new Vector3(1.04f, 0.78f, 1.36f), trim, FaceUV.Atlas(R_WHITE));
        Box("Island_Plinth", p, new Vector3(-2.45f, 0.05f, 0.3f), new Vector3(1.0f, 0.1f, 1.3f), trim, FaceUV.Atlas(R_BLACK));
        Box("Island_Worktop", p, new Vector3(-2.33f, 0.9f, 0.3f), new Vector3(1.34f, 0.04f, 1.44f), M["M_Worktop"], FaceUV.Tiled(1.2f));
        Box("Island_Panel", p, new Vector3(-1.91f, 0.49f, 0.3f), new Vector3(0.02f, 0.78f, 1.36f), oak, FaceUV.Tiled(0.9f));
        // Eiken zijpanelen aan beide uiteinden (afgewerkt eiland, geen kale witte kast)
        Box("Island_End_South", p, new Vector3(-2.44f, 0.49f, -0.39f), new Vector3(1.08f, 0.78f, 0.02f), oak, FaceUV.Tiled(0.9f));
        Box("Island_End_North", p, new Vector3(-2.44f, 0.49f, 0.99f), new Vector3(1.08f, 0.78f, 0.02f), oak, FaceUV.Tiled(0.9f));
        var island = Frame("Frame_Eiland", p, new Vector3(-2.38f, 0, 0.3f), 90); // fronten naar de kookplaat (-X)
        Door(island, "Door_IslandA", -0.68f, -0.23f, 0.11f, 0.87f);
        Drawers(island, "Drawer_Island", -0.23f, 0.23f);
        Door(island, "Door_IslandB", 0.23f, 0.68f, 0.11f, 0.87f);
    }

    // =====================================================================
    // EETHOEK
    // =====================================================================

    private static void BuildDining(Transform p)
    {
        var oak = M["M_DiningOak"];
        Vector3 c = TableC;
        Box("Table_Top", p, c + new Vector3(0, 0.74f, 0), new Vector3(1.6f, 0.04f, 0.9f), oak, FaceUV.Tiled(1.2f));
        foreach (var sx in new[] { -1, 1 })
            foreach (var sz in new[] { -1, 1 })
                Box("Table_Leg", p, c + new Vector3(sx * 0.72f, 0.36f, sz * 0.37f), new Vector3(0.07f, 0.72f, 0.07f), oak, FaceUV.Tiled(1.2f));
        Box("Table_ApronA", p, c + new Vector3(0, 0.68f, 0.37f), new Vector3(1.38f, 0.08f, 0.025f), oak, FaceUV.Tiled(1.2f));
        Box("Table_ApronB", p, c + new Vector3(0, 0.68f, -0.37f), new Vector3(1.38f, 0.08f, 0.025f), oak, FaceUV.Tiled(1.2f));

        // Vier stoelen, echt ingeschoven: zitting onder het tafelblad, rugleuning net tegen de tafelrand (geen
        // overlap met blad, schort of poten). Zo staan ze niet in de weg en reik je makkelijk over de tafel.
        // Een tikje anders gedraaid, zoals in een echte keuken. (De vijfde stoel aan het eiland-uiteinde is weg:
        // die stond klem tegen de barkrukken.)
        Chair(p, c + new Vector3(-0.41f, 0, -0.32f), 182f);
        Chair(p, c + new Vector3(0.42f, 0, -0.32f), 178.5f);
        Chair(p, c + new Vector3(-0.39f, 0, 0.32f), -1.5f);
        Chair(p, c + new Vector3(0.39f, 0, 0.33f), 2f);

        var rug = QuadObj("Rug", p, c + new Vector3(0, 0.004f, 0), new Vector3(90, 0, 0), 2.7f, 1.9f, M["M_Rug"], new Rect(0, 0, 1, 1));
        rug.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    private static GameObject Chair(Transform parent, Vector3 pos, float yaw)
    {
        var oak = M["M_DiningOak"]; var fabric = M["M_ChairFabric"];
        var root = Obj("Chair", parent, pos, new Vector3(0, yaw, 0)).transform;
        foreach (var sx in new[] { -1, 1 })
        {
            foreach (var sz in new[] { -1, 1 })
                Box("Leg", root, new Vector3(sx * 0.19f, 0.215f, sz * 0.18f), new Vector3(0.035f, 0.43f, 0.035f), oak, FaceUV.Tiled(1f));
            Box("BackPost", root, new Vector3(sx * 0.19f, 0.7f, 0.19f), new Vector3(0.035f, 0.5f, 0.035f), oak, FaceUV.Tiled(1f));
        }
        Box("Seat", root, new Vector3(0, 0.45f, 0), new Vector3(0.44f, 0.045f, 0.42f), fabric, FaceUV.Tiled(0.5f));
        Box("Back", root, new Vector3(0, 0.8f, 0.2f), new Vector3(0.38f, 0.26f, 0.03f), fabric, FaceUV.Tiled(0.5f));
        // Geen botsvolumes: ingeschoven blokkeert de tafel al, en in VR duwden de stoelen je anders weg
        foreach (var col in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
        return root.gameObject;
    }

    // =====================================================================
    // DECOR
    // =====================================================================

    private class DecorRefs { public GameObject marcCard, clock, clockRing; }

    private static DecorRefs BuildDecor(Transform p)
    {
        var refs = new DecorRefs();
        var oak = M["M_DiningOak"]; var atlas = M["M_Set_Birthday58_Atlas"]; var props = M["M_KitchenProps_Base_B"];

        // Dressoir tegen de achtermuur (x -0.55..0.55), recht tegenover de speler, met het rouwkaartje van Marc
        Box("Sideboard", p, new Vector3(0, 0.425f, Z1 - 0.225f), new Vector3(1.1f, 0.85f, 0.45f), oak, FaceUV.Tiled(1f));
        Box("Sideboard_DoorA", p, new Vector3(-0.27f, 0.43f, Z1 - 0.46f), new Vector3(0.53f, 0.7f, 0.02f), M["M_KitchenOak"], FaceUV.Tiled(0.9f));
        Box("Sideboard_DoorB", p, new Vector3(0.27f, 0.43f, Z1 - 0.46f), new Vector3(0.53f, 0.7f, 0.02f), M["M_KitchenOak"], FaceUV.Tiled(0.9f));
        refs.marcCard = QuadObj("Marc_Rouwkaart", p, new Vector3(-0.15f, 0.94f, Z1 - 0.2f), new Vector3(-8, 0, 0), 0.12f, 0.18f, atlas, B_MARC, true);
        Box("Marc_Stand", p, new Vector3(-0.15f, 0.87f, Z1 - 0.17f), new Vector3(0.1f, 0.04f, 0.03f), oak, FaceUV.Tiled(1f));
        Box("PhotoFrame", p, new Vector3(0.08f, 0.98f, Z1 - 0.12f), new Vector3(0.2f, 0.26f, 0.02f), atlas, Faces(B_KRAFT, B_KRAFT, B_KRAFT, B_KRAFT, B_KRAFT, B_DRAWING));
        // Planten op het dressoir en het aanrecht: Props_Neon (gezond/verwelkt, KitchenPropsDresser)

        // Klok boven het dressoir (= ook de "tijd terugdraaien"-knop op het einde). De wijzerplaat kijkt naar -Z:
        // KitchenTimelapse leest die richting uit transform.up van de klok.
        float cy = 1.85f, cw = Z1 - 0.005f;
        refs.clock = Cyl("Wall_Clock", p, new Vector3(0, cy, cw), 0.17f, 0.17f, 0.04f, props, R_BLACK, P_CLOCK, 32, new Vector3(-90, 0, 0));
        refs.clock.GetComponent<MeshRenderer>().sharedMaterial = props;
        Box("Clock_HandHour", refs.clock.transform.parent, new Vector3(0.02f, cy + 0.03f, cw - 0.045f), new Vector3(0.012f, 0.08f, 0.005f), M["M_RoomTrim"], FaceUV.Atlas(R_BLACK)).transform.localRotation = Quaternion.Euler(0, 0, -30);
        Box("Clock_HandMinute", refs.clock.transform.parent, new Vector3(-0.04f, cy + 0.05f, cw - 0.047f), new Vector3(0.008f, 0.12f, 0.005f), M["M_RoomTrim"], FaceUV.Atlas(R_BLACK)).transform.localRotation = Quaternion.Euler(0, 0, 40);
        refs.clockRing = Mesh("Clock_Highlight", p, Ring(0.19f, 0.22f, 40), M["M_Highlight"], new Vector3(0, cy, cw - 0.055f), new Vector3(-90, 0, 0), false, false);

        // Schilderij aan de voormuur (naast de achterdeur), deurmat aan de achterdeur
        Box("Painting", p, new Vector3(-0.6f, 1.6f, Z0 + 0.02f), new Vector3(0.7f, 0.42f, 0.03f), props, Faces(P_PAINTING, P_PAINTING, P_PAINTING, P_PAINTING, P_PAINTING, P_PAINTING)
            .Select((f, i) => i == 4 ? f : FaceUV.Atlas(B_KRAFT)).ToArray()).GetComponent<MeshRenderer>().sharedMaterial = props;
        QuadObj("Doormat", p, new Vector3(-2.4f, 0.004f, Z0 + 0.35f), new Vector3(90, 0, 0), 0.8f, 0.5f, props, P_MAT);

        // Hanglamp boven de tafel
        Vector3 lamp = TableC;
        Cyl("Lamp_Cord", p, new Vector3(lamp.x, 1.95f, lamp.z), 0.004f, 0.004f, H - 1.95f, M["M_RoomTrim"], R_BLACK, R_BLACK, 6);
        Mesh("Lamp_Shade", p, Cylinder(0.22f, 0.05f, 0.2f, 28, FaceUV.Tiled(1), FaceUV.Tiled(1), false, false), M["M_LampShade"], new Vector3(lamp.x, 1.75f, lamp.z), default, false)
            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var bulb = Mesh("Lamp_Bulb", p, Sphere(0.045f, 10, 14, FaceUV.Tiled(1)), M["M_Bulb"], new Vector3(lamp.x, 1.78f, lamp.z), default, false);
        bulb.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return refs;
    }

    private static void Plant(Transform p, Vector3 basePos, float r)
    {
        var props = M["M_KitchenProps_Base_B"];
        Cyl("Plant_Pot", p, basePos, r * 0.8f, r, r * 1.6f, props, P_POT, P_POT, 16);
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f;
            var leaf = Mesh("Plant_Leaf", p, Sphere(r * 0.7f, 6, 8, P_LEAF), props,
                basePos + new Vector3(0, r * 1.6f + r * 0.6f, 0) + Quaternion.Euler(0, a, 0) * new Vector3(r * 0.5f, 0, 0), new Vector3(0, a, 35), false);
            leaf.transform.localScale = new Vector3(1.6f, 0.35f, 0.8f);
        }
    }

    private static void Magnet(Transform p, Vector3 pos, Rect color)
    {
        Cyl("Magnet", p, pos, 0.016f, 0.016f, 0.012f, M["M_Set_Birthday58_Atlas"], color, color, 14, new Vector3(-90, 0, 0), false);
    }

    // =====================================================================
    // SETS
    // =====================================================================

    private static void BuildBirthday(Transform p, out CandleSet candleSet)
    {
        var atlas = M["M_Set_Birthday58_Atlas"];
        float top = 0.76f;

        // Taart met kaarsjes
        var cake = Obj("Cake", p, TableC + new Vector3(0f, top, 0.05f));
        Cyl("Cake_Plate", cake.transform, Vector3.zero, 0.17f, 0.17f, 0.012f, atlas, B_WHITE, B_WHITE, 28);
        Cyl("Cake_Body", cake.transform, new Vector3(0, 0.012f, 0), 0.12f, 0.12f, 0.09f, atlas, B_CAKE, B_CREAM, 28);
        var list = new List<Candle>();
        Rect[] cols = { B_PINK, B_BLUE, B_YELLOW, B_WHITE };
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.PI * 2f;
            var pos = new Vector3(Mathf.Cos(a) * 0.075f, 0.102f, Mathf.Sin(a) * 0.075f);
            var cGo = Cyl("Candle", cake.transform, pos, 0.0045f, 0.0045f, 0.055f, atlas, cols[i % 4], cols[i % 4], 8, default, false);
            var flame = Mesh("Flame", cGo.transform, Sphere(0.5f, 6, 8, FaceUV.Tiled(1)), M["M_Flame"], new Vector3(0, 0.068f, 0), default, false, false);
            flame.transform.localScale = new Vector3(0.011f, 0.022f, 0.011f);
            flame.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var candle = cGo.AddComponent<Candle>();
            candle.flame = flame;
            list.Add(candle);
        }
        candleSet = cake.AddComponent<CandleSet>();
        candleSet.candles = list.ToArray();
        var glowGo = Obj("Candle_Glow", cake.transform, new Vector3(0, 0.25f, 0));
        var glow = glowGo.AddComponent<Light>();
        glow.type = LightType.Point; glow.range = 1.6f; glow.color = new Color(1f, 0.68f, 0.38f); glow.intensity = 0.9f; glow.shadows = LightShadows.None;
        candleSet.glow = glow;

        // Borden en tassen
        foreach (var pos in new[] { TableC + new Vector3(-0.4f, top, -0.33f), TableC + new Vector3(0.4f, top, -0.33f), TableC + new Vector3(-0.4f, top, 0.33f), TableC + new Vector3(0.4f, top, 0.33f) })
        {
            Cyl("Plate", p, pos, 0.11f, 0.11f, 0.012f, atlas, B_WHITE, B_WHITE, 24);
            Cyl("Cup", p, pos + new Vector3(0.16f, 0, pos.z < 0 ? 0.06f : -0.06f), 0.036f, 0.04f, 0.085f, atlas, B_WHITE, B_KRAFT, 14);
        }

        // Cadeautje
        Box("Gift", p, TableC + new Vector3(0.68f, top + 0.06f, 0.33f), new Vector3(0.18f, 0.12f, 0.14f), atlas, FaceUV.Atlas(B_NAVYDOTS));
        Box("Gift_Ribbon", p, TableC + new Vector3(0.68f, top + 0.061f, 0.33f), new Vector3(0.03f, 0.122f, 0.142f), atlas, FaceUV.Atlas(B_RED));

        // Verjaardagskaarten
        QuadObj("Card_Sideboard", p, new Vector3(0.24f, 0.93f, Z1 - 0.22f), new Vector3(-8, 0, 0), 0.1f, 0.15f, atlas, B_CARD1);
        QuadObj("Card_Worktop", p, new Vector3(-1.62f, 0.995f, Z1 - 0.1f), new Vector3(-8, 0, 0), 0.1f, 0.15f, atlas, B_CARD2);

        // Ballonnen
        // boven Luc's plek aan de grens, en in de hoek bij de koelkast
        Balloon(p, new Vector3(1.25f, 2.2f, 1.0f), B_RED);
        Balloon(p, new Vector3(1.45f, 2.3f, 0.7f), B_TEAL);
        Balloon(p, new Vector3(1.15f, 2.32f, 0.45f), B_YELLOW);
        Balloon(p, new Vector3(-3.2f, 2.28f, -1.75f), B_CORAL);
        Balloon(p, new Vector3(-2.95f, 2.22f, -1.95f), B_WHITE);
        Balloon(p, new Vector3(-3.1f, 2.36f, -1.55f), B_PINK);

        // Slinger "GELUKKIGE VERJAARDAG" boven het keukenblok
        const string text = "GELUKKIGE VERJAARDAG";
        float x0 = X0 + 0.08f, x1 = -1.25f, y = 2.54f, z = Z1 - 0.38f;
        Box("Bunting_String", p, new Vector3((x0 + x1) / 2, y - 0.03f, z), new Vector3(x1 - x0, 0.004f, 0.004f), atlas, FaceUV.Atlas(B_KRAFT));
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == ' ') continue;
            float t = (i + 0.5f) / text.Length;
            float x = Mathf.Lerp(x0, x1, t);
            float sag = Mathf.Sin(t * Mathf.PI * 3f) * 0.025f;
            QuadObj("Flag_" + text[i], p, new Vector3(x, y - 0.11f - Mathf.Abs(sag), z), new Vector3(0, 0, (i % 2 == 0 ? 3 : -3)), 0.13f, 0.15f, atlas, Letter(text[i]));
        }
    }

    private static void Balloon(Transform p, Vector3 pos, Rect color)
    {
        var atlas = M["M_Set_Birthday58_Atlas"];
        var b = Mesh("Balloon", p, Sphere(0.14f, 12, 16, color), atlas, pos, default, false);
        b.transform.localScale = new Vector3(1f, 1.18f, 1f);
        Cyl("Balloon_Knot", p, pos + new Vector3(0, -0.18f, 0), 0.012f, 0.004f, 0.02f, atlas, color, color, 8, default, false);
        Box("Balloon_String", p, pos + new Vector3(0, -0.18f - 0.5f, 0), new Vector3(0.003f, 1.0f, 0.003f), atlas, FaceUV.Atlas(B_WHITE)).GetComponent<Collider>().enabled = false;
    }

    private static void BuildGrey(Transform p)
    {
        var atlas = M["M_Set_Birthday58_Atlas"];
        float top = 0.76f;
        // Luc's lege stoel aan het hoofd van de tafel, met een dekentje
        Vector3 seat = new Vector3(LucX, 0, TableC.z);
        Chair(p, seat, 90);
        Box("Blanket_Seat", p, seat + new Vector3(0, 0.49f, 0), new Vector3(0.42f, 0.04f, 0.44f), atlas, FaceUV.Atlas(B_TEAL));
        Box("Blanket_Fold", p, seat + new Vector3(-0.21f, 0.36f, 0), new Vector3(0.03f, 0.24f, 0.44f), atlas, FaceUV.Atlas(B_TEAL));
        // Medicijnen, glas water, een kop koffie voor jou
        Box("Pills_A", p, TableC + new Vector3(-0.1f, top + 0.0125f, -0.15f), new Vector3(0.07f, 0.025f, 0.045f), atlas, FaceUV.Atlas(B_WHITE));
        Box("Pills_B", p, TableC + new Vector3(-0.01f, top + 0.0125f, -0.1f), new Vector3(0.06f, 0.025f, 0.04f), atlas, FaceUV.Atlas(B_BLUE));
        Cyl("Pill_Bottle", p, TableC + new Vector3(0.08f, top, -0.17f), 0.025f, 0.025f, 0.08f, atlas, B_CORAL, B_WHITE, 12);
        Cyl("Water_Glass", p, TableC + new Vector3(-0.18f, top, -0.05f), 0.033f, 0.036f, 0.1f, M["M_Glass"], FaceUV.Tiled(1), FaceUV.Tiled(1), 16);
        Cyl("Coffee_Cup", p, TableC + new Vector3(0.02f, top, -0.35f), 0.036f, 0.04f, 0.085f, atlas, B_WHITE, B_KRAFT, 14);
        // Afspraakkaartjes op de koelkast
        var fr = FridgeFrame(p);
        QuadObj("Fridge_Appointments", fr, new Vector3(0.02f, 1.42f, -0.6525f), Vector3.zero, 0.24f, 0.09f, atlas, B_REMINDER);
        Magnet(fr, new Vector3(0.02f, 1.47f, -0.66f), B_RED);
    }

    private static void BuildFuture(Transform p)
    {
        var atlas = M["M_Set_Birthday58_Atlas"];
        // Kindertekening en de nieuwe uitnodiging op de koelkast
        var fr = FridgeFrame(p);
        QuadObj("Fridge_Drawing", fr, new Vector3(0.02f, 1.45f, -0.6525f), new Vector3(0, 0, -3), 0.18f, 0.24f, atlas, B_DRAWING);
        Magnet(fr, new Vector3(0.02f, 1.56f, -0.66f), B_RED);
        QuadObj("Fridge_NewEnvelope", fr, new Vector3(-0.08f, 1.05f, -0.6525f), new Vector3(0, 0, 2), 0.22f, 0.11f, atlas, B_ENV);
        Magnet(fr, new Vector3(-0.08f, 1.1f, -0.66f), B_YELLOW);
        // Bloemen op tafel en twee ballonnen
        Cyl("Vase", p, TableC + new Vector3(0f, 0.76f, 0.05f), 0.045f, 0.055f, 0.18f, M["M_Glass"], FaceUV.Tiled(1), FaceUV.Tiled(1), 16);
        Rect[] flowerCols = { B_YELLOW, B_RED, B_PINK, B_CORAL, B_YELLOW };
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f * Mathf.Deg2Rad;
            Vector3 head = TableC + new Vector3(Mathf.Cos(a) * 0.05f, 1.02f + (i % 2) * 0.03f, 0.05f + Mathf.Sin(a) * 0.05f);
            Box("Stem", p, (head + TableC + new Vector3(0f, 0.85f, 0.05f)) / 2f, new Vector3(0.004f, head.y - 0.85f, 0.004f), atlas, FaceUV.Atlas(B_GREEN)).GetComponent<Collider>().enabled = false;
            Mesh("Flower", p, Sphere(0.03f, 6, 8, flowerCols[i]), atlas, head, default, false);
        }
        Balloon(p, new Vector3(1.25f, 2.25f, 0.95f), B_TEAL);
        Balloon(p, new Vector3(-3.0f, 2.3f, -1.7f), B_YELLOW);
    }

    // =====================================================================
    // LICHT
    // =====================================================================

    private class LightRefs { public Light sun, lamp; }

    private static LightRefs BuildLights(Transform root)
    {
        var refs = new LightRefs();
        var sunGo = GameObject.Find("Directional Light (Sunlight)"); if (sunGo == null) sunGo = new GameObject("Directional Light (Sunlight)");
        var sun = GetOrAdd<Light>(sunGo);
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(34f, 195f, 0f); // door het raam boven de spoelbak (achtermuur) naar binnen
        sun.color = new Color(1f, 0.93f, 0.8f);
        sun.intensity = 1.3f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.75f;
        refs.sun = sun;

        var lampGo = Obj("Lamp_Light", root, TableC + new Vector3(0f, 1.7f, 0f));
        var lamp = lampGo.AddComponent<Light>();
        lamp.type = LightType.Point; lamp.range = 5f; lamp.intensity = 2.2f; lamp.color = new Color(1f, 0.86f, 0.68f);
        lamp.shadows = LightShadows.None;
        refs.lamp = lamp;

        var kitchenGo = Obj("Kitchen_Light", root, new Vector3(-3.0f, 2.45f, 0.8f));
        var kl = kitchenGo.AddComponent<Light>();
        kl.type = LightType.Point; kl.range = 4.5f; kl.intensity = 1.0f; kl.color = new Color(1f, 0.9f, 0.78f); kl.shadows = LightShadows.None;

        // Woonkamer: de staanlamp naast Luc's leunstoel brandt (warm, zacht; de woonkamer is achtergrond)
        var livingGo = Obj("Living_Light", root, new Vector3(3.78f, 1.45f, -0.25f));
        var ll = livingGo.AddComponent<Light>();
        ll.type = LightType.Point; ll.range = 4f; ll.intensity = 0.8f; ll.color = new Color(1f, 0.8f, 0.55f); ll.shadows = LightShadows.None;

        // Reflecties: zonder probe weerspiegelen glanzende vlakken (witte kasten, werkblad) een zwarte omgeving,
        // en worden ze onder een schuine hoek pikzwart. Deze probe fotografeert de keuken één keer bij het laden.
        var probe = Obj("Reflectie_Keuken", root, new Vector3(-1.4f, 1.3f, 0f)).AddComponent<ReflectionProbe>();
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
        probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.resolution = 128;
        probe.boxProjection = true;
        probe.size = new Vector3(X1 - X0, H, Z1 - Z0);
        probe.center = new Vector3((X0 + X1) / 2f + 1.4f, H / 2f - 1.3f, 0f);
        probe.intensity = 0.9f;
        return refs;
    }

    private static void SetupEnvironment()
    {
        M["Sky"].SetFloat("_Rotation", SkyRotation);
        EditorUtility.SetDirty(M["Sky"]);
        RenderSettings.skybox = M["Sky"];
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.64f, 0.68f);
        RenderSettings.ambientEquatorColor = new Color(0.5f, 0.46f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.26f, 0.23f, 0.2f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.fog = false;
        RenderSettings.reflectionIntensity = 0.6f;
        DynamicGI.UpdateEnvironment();
    }

    // =====================================================================
    // INTERACTIE
    // =====================================================================

    private class InteractRefs
    {
        public EnvelopeItem envelope; public LighterItem lighter; public DropZone lucZone, trashZone; public LucCharacter luc; public Transform playerStart;
    }

    private static InteractRefs BuildInteractables(Transform p, CandleSet candles)
    {
        var refs = new InteractRefs();
        var atlas = M["M_Set_Birthday58_Atlas"]; var steel = M["M_KitchenSteel"]; var hl = M["M_Highlight"];

        // ---- Envelop op de koelkast ----
        var fr = FridgeFrame(p);
        var env = Box("Envelope", fr, new Vector3(0.02f, 1.42f, -0.657f), new Vector3(0.22f, 0.11f, 0.004f), atlas,
            Faces(B_WHITE, B_WHITE, B_WHITE, B_WHITE, B_WHITE, B_ENV));
        env.transform.SetParent(p, true); // grijpbaar: niet onder het hulpframe laten hangen
        MakeDynamic(env);
        var envItem = env.AddComponent<EnvelopeItem>();
        envItem.displayName = "envelop"; envItem.useVerb = "brief lezen"; envItem.desktopHoldEuler = new Vector3(0, 0, 0);
        AddGrab(env);
        var aura = Mesh("Envelope_Aura", env.transform, Quad(0.27f, 0.16f, FaceUV.Tiled(1)), hl, new Vector3(0, 0, 0.0015f), default, false, false);
        envItem.highlighter = AddHighlighter(env, aura);
        envItem.letterView = BuildLetter(env.transform);
        QuadObj("Fridge_ReminderLetter", fr, new Vector3(-0.04f, 1.47f, -0.6524f), new Vector3(0, 0, -4), 0.24f, 0.09f, atlas, B_REMINDER);
        Magnet(fr, new Vector3(0.02f, 1.47f, -0.662f), B_RED);
        refs.envelope = envItem;

        // ---- Aansteker op tafel ----
        var lighter = Obj("Lighter", p, TableC + new Vector3(-0.18f, 0.766f, -0.35f), new Vector3(90, 0, 25));
        var lb = Box("Lighter_Body", lighter.transform, Vector3.zero, new Vector3(0.024f, 0.075f, 0.012f), atlas, FaceUV.Atlas(B_RED));
        Object.DestroyImmediate(lb.GetComponent<Collider>());
        Box("Lighter_Top", lighter.transform, new Vector3(0, 0.043f, 0), new Vector3(0.024f, 0.012f, 0.012f), steel, FaceUV.Atlas(S_STEEL)).GetComponent<Collider>().enabled = false;
        var lcol = lighter.AddComponent<BoxCollider>(); lcol.size = new Vector3(0.03f, 0.1f, 0.02f); lcol.center = new Vector3(0, 0.01f, 0);
        MakeDynamic(lighter);
        var tip = Obj("FlameTip", lighter.transform, new Vector3(0, 0.07f, 0));
        var lflame = Mesh("Lighter_Flame", lighter.transform, Sphere(0.5f, 6, 8, FaceUV.Tiled(1)), M["M_Flame"], new Vector3(0, 0.064f, 0), default, false, false);
        lflame.transform.localScale = new Vector3(0.012f, 0.028f, 0.012f);
        var li = lighter.AddComponent<LighterItem>();
        li.displayName = "aansteker"; li.flame = lflame; li.flameTip = tip.transform; li.candles = candles;
        AddGrab(lighter);
        var lring = Mesh("Lighter_Highlight", p, Ring(0.07f, 0.085f, 32), hl, TableC + new Vector3(-0.18f, 0.763f, -0.35f), default, false, false);
        li.highlighter = AddHighlighter(lighter, lring);
        refs.lighter = li;

        // ---- Vuilbak (keuze A) ----
        var bin = Obj("TrashBin", p, new Vector3(-3.55f, 0, -2.05f)); // naast de koelkast, bij de achterdeur
        Cyl("Bin_Body", bin.transform, Vector3.zero, 0.14f, 0.15f, 0.5f, steel, S_STEEL, S_DARK, 24);
        Box("Bin_Pedal", bin.transform, new Vector3(0, 0.03f, -0.16f), new Vector3(0.1f, 0.015f, 0.06f), steel, FaceUV.Atlas(S_DARK));
        var hinge = Obj("Bin_LidHinge", bin.transform, new Vector3(0, 0.5f, 0.15f));
        var lidGo = Cyl("Bin_Lid", hinge.transform, new Vector3(0, 0, -0.15f), 0.155f, 0.15f, 0.025f, steel, S_STEEL, S_STEEL, 24);
        lidGo.GetComponent<Collider>().enabled = false;
        GameObjectUtility.SetStaticEditorFlags(lidGo, 0);
        var trash = Obj("Zone_Trash", bin.transform, new Vector3(0, 0.75f, 0));
        var tcol = trash.AddComponent<BoxCollider>(); tcol.size = new Vector3(0.5f, 0.6f, 0.5f); tcol.isTrigger = true;
        var tsnap = Obj("Snap", bin.transform, new Vector3(0, 0.3f, 0), new Vector3(70, 20, 0));
        var tz = trash.AddComponent<DropZone>();
        tz.choice = ScreeningChoice.IgnoredTrash; tz.snapPoint = tsnap.transform; tz.hideOnArrive = true;
        tz.lid = hinge.transform; tz.lidOpenEuler = new Vector3(75, 0, 0);
        var tvis = Obj("Trash_Highlight", trash.transform, Vector3.zero);
        Mesh("Ring", tvis.transform, Ring(0.2f, 0.235f, 40), hl, new Vector3(0, -0.12f, 0), default, false, false);
        Label(tvis.transform, "Weggooien", new Vector3(0, 0.3f, 0));
        tz.highlighter = AddHighlighter(trash, tvis);
        refs.trashZone = tz;

        // ---- Luc ----
        var lucGo = GameObject.Find("Luc"); if (lucGo == null) lucGo = GameObject.Find("Scavenger");
        if (lucGo != null)
        {
            lucGo.name = "Luc";
            lucGo.transform.SetPositionAndRotation(new Vector3(LucX, 0, TableC.z), Quaternion.Euler(0, -90, 0));
            // Schaal naar een realistische 1,75 m en voeten op de vloer.
            lucGo.transform.localScale = Vector3.one;
            var lb2 = new Bounds(lucGo.transform.position, Vector3.zero);
            foreach (var rr in lucGo.GetComponentsInChildren<SkinnedMeshRenderer>()) if (rr.gameObject.activeInHierarchy && !rr.name.Contains("backpack")) lb2.Encapsulate(rr.bounds);
            // Ready Player Me-model (huidige Luc): skinned bounds zijn ruim, dus meten tot het "HeadTop_End"-bot.
            var headTop = FindDeep(lucGo.transform, "HeadTop_End");
            if (headTop != null && headTop.position.y - lucGo.transform.position.y > 0.5f)
            {
                lucGo.transform.localScale = Vector3.one * (1.75f / (headTop.position.y - lucGo.transform.position.y));
            }
            else if (lb2.size.y > 0.5f)
            {
                lucGo.transform.localScale = Vector3.one * (1.75f / lb2.size.y);
                lb2 = new Bounds(lucGo.transform.position, Vector3.zero);
                foreach (var rr in lucGo.GetComponentsInChildren<SkinnedMeshRenderer>()) if (!rr.name.Contains("backpack")) lb2.Encapsulate(rr.bounds);
                lucGo.transform.position += Vector3.up * (0f - lb2.min.y);
            }
            var backpack = lucGo.transform.Find("Scavenger_mesh_backpack");
            if (backpack != null) backpack.gameObject.SetActive(false);
            foreach (var old in new[] { "Luc_Envelope_GiveTrigger", "Envelope_Hand_Trigger", "Abdomen_FocusPoint" })
            {
                var o = lucGo.transform.Find(old);
                if (o != null) Object.DestroyImmediate(o.gameObject);
            }
            var anim = lucGo.GetComponent<Animator>();
            if (anim != null) anim.runtimeAnimatorController = LucController();
            refs.luc = GetOrAdd<LucCharacter>(lucGo);
        }

        // ---- Luc's hand (keuze B) ----
        var give = Obj("Zone_GiveToLuc", p, new Vector3(LucX - 0.32f, 1.02f, TableC.z));
        var gcol = give.AddComponent<SphereCollider>(); gcol.radius = 0.32f; gcol.isTrigger = true;
        var gsnap = Obj("Snap", give.transform, new Vector3(0.12f, -0.04f, 0.08f), new Vector3(70, -90, 0));
        var gz = give.AddComponent<DropZone>();
        gz.choice = ScreeningChoice.InsistedKeys; gz.snapPoint = gsnap.transform;
        var gvis = Obj("Give_Highlight", give.transform, Vector3.zero);
        Mesh("Ring", gvis.transform, Ring(0.2f, 0.23f, 40), hl, Vector3.zero, new Vector3(0, 0, 90), false, false);
        Label(gvis.transform, "Geef aan Luc", new Vector3(0, 0.32f, 0));
        gz.highlighter = AddHighlighter(give, gvis);
        refs.lucZone = gz;

        // ---- Startpunt speler: staand achter de stoelen, kijkend naar de tafel en Luc ----
        refs.playerStart = Obj("Player_Start", p, TableC + new Vector3(0f, 0f, -1.6f)).transform;
        return refs;
    }

    private static void MakeDynamic(GameObject go)
    {
        GameObjectUtility.SetStaticEditorFlags(go, 0);
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        var rb = GetOrAdd<Rigidbody>(go);
        rb.isKinematic = true; rb.useGravity = false; rb.mass = 0.05f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    private static void AddGrab(GameObject go)
    {
        var g = go.AddComponent<XRGrabInteractable>();
        g.movementType = XRBaseInteractable.MovementType.Instantaneous;
        g.throwOnDetach = false;
        g.useDynamicAttach = true;
    }

    private static Highlighter AddHighlighter(GameObject owner, GameObject visual)
    {
        var h = owner.AddComponent<Highlighter>();
        h.visual = visual;
        visual.SetActive(false);
        return h;
    }

    private static void Label(Transform parent, string text, Vector3 localPos)
    {
        var canvas = WorldUI.CreateCanvas("Label", parent, new Vector2(380, 90), 0.0009f);
        canvas.transform.localPosition = localPos;
        WorldUI.AddPanel(canvas.transform, new Color(0.05f, 0.05f, 0.05f, 0.65f), Vector2.zero, Vector2.one);
        WorldUI.AddText(canvas.transform, text, 46, new Color(1f, 0.9f, 0.55f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, default, default, FontStyle.Bold);
        canvas.gameObject.AddComponent<Billboard>();
    }

    private static GameObject BuildLetter(Transform envelope)
    {
        var canvas = WorldUI.CreateCanvas("LetterView", envelope, new Vector2(900, 660), 0.00053f);
        var teal = new Color(0.1f, 0.5f, 0.53f);
        WorldUI.AddPanel(canvas.transform, new Color(0.98f, 0.97f, 0.94f, 1f), Vector2.zero, Vector2.one);
        WorldUI.AddPanel(canvas.transform, teal, new Vector2(0, 0.88f), Vector2.one);
        WorldUI.AddText(canvas.transform, "Gratis bevolkingsonderzoek dikkedarmkanker", 30, Color.white, TextAnchor.MiddleLeft,
            new Vector2(0, 0.88f), Vector2.one, new Vector2(30, 0), new Vector2(-20, 0), FontStyle.Bold);
        WorldUI.AddText(canvas.transform, "Herinnering", 46, teal, TextAnchor.UpperLeft, new Vector2(0, 0.74f), new Vector2(1, 0.86f), new Vector2(30, 0), new Vector2(-30, 0), FontStyle.Bold);
        WorldUI.AddText(canvas.transform,
            "Beste meneer Janssens,\n\n" +
            "Een tijd geleden kreeg u een uitnodiging voor het gratis bevolkingsonderzoek naar dikkedarmkanker. We ontvingen uw staal nog niet.\n\n" +
            "•  De test doet u thuis, in een paar minuten.\n" +
            "•  Hij zoekt naar bloed in de stoelgang dat u zelf niet kan zien.\n" +
            "•  Dikkedarmkanker geeft in het begin meestal geen klachten.\n\n" +
            "Stuur het staal op met de bijgevoegde antwoordenvelop.",
            27, new Color(0.15f, 0.15f, 0.15f), TextAnchor.UpperLeft, new Vector2(0, 0.1f), new Vector2(1, 0.74f), new Vector2(30, 0), new Vector2(-30, 0));
        WorldUI.AddText(canvas.transform, "Voor iedereen van 50 tot 74 jaar  ·  om de 2 jaar  ·  bevolkingsonderzoek.be", 22, teal, TextAnchor.MiddleCenter,
            new Vector2(0, 0), new Vector2(1, 0.1f));
        canvas.gameObject.SetActive(false);
        return canvas.gameObject;
    }

    private static GameObject BuildInfoCard(Transform root)
    {
        var canvas = WorldUI.CreateCanvas("InfoCard_Einde", root, new Vector2(1000, 560), 0.00095f);
        canvas.transform.position = TableC + new Vector3(0f, 1.38f, 0.2f);
        var teal = new Color(0.1f, 0.5f, 0.53f);
        WorldUI.AddPanel(canvas.transform, new Color(0.98f, 0.97f, 0.94f, 0.96f), Vector2.zero, Vector2.one);
        WorldUI.AddPanel(canvas.transform, teal, new Vector2(0, 0.8f), Vector2.one);
        WorldUI.AddText(canvas.transform, "Bevolkingsonderzoek Dikkedarmkanker", 44, Color.white, TextAnchor.MiddleCenter, new Vector2(0, 0.8f), Vector2.one, default, default, FontStyle.Bold);
        WorldUI.AddText(canvas.transform,
            "Voor iedereen van <b>50 tot 74 jaar</b>\n<b>Gratis</b>  ·  om de <b>2 jaar</b>  ·  een eenvoudige test, <b>gewoon thuis</b>\n\n" +
            "De test vindt bloed dat je zelf niet ziet, lang vóór je iets voelt.\n\n" +
            "<i>Ligt er bij jou thuis, of bij iemand die je graag ziet, ook een envelop te wachten?</i>",
            32, new Color(0.15f, 0.15f, 0.15f), TextAnchor.MiddleCenter, new Vector2(0, 0.12f), new Vector2(1, 0.8f), new Vector2(30, 0), new Vector2(-30, 0));
        WorldUI.AddText(canvas.transform, "bevolkingsonderzoek.be", 30, teal, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1, 0.12f), default, default, FontStyle.Bold);
        canvas.gameObject.SetActive(false);
        return canvas.gameObject;
    }

    private static RuntimeAnimatorController LucController()
    {
        const string path = "Assets/Models/Characters/Luc.controller";
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (existing != null) return existing;
        Directory.CreateDirectory("Assets/Models/Characters");
        AssetDatabase.Refresh();
        var src = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Homeless_people/Free_Scavenger/Animation/Free_scavenger.controller");
        Motion motion = src != null ? src.layers[0].stateMachine.defaultState?.motion : null;
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        var state = ctrl.layers[0].stateMachine.AddState("Pose");
        state.motion = motion;
        var layers = ctrl.layers;
        layers[0].iKPass = true;
        ctrl.layers = layers;
        return ctrl;
    }

    // =====================================================================
    // KOPPELEN
    // =====================================================================

    private static void WireScene(InteractRefs r, DecorRefs d, CandleSet candles, LightRefs lights, GameObject birthday, GameObject grey, GameObject future, GameObject info)
    {
        var gm = GameObject.Find("GameManagers"); if (gm == null) gm = new GameObject("GameManagers");

        // Speler-rig
        var rig = GetOrAdd<PlayerRigSelector>(gm);
        rig.desktopPlayer = FindInactive("Test Player");
        rig.xrRig = FindInactive("XR Origin (XR Rig)");
        rig.startPoint = r.playerStart;
        if (rig.desktopPlayer != null)
        {
            rig.desktopPlayer.transform.SetPositionAndRotation(r.playerStart.position, r.playerStart.rotation);
            rig.desktopPlayer.transform.localScale = Vector3.one;
        }
        if (rig.xrRig != null)
        {
            rig.xrRig.transform.SetPositionAndRotation(r.playerStart.position, r.playerStart.rotation);
            var origin = rig.xrRig.GetComponent<Unity.XR.CoreUtils.XROrigin>();
            if (origin != null)
            {
                origin.RequestedTrackingOriginMode = Unity.XR.CoreUtils.XROrigin.TrackingOriginMode.Floor; // echte lengte van de speler
                origin.CameraYOffset = 1.62f; // normale volwassen ooghoogte als Device-fallback
            }
            rig.xrRig.SetActive(false);
        }

        // Transitie
        var tr = GetOrAdd<ColonTransition>(gm);
        tr.luc = r.luc; tr.lucFeet = r.luc != null ? r.luc.transform : null;

        // Klok = tijd terugdraaien
        var clickable = GetOrAdd<ClickableObject>(d.clock);
        clickable.hint = "tijd terugdraaien";
        if (d.clock.GetComponent<XRSimpleInteractable>() == null) d.clock.AddComponent<XRSimpleInteractable>();
        GameObjectUtility.SetStaticEditorFlags(d.clock, 0);
        var clockHl = AddHighlighter(d.clock, d.clockRing);

        // Rouwkaartje = kijk-trigger
        var look = GetOrAdd<LookAtTrigger>(d.marcCard);
        look.requiredSeconds = 1.5f;

        var flow = GetOrAdd<ExperienceFlowManager>(gm);
        flow.luc = r.luc; flow.envelope = r.envelope; flow.lighter = r.lighter; flow.candles = candles;
        flow.lucZone = r.lucZone; flow.trashZone = r.trashZone; flow.marcCard = look; flow.transition = tr;
        flow.rewindClock = clickable; flow.rewindClockHighlight = clockHl;
        flow.setBirthday = birthday; flow.setGrey = grey; flow.setFuture = future; flow.infoCard = info;
        flow.sun = lights.sun; flow.ceilingLamp = lights.lamp;
        EditorUtility.SetDirty(flow);
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    private static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    private static GameObject FindInactive(string name)
    {
        foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t.name == name && t.hideFlags == HideFlags.None && t.gameObject.scene.IsValid()) return t.gameObject;
        return null;
    }

    // =====================================================================
    // MESH-HULPFUNCTIES
    // =====================================================================

    private static FaceUV[] Front(Rect front, Rect rest) => Faces(rest, rest, rest, rest, rest, front);

    private static FaceUV[] Faces(params Rect[] r) => r.Select(x => FaceUV.Atlas(x)).ToArray();

    private static Transform Group(string name, Transform parent) => Obj(name, parent, Vector3.zero).transform;

    private static GameObject Obj(string name, Transform parent, Vector3 pos, Vector3 euler = default)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        return go;
    }

    private static Mesh Save(Mesh m, string name)
    {
        m.name = $"{name}_{_meshCount++}";
        if (_container == null) { AssetDatabase.CreateAsset(m, MeshPath); _container = m; }
        else AssetDatabase.AddObjectToAsset(m, _container);
        return m;
    }

    private static GameObject Mesh(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 euler = default, bool collider = true, bool isStatic = true)
    {
        var go = Obj(name, parent, pos, euler);
        go.AddComponent<MeshFilter>().sharedMesh = Save(mesh, name);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider)
        {
            var bc = go.AddComponent<BoxCollider>();
            bc.center = mesh.bounds.center;
            bc.size = Vector3.Max(mesh.bounds.size, Vector3.one * 0.01f);
        }
        if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        return go;
    }

    private static GameObject Box(string name, Transform p, Vector3 center, Vector3 size, Material mat, params FaceUV[] uv)
        => Mesh(name, p, MeshFactory.Box(size, uv), mat, center);

    private static GameObject Cyl(string name, Transform p, Vector3 basePos, float rb, float rt, float h, Material mat, FaceUV side, FaceUV cap, int seg = 20, Vector3 euler = default, bool collider = true)
        => Mesh(name, p, Cylinder(rb, rt, h, seg, side, cap), mat, basePos, euler, collider);

    private static GameObject QuadObj(string name, Transform p, Vector3 pos, Vector3 euler, float w, float h, Material mat, FaceUV uv, bool collider = false)
    {
        var go = Mesh(name, p, Quad(w, h, uv), mat, pos, euler, false);
        if (collider) { var bc = go.AddComponent<BoxCollider>(); bc.size = new Vector3(w, h, 0.02f); }
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }
}
