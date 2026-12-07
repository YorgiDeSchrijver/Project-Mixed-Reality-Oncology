using Oncologie.IRL;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Oncologie → Richt keuken in (extra props): zet de Props_Neon-modellen in IRL_Kitchen.unity, onder
/// "Keuken_Extra_Props" (nooit onder IRL_Kitchen_Set, want die wordt bij "Bouw IRL-keuken" volledig herbouwd).
/// Opnieuw uitvoeren bouwt de groep opnieuw op vanuit de tabel hieronder; handmatige wijzigingen in de groep gaan dus verloren.
/// Daarna: Oncologie → Bouw keuken door de jaren, zodat Keuken_Tijdsprong dezelfde props krijgt.
///
/// Bewust NIET gebruikt (zie de bespreking in de PR):
///  Brievenbus (straatmeubilair, hoort niet in een keuken), Muurkalender (de tijdsprong bouwt al een eigen kalender),
///  Fotolijstje_A/B/C en Verjaardagskaart (lege fotovlakken: zonder echte foto ogen ze onaf; de keuken heeft al kaartjes),
///  Staalnameset (hoort in TestKitActivity, niet als decor).
/// </summary>
public static class KitchenPropsDresser
{
    private const string RootName = "Keuken_Extra_Props";
    private const string Dir = "Assets/Models/Kitchen/Props_Neon/";

    private enum Group { Always, BirthdayOnly, GreyOnly, NotGrey }

    // Coördinaten: zelfde wereldassen als IRLKitchenBuilder. Werkblad = y 0.92, tafel = y 0.76,
    // dressoir = y 0.85, vensterbank = y 0.93. Props kijken met hun voorkant naar +Z; "yaw" draait ze.
    private static readonly (string file, Group group, Vector3 pos, float yaw)[] Layout =
    {
        // ---- Keukenblok: een keuken waar elke dag gekookt wordt ----
        ("Prop_Afwasrek",          Group.Always,       new Vector3(-1.4f, 0.92f, 1.92f),    94f),  // naast de spoelbak
        ("Prop_Theedoek",          Group.Always,       new Vector3(-0.52f, 0.375f, 1.575f), 180f), // over de ovendeurgreep
        ("Prop_Koffiekan",         Group.Always,       new Vector3(0.9f, 0.92f, 1.93f),     200f), // onder het koffiezetapparaat
        ("Prop_Krant",             Group.Always,       new Vector3(1.14f, 0.92f, 1.79f),    -14f), // Luc's hoekje bij de koelkast
        ("Prop_Leesbril",          Group.Always,       new Vector3(1.17f, 0.938f, 1.76f),   23f),  //   … met zijn leesbril erop
        ("Prop_Fruitschaal_Vers",  Group.NotGrey,      new Vector3(-0.15f, 0.92f, 1.95f),   35f),  // tussen kookplaat en microgolf
        ("Prop_Fruitschaal_Oud",   Group.GreyOnly,     new Vector3(-0.15f, 0.92f, 1.95f),   35f),

        // ---- Raam: gordijnen, de radio op de vensterbank, een plant ----
        ("Prop_Gordijnen",         Group.Always,       new Vector3(-2.45f, 0.97f, 0.25f),   90f),
        ("Prop_Radio",             Group.Always,       new Vector3(-2.37f, 0.93f, 0.7f),    104f),
        ("Prop_Kamerplant_Gezond", Group.NotGrey,      new Vector3(-2.37f, 0.93f, -0.15f),  20f),
        ("Prop_Kamerplant_Verwelkt", Group.GreyOnly,   new Vector3(-2.37f, 0.93f, -0.15f),  20f),

        // ---- Dressoir: Marc's rouwkaartje krijgt gezelschap van de trofee van hun voetbalploeg ----
        ("Prop_Voetbaltrofee",     Group.Always,       new Vector3(-2.27f, 0.85f, -1.66f),  78f),
        ("Prop_Kamerplant_Gezond", Group.NotGrey,      new Vector3(-2.3f, 0.85f, -0.82f),   -40f),
        ("Prop_Kamerplant_Verwelkt", Group.GreyOnly,   new Vector3(-2.3f, 0.85f, -0.82f),   -40f),

        // ---- Bij de achterdeur: jas en pet aan de kapstok, schoenen eronder ----
        ("Prop_Kapstok",           Group.Always,       new Vector3(2.4f, 1.12f, -0.42f),    -90f),
        ("Prop_Schoenen",          Group.Always,       new Vector3(2.25f, 0f, -0.38f),      -110f),

        // ---- Het feest (verdwijnt samen met Set_Birthday) ----
        ("Prop_Gebaksbordjes",     Group.BirthdayOnly, new Vector3(-0.46f, 0.76f, -0.14f),  92f),
        ("Prop_Taartschep",        Group.BirthdayOnly, new Vector3(0.36f, 0.76f, -0.24f),   28f),
        ("Prop_MelkEnSuiker",      Group.BirthdayOnly, new Vector3(0.62f, 0.76f, -0.2f),    -8f),
        ("Prop_Slinger",           Group.BirthdayOnly, new Vector3(-2.46f, 2.24f, 0.25f),   90f),  // boven het raam
        ("Prop_Slinger",           Group.BirthdayOnly, new Vector3(2.46f, 2.18f, 0.3f),     -90f), // boven het schilderij
    };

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
        var groups = new Transform[4];
        string[] names = { "Altijd", "Alleen_Verjaardag", "Alleen_Slecht", "Niet_Slecht" };
        for (int i = 0; i < 4; i++)
        {
            groups[i] = new GameObject(names[i]).transform;
            groups[i].SetParent(root.transform, false);
        }

        int placed = 0;
        foreach (var (file, group, pos, yaw) in Layout)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + file + ".fbx");
            if (model == null) { Debug.LogWarning("[KitchenPropsDresser] Ontbreekt: " + file); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, groups[(int)group]);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (file == "Prop_Gordijnen")
            {
                // Zoals geleverd hangen de twee panelen bijna dicht (enkel een spleet licht): open ze naar opzij.
                var mf = go.GetComponentInChildren<MeshFilter>();
                if (mf != null) mf.sharedMesh = OpenCurtains(mf.sharedMesh);
                // Crème op een crème muur valt weg: zacht saliegroen linnen (past bij de stoelen)
                var rend = go.GetComponentInChildren<Renderer>();
                if (rend != null) rend.sharedMaterial = CurtainMaterial(rend.sharedMaterial);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                // klein spul werpt geen schaduw (goedkoper, en de zon door het raam geeft anders rare vlekjes)
                if (r.bounds.size.y < 0.3f) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            placed++;
        }

        // Meeschakelen met de verhaal-sets van de keuken
        var follower = root.AddComponent<PropSetFollower>();
        follower.setBirthday = FindSet("Set_Birthday");
        follower.setGrey = FindSet("Set_Grey");
        follower.birthdayOnly = groups[(int)Group.BirthdayOnly].gameObject;
        follower.greyOnly = groups[(int)Group.GreyOnly].gameObject;
        follower.notGrey = groups[(int)Group.NotGrey].gameObject;
        groups[(int)Group.GreyOnly].gameObject.SetActive(false); // de keuken start op het feest

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[KitchenPropsDresser] {placed} props geplaatst onder {RootName}. Draai nu 'Oncologie → Bouw keuken door de jaren'.");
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
