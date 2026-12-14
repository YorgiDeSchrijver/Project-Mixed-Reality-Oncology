using System.Linq;
using Oncologie.IRL;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Oncologie → Richt keuken in (extra props): zet de Gemini-modellen in IRL_Kitchen.unity, onder
/// "Keuken_Extra_Props" (nooit onder IRL_Kitchen_Set, want die wordt bij "Bouw IRL-keuken" volledig herbouwd).
///  - Props_Neon: keuken-aankleding (eerste levering).
///  - Props_Woonkamer: de woonkamer achter de grens, de barkrukken aan het eiland en Luc's hond (geriggd, 6 animaties).
/// Opnieuw uitvoeren bouwt de groep opnieuw op vanuit de tabel hieronder; handmatige wijzigingen in de groep gaan dus verloren.
/// Daarna: Oncologie → Bouw keuken door de jaren, zodat Keuken_Tijdsprong dezelfde props krijgt.
/// Plattegrond: docs/open_plan_sketch.svg en docs/HANDOFF_open_plan.md.
///
/// Bewust NIET gebruikt (zie de bespreking in de PR):
///  Brievenbus (straatmeubilair, hoort niet in een keuken), Muurkalender (de tijdsprong bouwt al een eigen kalender),
///  Fotolijstje_A/B/C en Verjaardagskaart (lege fotovlakken: zonder echte foto ogen ze onaf; de keuken heeft al kaartjes),
///  Staalnameset (hoort in TestKitActivity, niet als decor).
/// </summary>
public static class KitchenPropsDresser
{
    private const string RootName = "Keuken_Extra_Props";
    private const string Neon = "Assets/Models/Kitchen/Props_Neon/";
    private const string Woon = "Assets/Models/Kitchen/Props_Woonkamer/";
    private const string DogController = Woon + "Hond.controller";

    private enum Group { Always, BirthdayOnly, GreyOnly, NotGrey, YoungOnly, OldOnly }
    private static readonly string[] GroupNames = { "Altijd", "Alleen_Verjaardag", "Alleen_Slecht", "Niet_Slecht", "Alleen_Jong", "Alleen_Oud" };

    // Coördinaten: zelfde wereldassen als IRLKitchenBuilder (achtermuur = +Z op z 2.5, linkermuur op x -4.5,
    // grens met de woonkamer op x 1.6). Werkblad = y 0.92, tafel = y 0.76 (midden (-0.1, 0)), dressoir = y 0.85.
    // Props kijken met hun voorkant naar +Z; "yaw" draait ze (90 = voorkant naar +X, -90 = naar -X, 180 = naar -Z).
    private static readonly (string file, Group group, Vector3 pos, float yaw)[] Layout =
    {
        // ---- Aanrecht onder het raam (achtermuur) ----
        (Neon + "Prop_Afwasrek",          Group.Always,       new Vector3(-2.42f, 0.92f, 2.2f),    94f),  // naast de spoelbak
        (Neon + "Prop_Koffiekan",         Group.Always,       new Vector3(-1.38f, 0.92f, 2.23f),   200f), // onder het koffiezetapparaat
        (Neon + "Prop_Radio",             Group.Always,       new Vector3(-3.42f, 0.92f, 2.28f),   194f), // in het raam
        (Neon + "Prop_Kamerplant_Gezond", Group.NotGrey,      new Vector3(-4.05f, 0.92f, 2.25f),   200f),
        (Neon + "Prop_Kamerplant_Verwelkt", Group.GreyOnly,   new Vector3(-4.05f, 0.92f, 2.25f),   200f),
        (Neon + "Prop_Gordijnen",         Group.Always,       new Vector3(-2.9f, 0.97f, 2.45f),    180f),

        // ---- Linkermuur: theedoek over de ovendeur, fruitschaal naast de koelkast ----
        (Neon + "Prop_Theedoek",          Group.Always,       new Vector3(-3.875f, 0.375f, 0.73f), 90f),
        (Neon + "Prop_Fruitschaal_Vers",  Group.NotGrey,      new Vector3(-4.2f, 0.92f, -0.25f),   35f),
        (Neon + "Prop_Fruitschaal_Oud",   Group.GreyOnly,     new Vector3(-4.2f, 0.92f, -0.25f),   35f),

        // ---- Kookeiland: Luc's krant en leesbril, brood; drie barkrukken aan de eethoekkant ----
        (Neon + "Prop_Krant",             Group.Always,       new Vector3(-2.2f, 0.92f, 0.0f),     -104f),
        (Neon + "Prop_Leesbril",          Group.Always,       new Vector3(-2.17f, 0.938f, -0.03f), -67f),
        (Woon + "Prop_Fruitmand_Eiland",  Group.Always,       new Vector3(-2.55f, 0.92f, 0.5f),    15f),
        // Twee barkrukken, ingeschoven onder de overstek van het eilandblad (zo blijft er een doorgang naar de tafel)
        (Woon + "Prop_Barkruk",           Group.Always,       new Vector3(-1.71f, 0f, 0.62f),      -84f),
        (Woon + "Prop_Barkruk",           Group.Always,       new Vector3(-1.70f, 0f, 0.0f),       -93f),

        // ---- Dressoir (achtermuur, tegenover de speler): Marc's rouwkaartje krijgt gezelschap van de voetbaltrofee ----
        (Neon + "Prop_Voetbaltrofee",     Group.Always,       new Vector3(0.42f, 0.85f, 2.28f),    168f),
        (Neon + "Prop_Kamerplant_Gezond", Group.NotGrey,      new Vector3(-0.42f, 0.85f, 2.3f),    140f),
        (Neon + "Prop_Kamerplant_Verwelkt", Group.GreyOnly,   new Vector3(-0.42f, 0.85f, 2.3f),    140f),

        // ---- Bij de achterdeur (voormuur): jas en pet aan de kapstok, schoenen eronder ----
        (Neon + "Prop_Kapstok",           Group.Always,       new Vector3(-1.55f, 1.12f, -2.42f),  0f),
        (Neon + "Prop_Schoenen",          Group.Always,       new Vector3(-1.6f, 0f, -2.3f),       10f),

        // ---- Het feest (verdwijnt samen met Set_Birthday) ----
        (Neon + "Prop_Gebaksbordjes",     Group.BirthdayOnly, new Vector3(-0.66f, 0.76f, 0.01f),   92f),
        (Neon + "Prop_Taartschep",        Group.BirthdayOnly, new Vector3(0.16f, 0.76f, -0.09f),   28f),
        (Neon + "Prop_MelkEnSuiker",      Group.BirthdayOnly, new Vector3(0.42f, 0.76f, -0.05f),   -8f),
        (Neon + "Prop_Slinger",           Group.BirthdayOnly, new Vector3(-2.9f, 2.24f, 2.46f),    180f), // boven het keukenraam
        (Neon + "Prop_Slinger",           Group.BirthdayOnly, new Vector3(0f, 2.3f, 2.46f),        180f), // boven de klok

        // ---- De grens: rug van de zitbank, het hekje, rug van de zetel (de speler blijft links van x 1.6) ----
        (Woon + "Prop_Zitbank",           Group.Always,       new Vector3(1.83f, 0f, 1.5f),        90f),
        (Woon + "Prop_Traphekje",         Group.Always,       new Vector3(1.6f, 0f, 0.1f),         -90f),
        (Woon + "Prop_Zetel",             Group.Always,       new Vector3(2.05f, 0f, -1.45f),      90f),

        // ---- Woonkamer (decor) ----
        (Woon + "Prop_Hondenmand",        Group.Always,       new Vector3(2.3f, 0f, 0.1f),         -90f), // ingang naar het hekje
        (Woon + "Prop_Hondenkommen",      Group.Always,       new Vector3(2.45f, 0f, 0.95f),       -90f),
        (Woon + "Prop_Hondenspeeltje",    Group.Always,       new Vector3(2.75f, 0f, -0.2f),       35f),
        (Woon + "Prop_TVMeubel",          Group.Always,       new Vector3(3.79f, 0f, -1.35f),      -90f),
        (Woon + "Prop_Vloerkleed",        Group.Always,       new Vector3(3.0f, 0f, -1.4f),        90f),
        (Woon + "Prop_Salontafel",        Group.Always,       new Vector3(3.0f, 0f, -1.4f),        90f),
        (Woon + "Prop_Fauteuil",          Group.Always,       new Vector3(3.35f, 0f, 0.3f),        -140f), // Luc's leunstoel, naar de tv en de eethoek
        (Woon + "Prop_Staanlamp",         Group.Always,       new Vector3(3.78f, 0f, -0.25f),      -90f),
        (Woon + "Prop_Boekenkast",        Group.Always,       new Vector3(3.81f, 0f, 1.15f),       -90f),
    };

    // ---- De trap: tegen de achtermuur, klimt naar +X en verdwijnt in het plafond. ----
    // Geschaald naar een steile (Vlaamse) trap zodat hij achter de zitbank begint; z gespiegeld zodat de leuning aan de kamerkant zit.
    private static readonly Vector3 StairPos = new Vector3(3.31f, 0f, 2.04f);
    private static readonly Vector3 StairScale = new Vector3(0.75f, 1f, -1f);

    // ---- De hond: in zijn mand, kop naar het hekje. Slecht einde: de oude hond ligt voor Luc's lege leunstoel. ----
    private static readonly Vector3 DogPos = new Vector3(2.3f, 0.06f, 0.1f);
    private const float DogYaw = -90f;
    private static readonly Vector3 TiredPos = new Vector3(3.1f, 0f, 0.0f);
    private const float TiredYaw = -135f; // staart bij de stoel, kop naar het hekje

    [MenuItem("Oncologie/Richt keuken in (extra props)")]
    public static void Dress()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "IRL_Kitchen")
        {
            EditorUtility.DisplayDialog("Extra props", "Open eerst Assets/Scenes/IRL_Kitchen.unity.", "OK");
            return;
        }

        foreach (var r in scene.GetRootGameObjects())
            if (r.name == RootName) Object.DestroyImmediate(r);

        var root = new GameObject(RootName);
        var groups = new Transform[GroupNames.Length];
        for (int i = 0; i < groups.Length; i++)
        {
            groups[i] = new GameObject(GroupNames[i]).transform;
            groups[i].SetParent(root.transform, false);
        }

        int placed = 0;
        foreach (var (file, group, pos, yaw) in Layout)
        {
            var go = Place(file, groups[(int)group], pos, yaw);
            if (go == null) continue;
            if (file.EndsWith("Prop_Gordijnen"))
            {
                // Zoals geleverd hangen de twee panelen bijna dicht (enkel een spleet licht): open ze naar opzij.
                var mf = go.GetComponentInChildren<MeshFilter>();
                if (mf != null) mf.sharedMesh = OpenCurtains(mf.sharedMesh);
                // Crème op een crème muur valt weg: zacht saliegroen linnen (past bij de stoelen)
                var rend = go.GetComponentInChildren<Renderer>();
                if (rend != null) rend.sharedMaterial = CurtainMaterial(rend.sharedMaterial);
            }
            placed++;
        }

        var stairs = Place(Woon + "Prop_Trap", groups[(int)Group.Always], StairPos, 0f);
        if (stairs != null) { stairs.transform.localScale = StairScale; placed++; }

        // De hond: jong tijdens het feest, oud na de tijdsprong (zelfde rig, zelfde animaties)
        var controller = EnsureDogAnimations();
        var setGrey = FindSet("Set_Grey");
        var tiredSpot = new GameObject("Hond_MoePlek").transform;
        tiredSpot.SetParent(root.transform, false);
        tiredSpot.SetPositionAndRotation(TiredPos, Quaternion.Euler(0f, TiredYaw, 0f));
        if (PlaceDog("Prop_Hond_Jong", groups[(int)Group.YoungOnly], controller, null, null)) placed++;
        if (PlaceDog("Prop_Hond_Oud", groups[(int)Group.OldOnly], controller, setGrey, tiredSpot)) placed++;

        // Meeschakelen met de verhaal-sets van de keuken
        var follower = root.AddComponent<PropSetFollower>();
        follower.setBirthday = FindSet("Set_Birthday");
        follower.setGrey = setGrey;
        follower.setFuture = FindSet("Set_Future");
        follower.birthdayOnly = groups[(int)Group.BirthdayOnly].gameObject;
        follower.greyOnly = groups[(int)Group.GreyOnly].gameObject;
        follower.notGrey = groups[(int)Group.NotGrey].gameObject;
        follower.youngOnly = groups[(int)Group.YoungOnly].gameObject;
        follower.oldOnly = groups[(int)Group.OldOnly].gameObject;
        groups[(int)Group.GreyOnly].gameObject.SetActive(false); // de keuken start op het feest
        groups[(int)Group.OldOnly].gameObject.SetActive(false);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[KitchenPropsDresser] {placed} props geplaatst onder {RootName}. Draai nu 'Oncologie → Bouw keuken door de jaren'.");
    }

    private static GameObject Place(string file, Transform parent, Vector3 pos, float yaw)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(file + ".fbx");
        if (model == null) { Debug.LogWarning("[KitchenPropsDresser] Ontbreekt: " + file); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            // De Woonkamer-FBX's verwijzen naar het palet in Props_Neon, maar Unity vindt het daar niet (wit materiaal).
            // Ze gebruiken dezelfde palet-UV's: deel dus het materiaal van de eerste levering (ook goedkoper: één materiaal).
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name == "Mat_Props_Neon_Atlas" && mats[i].mainTexture == null) mats[i] = NeonAtlas();
            r.sharedMaterials = mats;
            // klein spul werpt geen schaduw (goedkoper, en de zon door het raam geeft anders rare vlekjes)
            if (r.bounds.size.y < 0.3f) r.shadowCastingMode = ShadowCastingMode.Off;
        }
        return go;
    }

    /// <summary>Het palet-materiaal (Mat_Props_Neon_Atlas met Props_Neon_Palette.png) zoals het in de eerste levering zit.</summary>
    private static Material NeonAtlas()
    {
        return AssetDatabase.LoadAllAssetsAtPath(Neon + "Prop_Radio.fbx").OfType<Material>()
            .FirstOrDefault(m => m.name == "Mat_Props_Neon_Atlas" && m.mainTexture != null);
    }

    // =====================================================================
    // DE HOND
    // =====================================================================

    private static readonly string[] DogClips = { DogBehaviour.Slapen, DogBehaviour.KopOp, DogBehaviour.Opstaan, DogBehaviour.StaanKwispel, DogBehaviour.Aai, DogBehaviour.LiggenMoe };
    private static readonly string[] LoopingClips = { DogBehaviour.Slapen, DogBehaviour.StaanKwispel, DogBehaviour.Aai, DogBehaviour.LiggenMoe };

    private static bool PlaceDog(string file, Transform parent, RuntimeAnimatorController controller, GameObject tiredWhen, Transform tiredSpot)
    {
        var dog = Place(Woon + file, parent, DogPos, DogYaw);
        if (dog == null) return false;
        dog.name = file.Replace("Prop_", "");
        var anim = dog.GetComponent<Animator>();
        if (anim == null) anim = dog.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;

        // Aai-zone op de kop: klikbaar (desktop), grijp/hover (VR). Beweegt mee met de animatie.
        var head = dog.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Head");
        var zone = new GameObject("Aai_Zone");
        zone.transform.SetParent(head != null ? head : dog.transform, false);
        if (head == null) zone.transform.localPosition = new Vector3(0f, 0.45f, 0.35f);
        var col = zone.AddComponent<SphereCollider>();
        col.radius = 0.16f;
        var rb = zone.AddComponent<Rigidbody>();
        rb.isKinematic = true; rb.useGravity = false;
        zone.AddComponent<XRSimpleInteractable>();
        var click = zone.AddComponent<ClickableObject>();
        click.hint = "hond aaien";

        var b = dog.AddComponent<DogBehaviour>();
        b.petZone = click;
        b.tiredWhenActive = tiredWhen;
        b.tiredSpot = tiredSpot;
        return true;
    }

    /// <summary>
    /// Zet de lus-vlag op de juiste takes van beide honden-FBX's en maakt/werkt Hond.controller bij: één laag met de
    /// 6 animaties als states (standaard Slapen). DogBehaviour wisselt ertussen met CrossFade, zonder parameters.
    /// Beide honden delen de rig, dus de clips van Hond_Jong werken ook op Hond_Oud.
    /// </summary>
    private static RuntimeAnimatorController EnsureDogAnimations()
    {
        foreach (var f in new[] { "Prop_Hond_Jong", "Prop_Hond_Oud" })
        {
            var imp = AssetImporter.GetAtPath(Woon + f + ".fbx") as ModelImporter;
            if (imp == null) continue;
            var clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
            bool changed = imp.clipAnimations.Length == 0;
            foreach (var c in clips)
            {
                bool loop = LoopingClips.Contains(c.name);
                if (c.loopTime != loop) { c.loopTime = loop; changed = true; }
            }
            if (changed) { imp.clipAnimations = clips; imp.SaveAndReimport(); }
        }

        var source = AssetDatabase.LoadAllAssetsAtPath(Woon + "Prop_Hond_Jong.fbx").OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview")).ToDictionary(c => c.name);
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(DogController);
        if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(DogController);
        var sm = ctrl.layers[0].stateMachine;
        foreach (var name in DogClips)
        {
            var state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? sm.AddState(name);
            if (source.TryGetValue(name, out var clip)) state.motion = clip;
            else Debug.LogWarning("[KitchenPropsDresser] Hond: animatie ontbreekt: " + name);
            if (name == DogBehaviour.Slapen) sm.defaultState = state;
        }
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        return ctrl;
    }

    private const string OpenCurtainsPath = "Assets/Models/Kitchen/Generated/Prop_Gordijnen_Open.asset";
    /// <summary>Hoeveel elk paneel naar buiten schuift (m). Het raam is 1,4 m breed.</summary>
    private const float CurtainShift = 0.3f;

    /// <summary>
    /// Kopie van de gordijn-mesh met de panelen opengeschoven: panelen (onder de roede, y &lt; 1,51 m) schuiven
    /// CurtainShift naar buiten, de roede wordt even veel langer. Het origineel (FBX) blijft onaangeroerd.
    /// </summary>
    private static Mesh OpenCurtains(Mesh src)
    {
        const float rodY = 1.51f;
        float half = src.bounds.extents.x;
        var m = Object.Instantiate(src);
        m.name = "Prop_Gordijnen_Open";
        var v = m.vertices;
        for (int i = 0; i < v.Length; i++)
        {
            if (v[i].y < rodY) v[i].x += Mathf.Sign(v[i].x) * CurtainShift;
            else v[i].x *= (half + CurtainShift) / half;
        }
        m.vertices = v;
        m.RecalculateBounds();
        System.IO.Directory.CreateDirectory("Assets/Models/Kitchen/Generated");
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(OpenCurtainsPath);
        if (old != null) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); return old; }
        AssetDatabase.CreateAsset(m, OpenCurtainsPath);
        return m;
    }

    private const string CurtainMatPath = "Assets/Models/Kitchen/Generated/Mat_Gordijnen.mat";
    public static readonly Color CurtainTint = new Color(0.78f, 0.86f, 0.74f);

    private static Material CurtainMaterial(Material atlas)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(CurtainMatPath);
        if (mat == null)
        {
            mat = new Material(atlas) { name = "Mat_Gordijnen" };
            AssetDatabase.CreateAsset(mat, CurtainMatPath);
        }
        mat.SetColor("_BaseColor", CurtainTint);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject FindSet(string name)
    {
        var set = GameObject.Find("IRL_Kitchen_Set");
        if (set == null) return null;
        var t = set.transform.Find(name);
        return t != null ? t.gameObject : null;
    }
}
