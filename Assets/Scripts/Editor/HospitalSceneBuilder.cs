using System.Collections.Generic;
using System.IO;
using System.Linq;
using Oncologie.Hospital;
using Oncologie.IRL;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Oncologie → Bouw ziekenhuiskamer: maakt de scène Assets/Scenes/Ziekenhuis.unity (opnieuw) aan.
/// Een eenvoudige eenpersoonskamer, 's nachts: één bed met Luc (hetzelfde model als in de keuken, gekopieerd uit
/// IRL_Kitchen), een hartmonitor, een raam met regen en onweer buiten, en de dokter met klembord.
///
/// - Speler-rigs (desktop + XR) en het EventSystem komen uit de keuken (die wordt niet gewijzigd).
/// - Klanken (regen, zoem, piep, vlakke lijn) worden als WAV geschreven naar Assets/Audio/Hospital (vervangbaar).
/// - Materialen in Assets/Materials/Hospital.
/// - De scène komt achteraan in Build Settings; SceneFlow laadt ze na de darm.
///
/// LET OP: opnieuw bouwen overschrijft de scène. Het dokter-model en de opname dus best ná het bouwen toevoegen,
/// of na elke herbouw opnieuw (sleep het model onder "Dokter", de opname in HospitalScene → Doctor Clip).
/// </summary>
public static class HospitalSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/Ziekenhuis.unity";
    private const string IrlPath = "Assets/Scenes/IRL_Kitchen.unity";
    private const string AudioDir = "Assets/Audio/Hospital";
    private const string MatDir = "Assets/Materials/Hospital";
    private const string VolumePath = "Assets/Settings/Hospital_Volume.asset";
    /// <summary>Gemodelleerde props (Blender, gedeeld kleurenatlas). Ontbreekt een model, dan valt de bouwer terug op blokjes.</summary>
    private const string PropDir = "Assets/Models/Hospital/Props_Hospital";
    private const string DoctorModelPath = "Assets/doctor-model-altered-v2/source/Doctor_altered_v2.fbx";
    private const string GeneratedDir = "Assets/Models/Hospital/Generated";
    // Hero-bed (Prop_Ziekenhuisbed_Hero): plat matrasdek op 0.63 m, scharnier van de rugsteun 0.22 m van het midden
    private const float HeroMattressTop = 0.63f, HeroHingeFromCenter = 0.22f, HeroHalfLength = 1.127f;
    /// <summary>Waar het infuusslangetje eindigt: Luc's rechterhand (gezet door BuildBed).</summary>
    // Opgeruimd: monitor links van het wandpaneel (niet ervoor), infuuspaal naast het hoofdeinde (niet onder het bed)
    private const float MonitorX = -1.15f;
    private static readonly Vector3 IvPos = new Vector3(-0.86f, 0f, 1.85f);
    private static Vector3 s_ivTarget = new Vector3(-0.47f, 0.86f, 1.35f);
    private const string ThunderWav = "Assets/Audio/Timeline/DeDraad_Thunder.wav";
    private const string DoctorWav = "Assets/Audio/Hospital/Doctor.wav";

    // Kamer (binnenmaten): x -2.2..2.2, z -2.6..2.6, hoogte 2.8. Het bed staat met het hoofdeinde tegen de achterwand (+z),
    // het raam zit in de rechterwand (+x), de deur in de voorwand (-z). De speler staat aan het voeteneinde.
    private const float HalfX = 2.2f, HalfZ = 2.6f, Height = 2.8f, Wall = 0.1f;
    private static readonly Vector2 WinZ = new Vector2(0.15f, 1.95f);   // past in het raammodel (2.0 x 1.44)
    private static readonly Vector2 WinY = new Vector2(0.88f, 2.24f);
    private const float LucFeetZ = 0.47f;
    private const float LucPivotY = 0.78f;  // voeten-pivot van Luc; zijn rug ligt ~0.12 lager op de matras (matras rust op het bedframe op 0.5 m)

    private static readonly Vector3 PlayerStart = new Vector3(-0.55f, 0f, -1.2f);
    private static readonly Vector3 DoctorPos = new Vector3(0.95f, 0f, 1.3f);

    [MenuItem("Oncologie/Bouw ziekenhuiskamer")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(MatDir);
        var clips = WriteAudio();
        var thunder = AssetDatabase.LoadAssetAtPath<AudioClip>(ThunderWav);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.skybox = null;
        // Het Quest-profiel (Performance URP Config) rekent enkel het hoofdlicht: de kamerverlichting komt dus van een
        // helder kamerlicht van bovenaf, een ruime trilight-ambient en een brandende plafondlamp (buiten blijft grijs/regen).
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.50f, 0.52f, 0.56f);
        RenderSettings.ambientEquatorColor = new Color(0.40f, 0.42f, 0.46f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.25f, 0.28f);
        RenderSettings.reflectionIntensity = 0.45f;
        RenderSettings.fog = false;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = new Color(0.03f, 0.035f, 0.05f);
        RenderSettings.fogDensity = 0.012f;

        // ---- Uit de keuken: rigs, EventSystem en Luc ----
        var irl = EditorSceneManager.OpenScene(IrlPath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        GameObject Copy(string name)
        {
            var src = irl.GetRootGameObjects().FirstOrDefault(g => g.name == name);
            if (src == null) { Debug.LogWarning($"Ziekenhuis: '{name}' niet gevonden in de keuken."); return null; }
            var c = Object.Instantiate(src);
            c.name = name;
            SceneManager.MoveGameObjectToScene(c, scene);
            return c;
        }
        var desktop = Copy("Test Player");
        var xr = Copy("XR Origin (XR Rig)");
        Copy("EventSystem");
        // De echte Luc (actief, Ready Player Me-model); de oude Scavenger-placeholder staat inactief in de keuken
        var srcLuc = irl.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LucCharacter>(true))
            .OrderByDescending(l => l.gameObject.activeInHierarchy).ThenByDescending(l => l.name == "Luc").FirstOrDefault();
        GameObject lucCopy = null;
        Vector3 lucScale = Vector3.one;
        if (srcLuc != null)
        {
            lucScale = srcLuc.transform.lossyScale;
            lucCopy = Object.Instantiate(srcLuc.gameObject);
            lucCopy.name = "Luc";
            lucCopy.SetActive(true);
            SceneManager.MoveGameObjectToScene(lucCopy, scene);
        }
        else Debug.LogWarning("Ziekenhuis: Luc (LucCharacter) niet gevonden in de keuken.");
        EditorSceneManager.CloseScene(irl, true);

        var root = new GameObject("Ziekenhuiskamer").transform;
        var start = new GameObject("PlayerStart").transform;
        start.SetParent(root, false);
        start.position = PlayerStart;
        var look = new Vector3(0.25f, 0f, 1.2f) - PlayerStart;
        start.rotation = Quaternion.LookRotation(new Vector3(look.x, 0f, look.z));

        BuildRoom(root);
        BuildWindow(root, out var sky, out var rainPos);
        var bed = BuildBed(root, lucCopy, lucScale, out var blanket);
        var monitor = BuildMonitor(root, clips);
        BuildProps(root);
        var doctor = BuildDoctor(root, out var placeholder, out var voice);
        var lights = BuildLights(root);

        // ---- Regie ----
        var mgr = new GameObject("Ziekenhuis_Regie");
        var rig = mgr.AddComponent<PlayerRigSelector>();
        rig.desktopPlayer = desktop; rig.xrRig = xr; rig.startPoint = start;
        var hs = mgr.AddComponent<HospitalScene>();
        hs.doctor = doctor; hs.doctorPlaceholder = placeholder; hs.doctorVoice = voice;
        hs.luc = lucCopy != null ? lucCopy.transform : null;
        hs.blanket = blanket;
        hs.monitor = monitor;
        hs.sky = sky;
        hs.lightning = lights;
        hs.rainClip = clips[HospitalSynth.Sound.Rain];
        hs.humClip = clips[HospitalSynth.Sound.Hum];
        hs.thunderClip = thunder;
        hs.doctorClip = AssetDatabase.LoadAssetAtPath<AudioClip>(DoctorWav);
        // Rustige, ingetogen achtergrond zodat de stem van de dokter altijd helder en verstaanbaar blijft
        hs.rainSource = Source("Geluid_Regen_Raam", root, rainPos, 0.20f, 0.85f, 1.2f, 14f);
        hs.rainBedSource = Source("Geluid_Regen_Bed", root, Vector3.up * 1.6f, 0.04f, 0f);
        hs.humSource = Source("Geluid_Ventilatie", root, new Vector3(0f, 2.6f, 0f), 0.025f, 0f);
        hs.thunderSource = Source("Geluid_Donder", root, rainPos + Vector3.right * 3f, 0.35f, 0.35f, 3f, 40f);

        // Kleine kamer: korte galm
        var rev = new GameObject("Galm").AddComponent<AudioReverbZone>();
        rev.transform.SetParent(root, false);
        rev.reverbPreset = AudioReverbPreset.Room;
        rev.minDistance = 4f; rev.maxDistance = 8f;

        var vol = new GameObject("PostProcess").AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = VolumeProfileAsset();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings(ScenePath);
        Selection.activeGameObject = doctor.gameObject;
        Debug.Log("Ziekenhuiskamer gebouwd: " + ScenePath + ". Sleep het dokter-model onder 'Dokter' en de opname in Ziekenhuis_Regie → HospitalScene → Doctor Clip.");
    }

    // =====================================================================
    // Kamer
    // =====================================================================

    private static void BuildRoom(Transform root)
    {
        var p = Group("Kamer", root);
        var floor = Lit("Vloer", new Color(0.42f, 0.47f, 0.46f), 0.35f);
        var wall = Lit("Muur", new Color(0.66f, 0.71f, 0.68f), 0.15f);
        var ceiling = Lit("Plafond", new Color(0.78f, 0.79f, 0.78f), 0.05f);
        var rail = Lit("Muurlijst", new Color(0.45f, 0.62f, 0.6f), 0.4f);

        Box("Vloer", p, new Vector3(0f, -0.05f, 0f), new Vector3(HalfX * 2 + 0.4f, 0.1f, HalfZ * 2 + 0.4f), floor, true);
        Box("Plafond", p, new Vector3(0f, Height + 0.05f, 0f), new Vector3(HalfX * 2 + 0.4f, 0.1f, HalfZ * 2 + 0.4f), ceiling);

        float wx = HalfX + Wall / 2, wz = HalfZ + Wall / 2;
        Box("Muur_Achter", p, new Vector3(0f, Height / 2, wz), new Vector3(HalfX * 2 + 0.2f, Height, Wall), wall, true);
        Box("Muur_Voor", p, new Vector3(0f, Height / 2, -wz), new Vector3(HalfX * 2 + 0.2f, Height, Wall), wall, true);
        Box("Muur_Links", p, new Vector3(-wx, Height / 2, 0f), new Vector3(Wall, Height, HalfZ * 2), wall, true);

        // Rechtermuur met raamopening
        float zc(float a, float b) => (a + b) / 2;
        Box("Muur_Rechts_Onder", p, new Vector3(wx, WinY.x / 2, 0f), new Vector3(Wall, WinY.x, HalfZ * 2), wall, true);
        Box("Muur_Rechts_Boven", p, new Vector3(wx, zc(WinY.y, Height), 0f), new Vector3(Wall, Height - WinY.y, HalfZ * 2), wall, true);
        Box("Muur_Rechts_Voor", p, new Vector3(wx, zc(WinY.x, WinY.y), zc(-HalfZ, WinZ.x)), new Vector3(Wall, WinY.y - WinY.x, WinZ.x + HalfZ), wall, true);
        Box("Muur_Rechts_Achter", p, new Vector3(wx, zc(WinY.x, WinY.y), zc(WinZ.y, HalfZ)), new Vector3(Wall, WinY.y - WinY.x, HalfZ - WinZ.y), wall, true);

        // Stootlijst zoals in een ziekenhuisgang (links en voor)
        Box("Stootlijst_Links", p, new Vector3(-HalfX + 0.015f, 0.95f, 0f), new Vector3(0.03f, 0.12f, HalfZ * 2), rail);
        Box("Stootlijst_Voor", p, new Vector3(0f, 0.95f, -HalfZ + 0.015f), new Vector3(HalfX * 2, 0.12f, 0.03f), rail);
        // Plinten
        var plint = Lit("Plint", new Color(0.3f, 0.34f, 0.34f), 0.3f);
        Box("Plint_Links", p, new Vector3(-HalfX + 0.01f, 0.05f, 0f), new Vector3(0.02f, 0.1f, HalfZ * 2), plint);
        Box("Plint_Voor", p, new Vector3(0f, 0.05f, -HalfZ + 0.01f), new Vector3(HalfX * 2, 0.1f, 0.02f), plint);
        Box("Plint_Achter", p, new Vector3(0f, 0.05f, HalfZ - 0.01f), new Vector3(HalfX * 2, 0.1f, 0.02f), plint);

        // Plafondlamp (aan: zacht klinisch wit ziekenhuislicht)
        var lampOn = Emissive("Lamp_Aan", new Color(0.96f, 0.98f, 1f), 1.8f);
        var lampModel = Model("Plafondlamp", p, new Vector3(0f, Height - 0.048f, 0.2f), Quaternion.identity);
        if (lampModel != null) SwapMaterial(lampModel, "Mat_Plafondlamp_Vlak", lampOn);
        else Box("Plafondlamp", p, new Vector3(0f, Height - 0.02f, 0.2f), new Vector3(1.2f, 0.04f, 0.6f), lampOn);

        // Deur met een smal raampje naar de (verlichte) gang en een streep licht eronder
        var door = Lit("Deur", new Color(0.62f, 0.55f, 0.45f), 0.35f);
        var frame = Lit("Deurlijst", new Color(0.8f, 0.8f, 0.78f), 0.4f);
        var dz = -HalfZ + 0.02f;
        var gang = Emissive("Ganglicht", new Color(1f, 0.86f, 0.62f), 1.6f);
        var doorModel = Model("Ziekenhuisdeur", p, new Vector3(1.3f, 0f, -HalfZ + 0.073f), Quaternion.identity);
        if (doorModel != null) SwapMaterial(doorModel, "Mat_Ganglicht", gang);
        else
        {
        Box("Deur", p, new Vector3(1.3f, 1.05f, dz), new Vector3(1.0f, 2.1f, 0.04f), door);
        Box("Deurlijst_L", p, new Vector3(0.77f, 1.08f, dz), new Vector3(0.06f, 2.16f, 0.06f), frame);
        Box("Deurlijst_R", p, new Vector3(1.83f, 1.08f, dz), new Vector3(0.06f, 2.16f, 0.06f), frame);
        Box("Deurlijst_Boven", p, new Vector3(1.3f, 2.16f, dz), new Vector3(1.12f, 0.06f, 0.06f), frame);
        Box("Deur_Raampje", p, new Vector3(1.55f, 1.45f, dz + 0.025f), new Vector3(0.14f, 0.6f, 0.01f), gang);
        Box("Deurklink", p, new Vector3(0.92f, 1.0f, dz + 0.05f), new Vector3(0.14f, 0.025f, 0.03f), Lit("Metaal", new Color(0.7f, 0.72f, 0.74f), 0.8f, 0.9f));
        }
        Box("Lichtstreep_Onder_Deur", p, new Vector3(1.3f, 0.003f, dz + 0.08f), new Vector3(0.9f, 0.004f, 0.06f), gang);

        // Medisch paneel achter het bed (zuurstof, stopcontacten, bedlampje)
        var bedLamp = Emissive("Bedlamp", new Color(1f, 0.82f, 0.6f), 1.1f);
        var wallPanel = Model("Wandpaneel", p, new Vector3(0f, 1.38f, HalfZ - 0.076f), Quaternion.Euler(0f, 180f, 0f));
        if (wallPanel != null) { SwapMaterial(wallPanel, "Mat_Bedlamp_Gloed", bedLamp); return; }
        var panel = Lit("Wandpaneel", new Color(0.85f, 0.84f, 0.8f), 0.4f);
        Box("Wandpaneel", p, new Vector3(0f, 1.55f, HalfZ - 0.04f), new Vector3(1.8f, 0.22f, 0.08f), panel);
        var knob = Lit("Aansluiting", new Color(0.25f, 0.45f, 0.75f), 0.5f);
        for (int i = 0; i < 4; i++) Box("Aansluiting_" + i, p, new Vector3(-0.6f + i * 0.17f, 1.55f, HalfZ - 0.085f), new Vector3(0.07f, 0.07f, 0.02f), i == 0 ? Lit("Zuurstof", new Color(0.95f, 0.95f, 0.95f), 0.5f) : knob);
        Box("Bedlampje", p, new Vector3(0.45f, 1.85f, HalfZ - 0.06f), new Vector3(0.7f, 0.05f, 0.08f), bedLamp);
    }

    private static void BuildWindow(Transform root, out Renderer sky, out Vector3 rainPos)
    {
        var p = Group("Raam", root);
        var white = Lit("Raamkozijn", new Color(0.86f, 0.87f, 0.86f), 0.45f);
        float x = HalfX + 0.02f, zc = (WinZ.x + WinZ.y) / 2, yc = (WinY.x + WinY.y) / 2;
        float w = WinZ.y - WinZ.x, h = WinY.y - WinY.x;
        // Kozijn, vensterbank en half neergelaten lamellen als model; anders blokjes
        var winModel = Model("Ziekenhuisraam", p, new Vector3(HalfX + 0.04f, yc - 0.72f, zc), Quaternion.Euler(0f, -90f, 0f));
        if (winModel == null)
        {
        Box("Kozijn_Onder", p, new Vector3(x, WinY.x, zc), new Vector3(0.14f, 0.06f, w + 0.06f), white);
        Box("Kozijn_Boven", p, new Vector3(x, WinY.y, zc), new Vector3(0.14f, 0.06f, w + 0.06f), white);
        Box("Kozijn_Voor", p, new Vector3(x, yc, WinZ.x), new Vector3(0.14f, h, 0.06f), white);
        Box("Kozijn_Achter", p, new Vector3(x, yc, WinZ.y), new Vector3(0.14f, h, 0.06f), white);
        Box("Kozijn_Midden", p, new Vector3(x, yc, zc), new Vector3(0.1f, h, 0.04f), white);
        Box("Vensterbank", p, new Vector3(HalfX - 0.08f, WinY.x - 0.02f, zc), new Vector3(0.22f, 0.04f, w + 0.2f), white);
        }

        var glass = Unlit("Glas", new Color(0.3f, 0.36f, 0.48f, 0.035f), true);
        var g = Quad("Glas", p, new Vector3(x + 0.02f, yc, zc), new Vector2(w, h), Quaternion.LookRotation(Vector3.right), glass);
        g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // Lamellen half neergelaten: ze maken strepen in het maanlicht
        if (winModel == null)
        {
        var slat = Lit("Lamel", new Color(0.8f, 0.8f, 0.78f), 0.3f);
        for (int i = 0; i < 9; i++)
        {
            float y = WinY.y - 0.06f - i * 0.055f;
            Box("Lamel_" + i, p, new Vector3(HalfX - 0.06f, y, zc), new Vector3(0.05f, 0.006f, w - 0.04f), slat, false, new Vector3(0f, 0f, -25f));
        }
        Box("Lamellen_Kop", p, new Vector3(HalfX - 0.06f, WinY.y - 0.02f, zc), new Vector3(0.07f, 0.04f, w), white);
        }

        // Buiten: grijze, regenachtige lucht met donkere gebouwen in de verte en verlichte ramen (Unlit zodat het kamerlicht buiten niet verlicht)
        var skyMat = Unlit("Nachthemel", new Color(0.18f, 0.21f, 0.25f, 1f), false);
        var skyGo = Quad("Nachthemel", p, new Vector3(16f, 2f, zc), new Vector2(44f, 26f), Quaternion.LookRotation(Vector3.right), skyMat);
        sky = skyGo.GetComponent<Renderer>();
        sky.shadowCastingMode = ShadowCastingMode.Off;
        var bld = Unlit("Gebouw", new Color(0.09f, 0.105f, 0.125f, 1f), false);
        var bldNear = Unlit("Gebouw_Dichtbij", new Color(0.13f, 0.15f, 0.18f, 1f), false);
        var lit = Unlit("Raam_Ver", new Color(0.75f, 0.58f, 0.32f, 1f), false);
        var litCold = Unlit("Raam_Ver_Koud", new Color(0.42f, 0.5f, 0.62f, 1f), false);
        var rng = new System.Random(58);
        // Dichtbij: drie gemodelleerde gebouwen (ziekenhuisvleugel, stadsblok, toren), gevel naar het raam.
        // Hun gevels en raammaterialen zijn unlit zodat ze buiten donker en grijs blijven ondanks het heldere licht in de kamer.
        var litSoft = Unlit("Raam_Ver_Zacht", new Color(0.62f, 0.56f, 0.44f, 1f), false);
        bool anyNear = false;
        foreach (var (file, dz) in new[] { ("Gebouw_Ziekenhuisvleugel", -5.8f), ("Gebouw_Middel", 0.3f), ("Gebouw_Hoog", 5.6f) })
        {
            var bm = Model(file, p, new Vector3(7.8f, -8f, zc + dz), Quaternion.Euler(0f, -90f, 0f));
            if (bm == null) continue;
            anyNear = true;
            SwapMaterial(bm, "Mat_Props_Neon_Atlas", bldNear);
            SwapMaterial(bm, "Mat_Raam_Gloed_Warm", lit);
            SwapMaterial(bm, "Mat_Raam_Gloed_Koud", litCold);
            SwapMaterial(bm, "Mat_Raam_Gloed_Zacht", litSoft);
            foreach (var r in bm.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        }
        // Verder weg (of als de modellen ontbreken: op de plek van de modellen) een blokjes-skyline met verlichte ramen
        float farX = anyNear ? 12.5f : 6.5f, farH = anyNear ? 4f : 3.2f;
        float zPos = zc - 13f;
        int b = 0;
        while (zPos < zc + 13f)
        {
            float bw = 1.2f + (float)rng.NextDouble() * 2.2f, bh = 0.5f + (float)rng.NextDouble() * farH;
            float bx = farX + (float)rng.NextDouble() * 1.5f;
            Box("Gebouw_" + b, p, new Vector3(bx, -6f + (6f + bh) / 2f, zPos + bw / 2), new Vector3(1.5f, 6f + bh, bw), bld);
            for (int k = 0; k < 6; k++)
            {
                if (rng.NextDouble() < 0.45) continue;
                float wy = -1.2f + (float)rng.NextDouble() * (bh + 1f), wzp = zPos + 0.2f + (float)rng.NextDouble() * (bw - 0.4f);
                if (wy > bh - 0.2f) continue;
                Quad("Raam_" + b + "_" + k, p, new Vector3(bx - 0.76f, wy, wzp), anyNear ? new Vector2(0.3f, 0.4f) : new Vector2(0.18f, 0.24f), Quaternion.LookRotation(Vector3.right), rng.NextDouble() < 0.7 ? lit : litCold)
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            zPos += bw + 0.2f + (float)rng.NextDouble() * 0.8f;
            b++;
        }

        // Regen
        rainPos = new Vector3(HalfX - 0.1f, 1.5f, zc);
        Rain(p, new Vector3(4.2f, 5.5f, zc), new Vector3(3.4f, 0.1f, 10f), 1300, 0.4f);
        Rain(p, new Vector3(2.75f, 3.2f, zc), new Vector3(0.7f, 0.1f, 2.6f), 260, 0.75f);
    }

    private static void Rain(Transform parent, Vector3 pos, Vector3 area, float rate, float alpha)
    {
        var go = new GameObject("Regen");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 5f; main.loop = true; main.prewarm = true;
        main.startLifetime = 0.8f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.016f);
        main.startColor = new Color(0.62f, 0.7f, 0.85f, alpha);
        main.maxParticles = 3000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = rate;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = area;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.6f, -0.3f);
        vel.y = new ParticleSystem.MinMaxCurve(-11f, -9f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.045f;
        r.lengthScale = 1f;
        r.sharedMaterial = RainMaterial();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private static Material RainMaterial()
    {
        string path = MatDir + "/M_Hosp_Regen.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f); // additief
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(m);
        return m;
    }

    // =====================================================================
    // Bed met Luc
    // =====================================================================

    private static GameObject BuildBed(Transform root, GameObject luc, Vector3 lucScale, out Transform blanket)
    {
        var p = Group("Ziekenhuisbed", root);
        var metal = Lit("Bed_Metaal", new Color(0.72f, 0.74f, 0.76f), 0.7f, 0.85f);
        var plastic = Lit("Bed_Kunststof", new Color(0.84f, 0.82f, 0.77f), 0.45f);
        var dark = Lit("Bed_Wiel", new Color(0.1f, 0.1f, 0.1f), 0.3f);
        var mattress = Lit("Matras", new Color(0.62f, 0.7f, 0.76f), 0.2f);
        var sheet = Lit("Laken", new Color(0.9f, 0.92f, 0.93f), 0.1f);
        var duvet = Lit("Deken", new Color(0.66f, 0.76f, 0.84f), 0.12f);

        float foot = LucFeetZ - 0.25f, head = HalfZ - 0.12f, len = head - foot, zc = (foot + head) / 2;
        // 1) Hero-bed: frame, matras, kussen en deken zijn op Luc's maten gemaakt. Luc wordt op het matras gelegd,
        //    met zijn onderrug op het scharnier van de rugsteun.
        float heroZ = HalfZ - 0.06f - HeroHalfLength;
        var hero = Model("Ziekenhuisbed_Hero", p, new Vector3(0f, 0f, heroZ), Quaternion.Euler(0f, 180f, 0f));
        // 2) Anders: het eenvoudige bedframe, met onze eigen matras en deken.
        GameObject frameModel = hero != null ? null : Model("Ziekenhuisbed", p, new Vector3(0f, 0f, HalfZ - 0.06f - 1.11f), Quaternion.Euler(0f, 180f, 0f));
        if (hero != null) { }
        else if (frameModel != null)
            foreach (var part in new[] { "Bed_Matras", "Deken_Adem", "Deken_Benen" })
            {
                var t = frameModel.transform.Find(part);
                if (t != null) { t.gameObject.SetActive(false); t.name += " (model, uit)"; }
            }
        else
        {
        // 3) Blokjes. Onderstel
        Box("Onderstel", p, new Vector3(0f, 0.38f, zc), new Vector3(0.9f, 0.08f, len - 0.1f), metal);
        Box("Onderstel_Kap", p, new Vector3(0f, 0.25f, zc), new Vector3(0.6f, 0.18f, len * 0.6f), plastic);
        foreach (var sx in new[] { -0.38f, 0.38f })
            foreach (var sz in new[] { foot + 0.1f, head - 0.1f })
            {
                Cyl("Poot", p, new Vector3(sx, 0.2f, sz), 0.025f, 0.36f, metal);
                Cyl("Wiel", p, new Vector3(sx, 0.05f, sz), 0.05f, 0.04f, dark, new Vector3(0f, 0f, 90f));
            }
        Box("Hoofdeinde", p, new Vector3(0f, 0.85f, head + 0.02f), new Vector3(0.98f, 0.7f, 0.05f), plastic, true);
        Box("Voeteneinde", p, new Vector3(0f, 0.68f, foot - 0.02f), new Vector3(0.98f, 0.46f, 0.05f), plastic, true);
        // Bedhek aan de raamkant (de kant van de dokter); aan de kant van de speler is het neergelaten
        Box("Bedhek_Raam", p, new Vector3(0.49f, 0.88f, head - 0.55f), new Vector3(0.03f, 0.03f, 0.9f), metal);
        Box("Bedhek_Raam_Onder", p, new Vector3(0.49f, 0.74f, head - 0.55f), new Vector3(0.03f, 0.03f, 0.9f), metal);
        Box("Bedhek_Links_Neer", p, new Vector3(-0.49f, 0.5f, head - 0.55f), new Vector3(0.03f, 0.03f, 0.9f), metal);
        }
        // Botsvolume zodat je niet door het bed loopt
        var col = new GameObject("Bed_Collider").AddComponent<BoxCollider>();
        col.transform.SetParent(p, false);
        col.center = new Vector3(0f, 0.5f, zc); col.size = new Vector3(1f, 1f, len);

        // Matras, Luc, kussen en deken: het bed staat in "zit-stand" (rugsteun omhoog), zodat je Luc's gezicht ziet
        // vanaf het voeteneinde. Luc zelf plooit mee in de onderrug (Spine-bot), de rest volgt zijn botten.
        var deck = new GameObject("Bed_Matras").transform;
        deck.SetParent(p, false);
        deck.position = new Vector3(0f, LucPivotY, LucFeetZ);
        const float back = -0.12f; // rug t.o.v. de lijn door Luc's voeten-pivot
        Vector3 spineLocal = new Vector3(0f, 0f, 1.02f);
        Transform rest = null, breath = null;

        if (luc != null)
        {
            // Hetzelfde model als in de keuken, plat op de rug: kop naar het hoofdeinde, gezicht naar boven
            luc.transform.SetParent(deck, false);
            luc.transform.localPosition = Vector3.zero;
            luc.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            luc.transform.localScale = lucScale;
            foreach (var mb in luc.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (var c in luc.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var rb in luc.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            var anim = luc.GetComponent<Animator>();
            // Geen staande keukenpose: de animator gaat uit, de houding wordt in de botten bewaard
            if (anim != null && anim.isHuman)
            {
                anim.applyRootMotion = false;
                anim.Rebind();
                var spine = anim.GetBoneTransform(HumanBodyBones.Spine);
                if (spine != null) spineLocal = deck.InverseTransformPoint(spine.position);
                rest = RaiseBackrest(deck, spineLocal);
                if (spine != null) BendSpine(anim, deck);
                LayArms(anim, deck, rest);
                anim.enabled = false;
            }
            HospitalLook(luc);
        }
        if (rest == null) rest = RaiseBackrest(deck, spineLocal);

        if (hero != null)
        {
            // Luc's rug op het matrasdek, zijn onderrug (Spine-bot) boven het scharnier van de rugsteun
            float hingeZ = heroZ + HeroHingeFromCenter;
            deck.position = new Vector3(0f, HeroMattressTop - back, hingeZ - spineLocal.z);
            IvTargetFromLuc(luc);
            // Ademende deken: Deken_Adem schaalt rond zijn onderkant (en niet rond de vloer, waar de pivot van het model ligt)
            PrefabUtility.UnpackPrefabInstance(hero, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var adem = hero.transform.Find("Deken_Adem");
            if (adem != null)
            {
                var r = adem.GetComponent<Renderer>();
                var pivot = new GameObject("Deken_Adem_Pivot").transform;
                pivot.SetParent(hero.transform, false);
                pivot.position = new Vector3(r.bounds.center.x, HeroMattressTop, r.bounds.center.z);
                adem.SetParent(pivot, true);
                blanket = pivot;
            }
            else blanket = null;
            return p.gameObject;
        }

        // Matras: beendeel plat, rugdeel mee omhoog
        // (begint 10 cm voorbij de voeten: verder steekt hij door het voeteneinde van het bedframe)
        float legLen = spineLocal.z + 0.10f;
        Box("Matras_Benen", deck, new Vector3(0f, back - 0.08f, legLen / 2 - 0.10f), new Vector3(0.88f, 0.16f, legLen), mattress, false, null, true);
        Box("Laken_Benen", deck, new Vector3(0f, back + 0.002f, legLen / 2 - 0.10f), new Vector3(0.9f, 0.006f, legLen), sheet, false, null, true);
        float backY = back - spineLocal.y;
        Box("Matras_Rug", rest, new Vector3(0f, backY - 0.08f, 0.45f), new Vector3(0.88f, 0.16f, 0.98f), mattress, false, null, true);
        Box("Laken_Rug", rest, new Vector3(0f, backY + 0.002f, 0.45f), new Vector3(0.9f, 0.006f, 0.98f), sheet, false, null, true);
        Box("Kussen", rest, new Vector3(0f, backY + 0.03f, 0.74f), new Vector3(0.6f, 0.12f, 0.4f), sheet, false, new Vector3(-8f, 0f, 0f), true);

        // Deken: over de benen (met een tentje over de voeten) en over de buik tot onder de borst
        Box("Deken_Benen", deck, new Vector3(0f, 0.005f, (spineLocal.z - 0.08f) / 2), new Vector3(0.96f, 0.25f, spineLocal.z + 0.1f), duvet, false, null, true);
        Box("Deken_Voeten", deck, new Vector3(0f, 0.06f, 0.08f), new Vector3(0.96f, 0.36f, 0.34f), duvet, false, null, true);
        Box("Deken_Rand_L", deck, new Vector3(-0.48f, -0.14f, (spineLocal.z - 0.08f) / 2), new Vector3(0.03f, 0.28f, spineLocal.z + 0.1f), duvet, false, null, true);
        Box("Deken_Rand_R", deck, new Vector3(0.48f, -0.14f, (spineLocal.z - 0.08f) / 2), new Vector3(0.03f, 0.28f, spineLocal.z + 0.1f), duvet, false, null, true);
        breath = new GameObject("Deken_Adem").transform;
        breath.SetParent(rest, false);
        breath.localPosition = new Vector3(0f, backY, 0f);
        Box("Deken_Buik", breath, new Vector3(0f, 0.13f, 0.06f), new Vector3(0.96f, 0.26f, 0.36f), duvet, false, null, true);
        Cyl("Laken_Omslag", breath, new Vector3(0f, 0.25f, 0.24f), 0.035f, 0.96f, sheet, new Vector3(0f, 0f, 90f), true);
        blanket = breath;
        IvTargetFromLuc(luc);
        return p.gameObject;
    }

    /// <summary>Het infuus gaat naar Luc's rechterhand (de kant van de infuuspaal).</summary>
    private static void IvTargetFromLuc(GameObject luc)
    {
        var anim = luc != null ? luc.GetComponent<Animator>() : null;
        var hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (hand != null) s_ivTarget = hand.position + Vector3.up * 0.03f;
    }

    private const float BackrestAngle = 32f;

    /// <summary>Scharnierpunt van de rugsteun = Luc's onderrug; alles op de rugsteun kantelt mee omhoog.</summary>
    private static Transform RaiseBackrest(Transform deck, Vector3 spineLocal)
    {
        var rest = deck.Find("Rugsteun");
        if (rest != null) return rest;
        rest = new GameObject("Rugsteun").transform;
        rest.SetParent(deck, false);
        rest.localPosition = new Vector3(0f, spineLocal.y, spineLocal.z);
        rest.localRotation = Quaternion.Euler(-BackrestAngle, 0f, 0f);
        return rest;
    }

    /// <summary>Plooit Luc in de onderrug zodat zijn bovenlichaam op de rugsteun ligt.</summary>
    private static void BendSpine(Animator anim, Transform deck)
    {
        var spine = anim.GetBoneTransform(HumanBodyBones.Spine);
        var head = anim.GetBoneTransform(HumanBodyBones.Head);
        float before = deck.InverseTransformPoint(head.position).y;
        var start = spine.rotation;
        spine.rotation = Quaternion.AngleAxis(BackrestAngle, deck.right) * start;
        if (deck.InverseTransformPoint(head.position).y < before) spine.rotation = Quaternion.AngleAxis(-BackrestAngle, deck.right) * start;
    }

    /// <summary>Legt de armen gestrekt langs het lichaam (bovenarm langs de romp, onderarm naar de heupen).</summary>
    private static void LayArms(Animator anim, Transform deck, Transform rest)
    {
        Vector3 torsoDown = -rest.forward, legs = -deck.forward, right = deck.right, front = rest.up;
        void Point(HumanBodyBones bone, HumanBodyBones child, Vector3 dir)
        {
            var a = anim.GetBoneTransform(bone); var b = anim.GetBoneTransform(child);
            if (a == null || b == null) return;
            a.rotation = Quaternion.FromToRotation(b.position - a.position, dir) * a.rotation;
        }
        foreach (var side in new[] { -1f, 1f })
        {
            bool left = side < 0f;
            // Luc kijkt naar boven met zijn hoofd naar +z: zijn linkerhand ligt aan de kant van wereld +x of -x,
            // afhankelijk van het model; we zoeken het gewoon op.
            var upper = anim.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            if (upper == null) continue;
            float s = Mathf.Sign(Vector3.Dot(upper.position - deck.position, right));
            Point(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
                  (torsoDown + right * s * 0.22f - front * 0.05f).normalized);
            Point(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand,
                  (legs + right * s * 0.1f - Vector3.up * 0.06f).normalized);
        }
    }

    /// <summary>Ziekenhuislook: hemd i.p.v. trui, bril af, ogen dicht (eigen materiaal, de keuken blijft ongewijzigd).</summary>
    private static void HospitalLook(GameObject luc)
    {
        var gown = Lit("Ziekenhuishemd", new Color(0.66f, 0.76f, 0.84f), 0.15f);
        foreach (var r in luc.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name.Contains("Glasses")) r.enabled = false;
            else if (r.name.Contains("Outfit_Top")) r.sharedMaterial = gown;
        }
        CloseEyes(luc);
    }

    /// <summary>Ogen dicht als het model er blendshapes voor heeft (Ready Player Me: eyesClosed / eyeBlink_L/R).</summary>
    private static void CloseEyes(GameObject luc)
    {
        foreach (var smr in luc.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mesh = smr.sharedMesh;
            if (mesh == null) continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string n = mesh.GetBlendShapeName(i).ToLowerInvariant();
                if (n.Contains("eyesclosed") || n.Contains("eyeblink")) smr.SetBlendShapeWeight(i, 100f);
            }
        }
    }

    // =====================================================================
    // Monitor, infuus, meubels
    // =====================================================================

    private static HeartMonitor BuildMonitor(Transform root, Dictionary<HospitalSynth.Sound, AudioClip> clips)
    {
        var p = Group("Hartmonitor", root);
        var housing = Lit("Monitor_Behuizing", new Color(0.82f, 0.82f, 0.8f), 0.45f);
        var metal = Lit("Metaal", new Color(0.7f, 0.72f, 0.74f), 0.8f, 0.9f);
        var pos = new Vector3(MonitorX, 1.42f, HalfZ - 0.35f);
        var face = pos - (PlayerStart + Vector3.up * 1.6f); face.y *= 0.4f;
        var rot = Quaternion.LookRotation(face);

        var screenMat = Unlit("Monitor_Scherm", new Color(0.015f, 0.025f, 0.03f, 1f), false);
        Vector3 screenPos;
        // Gemodelleerde monitor: het scherm (materiaalslot Mat_Monitor_Scherm) komt precies op 'pos', naar de speler
        // Het model hangt aan een eigen muurarm: recht van de muur af (de speler staat er bijna recht voor),
        // met de muurplaat plat tegen de muur
        var model = Model("Hartmonitor", p, pos, Quaternion.Euler(0f, 180f, 0f));
        if (model != null && ScreenCenter(model, "Mat_Monitor_Scherm", out var screenWorld))
        {
            rot = Quaternion.identity;
            model.transform.position += pos - screenWorld;
            float back = model.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.z);
            var toWall = new Vector3(0f, 0f, HalfZ - 0.003f - back);
            model.transform.position += toWall;
            pos += toWall;
            SwapMaterial(model, "Mat_Monitor_Scherm", screenMat);
            screenPos = pos + rot * new Vector3(0f, 0f, -0.003f);
        }
        else
        {
            if (model != null) Object.DestroyImmediate(model);
            Box("Monitor_Arm", p, new Vector3(MonitorX, 1.42f, HalfZ - 0.17f), new Vector3(0.05f, 0.05f, 0.3f), metal);
            var body = Box("Monitor", p, pos, new Vector3(0.44f, 0.32f, 0.09f), housing);
            body.transform.rotation = rot;
            var screen = Quad("Scherm", body.transform, Vector3.zero, Vector2.one, Quaternion.identity, screenMat);
            screen.transform.SetParent(p, true);
            screen.transform.SetPositionAndRotation(pos + rot * new Vector3(0f, 0.01f, -0.047f), rot);
            screen.transform.localScale = new Vector3(0.36f, 0.24f, 1f);
            screenPos = screen.transform.position;
        }
        // HeartMonitor op een kind zonder schaal, zodat lijn en tekst in meters werken
        var anchor = new GameObject("Monitor_Weergave").transform;
        anchor.SetParent(p, false);
        anchor.SetPositionAndRotation(screenPos, rot);
        var hm = anchor.gameObject.AddComponent<HeartMonitor>();
        hm.screenSize = new Vector2(0.36f, 0.24f);
        hm.beepClip = clips[HospitalSynth.Sound.Beep];
        hm.flatlineClip = clips[HospitalSynth.Sound.Flatline];
        hm.source = Source("Geluid_Monitor", p, pos, 0.4f, 0.9f, 0.6f, 9f);
        return hm;
    }

    private static void BuildProps(Transform root)
    {
        var p = Group("Meubels", root);
        var metal = Lit("Metaal", new Color(0.7f, 0.72f, 0.74f), 0.8f, 0.9f);
        var wood = Lit("Hout_Licht", new Color(0.62f, 0.5f, 0.38f), 0.35f);
        var plastic = Lit("Bed_Kunststof", new Color(0.84f, 0.82f, 0.77f), 0.45f);
        var seat = Lit("Stoel_Kussen", new Color(0.3f, 0.42f, 0.5f), 0.25f);

        // Infuuspaal (met zak en pomp in het model); ons slangetje loopt van de zak naar Luc's arm
        var iv = Model("Infuuspaal", p, IvPos, Quaternion.Euler(0f, 180f, 0f));
        if (iv == null)
        {
            Cyl("Infuus_Voet", p, IvPos + new Vector3(0f, 0.03f, 0f), 0.22f, 0.04f, metal);
            Cyl("Infuus_Paal", p, IvPos + new Vector3(0f, 0.95f, 0f), 0.012f, 1.85f, metal);
            Box("Infuus_Haak", p, IvPos + new Vector3(0f, 1.86f, 0f), new Vector3(0.22f, 0.012f, 0.012f), metal);
            Box("Infuus_Zak", p, IvPos + new Vector3(0.08f, 1.68f, 0f), new Vector3(0.1f, 0.2f, 0.03f), Unlit("Infuus_Zak", new Color(0.85f, 0.92f, 0.95f, 0.45f), true));
        }
        Tube("Infuus_Slang", p, IvTubeStart, s_ivTarget, 0.004f, Unlit("Infuus_Slang", new Color(0.9f, 0.95f, 1f, 0.5f), true));

        // Nachtkastje (karaf, glas, tissues zitten in het model)
        if (Model("Nachtkastje", p, new Vector3(0.86f, 0f, HalfZ - 0.33f), Quaternion.Euler(0f, 180f, 0f), true) == null)
        {
            Box("Nachtkastje", p, new Vector3(0.82f, 0.38f, HalfZ - 0.35f), new Vector3(0.45f, 0.76f, 0.45f), plastic, true);
            Box("Nachtkastje_Lade", p, new Vector3(0.82f, 0.6f, HalfZ - 0.575f), new Vector3(0.38f, 0.16f, 0.01f), wood);
            Cyl("Glas_Water", p, new Vector3(0.75f, 0.82f, HalfZ - 0.42f), 0.035f, 0.11f, Unlit("Glas_Water", new Color(0.8f, 0.9f, 1f, 0.35f), true));
        }

        // Bezoekersstoel bij het raam, schuin naar het bed
        var c = new Vector3(1.7f, 0f, -0.55f);
        if (Model("Bezoekersstoel", p, c, Quaternion.Euler(0f, 120f, 0f), true) == null)
        {
            var chair = Group("Bezoekersstoel", p);
            chair.position = c; chair.rotation = Quaternion.Euler(0f, -60f, 0f);
            Box("Zit", chair, new Vector3(0f, 0.46f, 0f), new Vector3(0.5f, 0.08f, 0.5f), seat, true);
            Box("Rug", chair, new Vector3(0f, 0.78f, 0.23f), new Vector3(0.5f, 0.55f, 0.06f), seat);
            foreach (var sx in new[] { -0.22f, 0.22f })
                foreach (var sz in new[] { -0.22f, 0.22f })
                    Cyl("Poot", chair, new Vector3(sx, 0.21f, sz), 0.015f, 0.42f, metal);
            foreach (var sx in new[] { -0.27f, 0.27f })
                Box("Armleuning", chair, new Vector3(sx, 0.66f, 0f), new Vector3(0.05f, 0.04f, 0.45f), wood);
        }

        // Scheidingsgordijn aan een plafondrail, opzij geschoven naar het hoofdeinde (linkerkant)
        var curtainModel = Model("Scheidingsgordijn", p, new Vector3(-1.65f, Height - 2.4f, 1.15f), Quaternion.Euler(0f, -90f, 0f));
        // (het doek is een gesloten mesh met dikte: van beide kanten zichtbaar zonder extra materiaal)
        if (curtainModel == null)
        {
            var rail = new Vector3(-1.45f, Height - 0.05f, 0f);
            Box("Gordijnrail", p, rail + new Vector3(0f, 0f, 1f), new Vector3(0.03f, 0.03f, 3.2f), metal);
            var curtain = Lit("Gordijn", new Color(0.55f, 0.68f, 0.72f), 0.1f);
            for (int i = 0; i < 9; i++)
            {
                float z = 1.6f + i * 0.11f, x = -1.45f + (i % 2 == 0 ? 0.04f : -0.04f);
                Box("Gordijn_Plooi_" + i, p, new Vector3(x, 1.5f, z), new Vector3(0.015f, 2.4f, 0.14f), curtain, false, new Vector3(0f, i % 2 == 0 ? 35f : -35f, 0f));
            }
        }

        // Kleine dingen die de kamer echt maken (geen rommel: de kamer blijft leeg en stil)
        Model("Ziekenhuisklok", p, new Vector3(-HalfX + 0.03f, 1.88f, 0.35f), Quaternion.Euler(0f, 90f, 0f));      // linkermuur, Luc kijkt erop
        Model("BloemenVaas", p, new Vector3(HalfX - 0.07f, WinY.x - 0.01f, WinZ.y - 0.3f), Quaternion.Euler(0f, -110f, 0f)); // vensterbank
        Model("HandgelDispenser", p, new Vector3(0.42f, 1.15f, -HalfZ + 0.087f), Quaternion.identity);             // naast de deur
        Model("Pedalemmer", p, new Vector3(0.15f, 0f, -HalfZ + 0.22f), Quaternion.Euler(0f, 10f, 0f));
    }

    /// <summary>Waar ons infuusslangetje begint: onderaan de zak van het model (of van de blokjes-paal).</summary>
    private static readonly Vector3 IvTubeStart = IvPos + new Vector3(0.1f, 1.56f, 0f);

    // =====================================================================
    // Dokter (placeholder tot het echte model er is)
    // =====================================================================

    private static Transform BuildDoctor(Transform root, out GameObject placeholder, out AudioSource voice)
    {
        var doc = new GameObject("Dokter").transform;
        doc.SetParent(root, false);
        doc.position = DoctorPos;
        var toPlayer = PlayerStart - DoctorPos; toPlayer.y = 0f;
        doc.rotation = Quaternion.LookRotation(toPlayer);
        var col = doc.gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.9f, 0f); col.height = 1.8f; col.radius = 0.25f;

        var ph = Group("Dokter_Placeholder (verdwijnt als het model eronder hangt)", doc);
        var coat = Lit("Doktersjas", new Color(0.92f, 0.93f, 0.94f), 0.2f);
        var trousers = Lit("Broek", new Color(0.18f, 0.22f, 0.3f), 0.2f);
        var skin = Lit("Huid", new Color(0.86f, 0.7f, 0.6f), 0.3f);
        var shoe = Lit("Schoen", new Color(0.08f, 0.08f, 0.08f), 0.4f);
        foreach (var sx in new[] { -0.1f, 0.1f })
        {
            Cyl("Been", ph, new Vector3(sx, 0.42f, 0f), 0.065f, 0.84f, trousers);
            Box("Schoen", ph, new Vector3(sx, 0.04f, 0.04f), new Vector3(0.1f, 0.08f, 0.26f), shoe);
        }
        Capsule("Jas", ph, new Vector3(0f, 1.15f, 0f), new Vector3(0.44f, 0.46f, 0.28f), coat);
        Cyl("Hals", ph, new Vector3(0f, 1.55f, 0f), 0.05f, 0.1f, skin);
        Sphere("Hoofd", ph, new Vector3(0f, 1.68f, 0.01f), new Vector3(0.2f, 0.24f, 0.22f), skin);
        Capsule("Arm_L", ph, new Vector3(-0.24f, 1.22f, 0.1f), new Vector3(0.09f, 0.22f, 0.09f), coat, new Vector3(-40f, 0f, -12f));
        Capsule("Arm_R", ph, new Vector3(0.24f, 1.22f, 0.1f), new Vector3(0.09f, 0.22f, 0.09f), coat, new Vector3(-40f, 0f, 12f));
        placeholder = ph.gameObject;

        // Het echte dokter-model (statische meshes in A-pose): armen omlaag gebogen in een gegenereerde kopie van de jas
        Vector3? rightHand = null, leftHand = null;
        var docAsset = AssetDatabase.LoadAssetAtPath<GameObject>(DoctorModelPath);
        if (docAsset != null)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(docAsset, doc);
            model.name = "Dokter_Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var body = model.transform.Find("body");
            if (body != null) { var hands = PoseArms(model.transform, body); rightHand = hands.Item1; leftHand = hands.Item2; }
            // Hoofd en haar onder een nek-pivot, zodat het hoofd de speler kan volgen
            var neck = new GameObject("Nek_Pivot").transform;
            neck.SetParent(model.transform, false);
            neck.localPosition = new Vector3(0f, 1.58f, -0.02f);
            foreach (var part in new[] { "head", "hair" })
            {
                var t = model.transform.Find(part);
                if (t != null) t.SetParent(neck, true);
            }
            var look = doc.gameObject.AddComponent<DoctorHeadLook>();
            look.neck = neck;
            ph.gameObject.SetActive(false);
        }
        else Debug.LogWarning("Ziekenhuis: dokter-model ontbreekt (" + DoctorModelPath + "), placeholder blijft.");

        // Klembord: los van de placeholder, zodat het kan blijven (of naar de hand van het echte model verhuizen)
        var board = Group("Klembord", doc);
        board.localPosition = new Vector3(0f, 1.12f, 0.3f);
        var boardModel = Model("Klembord", board, Vector3.zero, Quaternion.identity);
        if (boardModel != null && rightHand.HasValue && leftHand.HasValue)
        {
            // Met beide handen voor zich, schuin naar zijn gezicht zoals je een dossier leest (klem van hem weg)
            var mid = (rightHand.Value + leftHand.Value) / 2f;
            board.localPosition = mid + new Vector3(0f, 0.035f, 0.03f);
            board.localRotation = Quaternion.Euler(-50f, 180f, 0f);
            boardModel.transform.localPosition = new Vector3(0f, -0.16f, 0f);
            boardModel.transform.localRotation = Quaternion.identity;
        }
        else if (boardModel != null)
        {
            // Papier schuin omhoog naar het gezicht van de dokter, klem van hem weg
            board.localRotation = Quaternion.Euler(-55f, 180f, 0f);
            boardModel.transform.localPosition = new Vector3(0f, -0.16f, 0f);
            boardModel.transform.localRotation = Quaternion.identity;
        }
        else
        {
        board.localRotation = Quaternion.Euler(-55f, 0f, 0f);
        Box("Plankje", board, Vector3.zero, new Vector3(0.23f, 0.32f, 0.012f), Lit("Klembord", new Color(0.45f, 0.3f, 0.18f), 0.35f));
        Box("Papier", board, new Vector3(0f, -0.01f, -0.008f), new Vector3(0.2f, 0.27f, 0.003f), Lit("Papier", new Color(0.95f, 0.95f, 0.92f), 0.05f));
        Box("Klem", board, new Vector3(0f, 0.15f, -0.012f), new Vector3(0.09f, 0.03f, 0.012f), Lit("Metaal", new Color(0.7f, 0.72f, 0.74f), 0.8f, 0.9f));
        var ink = Lit("Inkt", new Color(0.2f, 0.22f, 0.3f), 0.1f);
        for (int i = 0; i < 6; i++) Box("Regel_" + i, board, new Vector3(-0.01f + (i % 3) * 0.004f, 0.09f - i * 0.03f, -0.0105f), new Vector3(0.14f - (i % 3) * 0.025f, 0.004f, 0.001f), ink);
        }

        // Stem van de dokter: lichte ruimtelijke richting, ruime minDistance (geen volumeverlies op 3 m) en weinig galm voor heldere spraak
        voice = Source("Stem_Dokter", doc, Vector3.zero, 1f, 0.3f, 5f, 20f);
        voice.reverbZoneMix = 0.25f;
        voice.transform.localPosition = new Vector3(0f, 1.65f, 0.05f);
        voice.playOnAwake = false;
        voice.loop = false;
        return doc;
    }

    private static Light BuildLights(Transform root)
    {
        var p = Group("Licht", root);
        // Hoofdlicht: helder neutraal ziekenhuiskamerlicht van bovenaf (werkt ook op Quest/Performance URP, geen schaduw
        // want de schaduwafstand op Quest is maar 2,5 m). De regie laat dit licht nog steeds kort opflitsen bij bliksem.
        var roomLight = NewLight("Kamerlicht", p, LightType.Directional, new Vector3(0f, 2.7f, 0.2f), new Color(0.94f, 0.96f, 0.98f), 1.25f, 0f, LightShadows.None);
        roomLight.transform.rotation = Quaternion.LookRotation(new Vector3(-0.18f, -1f, 0.35f));
        // Plafondlicht & warm bedlampje: extra diepte op het kwaliteitsprofiel (desktop)
        NewLight("Plafondlicht (enkel hoge kwaliteit)", p, LightType.Point, new Vector3(0f, Height - 0.22f, 0.2f), new Color(0.96f, 0.97f, 1f), 2.0f, 7.5f, LightShadows.None);
        var bedLight = NewLight("Bedlamp (enkel hoge kwaliteit)", p, LightType.Spot, new Vector3(0.3f, 2.05f, HalfZ - 0.25f), new Color(1f, 0.82f, 0.6f), 2.0f, 4.5f, LightShadows.None);
        bedLight.transform.LookAt(new Vector3(0f, 0.6f, 1.4f));
        bedLight.spotAngle = 80f; bedLight.innerSpotAngle = 30f;
        // Zachte gloed onder de plafondlamp en op de muur boven het bed (nep-licht, werkt overal)
        var ceilGlow = Quad("Gloed_Plafond", p, new Vector3(0f, Height - 0.055f, 0.2f), new Vector2(2.6f, 1.8f), Quaternion.LookRotation(Vector3.up), GlowMaterial("Gloed_Plafond", new Color(0.95f, 0.97f, 1f, 0.22f)));
        ceilGlow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var glow = Quad("Gloed_Bedlamp", p, new Vector3(0.45f, 1.85f, HalfZ - 0.012f), new Vector2(2.2f, 1.4f), Quaternion.LookRotation(Vector3.forward), GlowMaterial("Gloed_Warm", new Color(1f, 0.72f, 0.45f, 0.22f)));
        glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var door = Quad("Gloed_Deur", p, new Vector3(1.3f, 0.004f, -HalfZ + 0.35f), new Vector2(1.4f, 0.7f), Quaternion.LookRotation(Vector3.down), GlowMaterial("Gloed_Gang", new Color(1f, 0.8f, 0.55f, 0.12f)));
        door.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var mon = Quad("Gloed_Monitor", p, new Vector3(MonitorX, 1.42f, HalfZ - 0.012f), new Vector2(1.0f, 0.8f), Quaternion.LookRotation(Vector3.forward), GlowMaterial("Gloed_Groen", new Color(0.4f, 1f, 0.6f, 0.08f)));
        mon.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return roomLight;
    }

    /// <summary>Additieve zachte vlek (radiale verloop-textuur) om licht te faken zonder extra lichtbronnen.</summary>
    private static Material GlowMaterial(string name, Color c)
    {
        string texPath = MatDir + "/T_Hosp_Gloed.png";
        if (!File.Exists(texPath))
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            if (AssetImporter.GetAtPath(texPath) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.SaveAndReimport(); }
        }
        string path = $"{MatDir}/M_Hosp_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        return m;
    }

    // =====================================================================
    // Audio, postprocessing, build settings
    // =====================================================================

    private static Dictionary<HospitalSynth.Sound, AudioClip> WriteAudio()
    {
        Directory.CreateDirectory(AudioDir);
        var paths = new Dictionary<HospitalSynth.Sound, string>();
        foreach (HospitalSynth.Sound s in System.Enum.GetValues(typeof(HospitalSynth.Sound)))
        {
            string path = $"{AudioDir}/Hospital_{s}.wav";
            if (!File.Exists(path)) File.WriteAllBytes(path, HospitalSynth.ToWav(HospitalSynth.Generate(s)));
            paths[s] = path;
        }
        AssetDatabase.Refresh();
        var result = new Dictionary<HospitalSynth.Sound, AudioClip>();
        foreach (var kv in paths)
        {
            if (AssetImporter.GetAtPath(kv.Value) is AudioImporter imp)
            {
                var st = imp.defaultSampleSettings;
                st.loadType = HospitalSynth.IsLoop(kv.Key) ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                st.compressionFormat = AudioCompressionFormat.Vorbis;
                st.quality = 0.7f;
                imp.defaultSampleSettings = st;
                imp.forceToMono = true;
                imp.SaveAndReimport();
            }
            result[kv.Key] = AssetDatabase.LoadAssetAtPath<AudioClip>(kv.Value);
        }
        return result;
    }

    private static VolumeProfile VolumeProfileAsset()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath);
        if (profile == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(VolumePath));
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumePath);
        }
        if (!profile.TryGet<Bloom>(out var bloom)) { bloom = profile.Add<Bloom>(true); AssetDatabase.AddObjectToAsset(bloom, profile); }
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.55f);
        bloom.scatter.Override(0.65f);
        if (!profile.TryGet<Vignette>(out var vig)) { vig = profile.Add<Vignette>(true); AssetDatabase.AddObjectToAsset(vig, profile); }
        vig.intensity.Override(0.16f);
        vig.smoothness.Override(0.5f);
        if (!profile.TryGet<ColorAdjustments>(out var col)) { col = profile.Add<ColorAdjustments>(true); AssetDatabase.AddObjectToAsset(col, profile); }
        col.postExposure.Override(0.12f);
        col.saturation.Override(-16f);
        col.colorFilter.Override(new Color(0.93f, 0.96f, 1f));
        if (!profile.TryGet<FilmGrain>(out var grain)) { grain = profile.Add<FilmGrain>(true); AssetDatabase.AddObjectToAsset(grain, profile); }
        grain.intensity.Override(0.14f);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    private static void AddToBuildSettings(string path)
    {
        var list = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
        list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    // =====================================================================
    // Hulpjes
    // =====================================================================

    /// <summary>
    /// Het dokter-model heeft geen skelet en staat in A-pose. We poseren de mouwen (met handen) in een kopie van de mesh
    /// (Generated/Doctor_Body_Pose.asset): schouder omlaag en iets naar voren, elleboog 80 graden gebogen zodat de
    /// onderarmen naar voren en licht naar binnen wijzen (een klembord vasthouden). Geeft beide handen terug (modelruimte).
    /// </summary>
    private static (Vector3, Vector3) PoseArms(Transform model, Transform body)
    {
        var mf = body.GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(mf.sharedMesh);
        mesh.name = "Doctor_Body_Pose";
        var toModel = model.worldToLocalMatrix * body.localToWorldMatrix;
        var toBody = toModel.inverse;
        var v = mesh.vertices; var n = mesh.normals; var t = mesh.tangents;
        // Gemeten op het model: mouw van de schouder (0.17, 1.44) naar de pols (0.55, 0.91), 54 graden onder de horizon.
        // De elleboog ligt ~0.30 m langs de arm.
        const float armAngle = -54.5f, downAngle = -82f, forward = 18f, elbowAt = 0.30f, elbowBend = 80f, inward = 24f;
        var hand = new Vector3[2]; var handCount = new int[2];
        int handsStart = mesh.subMeshCount > 1 ? mesh.GetSubMesh(1).firstVertex : int.MaxValue;
        int handsEnd = mesh.subMeshCount > 1 ? handsStart + mesh.GetSubMesh(1).vertexCount : 0;
        for (int i = 0; i < v.Length; i++)
        {
            var pm = toModel.MultiplyPoint3x4(v[i]);
            float side = Mathf.Sign(pm.x);
            var shoulder = new Vector3(side * 0.17f, 1.44f, -0.07f);
            var dir = new Vector2(side * Mathf.Cos(armAngle * Mathf.Deg2Rad), Mathf.Sin(armAngle * Mathf.Deg2Rad));
            var q = new Vector2(pm.x - shoulder.x, pm.y - shoulder.y);
            float along = Vector2.Dot(q, dir), across = Mathf.Abs(q.x * dir.y - q.y * dir.x);
            if (side * pm.x < 0.215f || across > 0.13f || along < -0.02f) continue;

            // Schouder: omlaag (rond Z) en een beetje naar voren (rond X)
            float ws = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.10f, along));
            var rShoulder = Quaternion.Slerp(Quaternion.identity,
                Quaternion.AngleAxis(-forward, Vector3.right) * Quaternion.AngleAxis(side * (downAngle - armAngle), Vector3.forward), ws);
            // Elleboog (op de oorspronkelijke arm), na de schouder meegedraaid
            var elbow0 = shoulder + new Vector3(dir.x, dir.y, 0f) * elbowAt;
            var elbow = shoulder + rShoulder * (elbow0 - shoulder);
            float we = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(elbowAt - 0.04f, elbowAt + 0.05f, along));
            var rElbow = Quaternion.Slerp(Quaternion.identity,
                Quaternion.AngleAxis(-side * inward, Vector3.up) * Quaternion.AngleAxis(-elbowBend, Vector3.right), we);

            var afterShoulder = shoulder + rShoulder * (pm - shoulder);
            var posed = elbow + rElbow * (afterShoulder - elbow);
            var rot = rElbow * rShoulder;
            v[i] = toBody.MultiplyPoint3x4(posed);
            if (n.Length == v.Length) n[i] = toBody.MultiplyVector(rot * toModel.MultiplyVector(n[i])).normalized;
            if (t.Length == v.Length) { var tv = toBody.MultiplyVector(rot * toModel.MultiplyVector(t[i])).normalized; t[i] = new Vector4(tv.x, tv.y, tv.z, t[i].w); }
            if (i >= handsStart && i < handsEnd) { int k = side > 0 ? 0 : 1; hand[k] += posed; handCount[k]++; }
        }
        mesh.vertices = v;
        if (n.Length == v.Length) mesh.normals = n;
        if (t.Length == v.Length) mesh.tangents = t;
        mesh.RecalculateBounds();
        Directory.CreateDirectory(GeneratedDir);
        string path = GeneratedDir + "/Doctor_Body_Pose.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
        else AssetDatabase.CreateAsset(mesh, path);
        if (AssetDatabase.LoadAssetAtPath<Mesh>(GeneratedDir + "/Doctor_Body_ArmenOmlaag.asset") != null)
            AssetDatabase.DeleteAsset(GeneratedDir + "/Doctor_Body_ArmenOmlaag.asset");
        mf.sharedMesh = mesh;
        var right = handCount[0] > 0 ? hand[0] / handCount[0] : new Vector3(0.13f, 1.05f, 0.3f);
        var left = handCount[1] > 0 ? hand[1] / handCount[1] : new Vector3(-0.13f, 1.05f, 0.3f);
        return (right, left);
    }

    /// <summary>Plaatst een gemodelleerde prop (pivot onderaan in het midden, voorkant +Z). Null als het model ontbreekt.</summary>
    private static GameObject Model(string name, Transform parent, Vector3 pos, Quaternion rot, bool collider = false)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/Prop_{name}.fbx");
        if (asset == null) { Debug.LogWarning($"Ziekenhuis: Prop_{name}.fbx ontbreekt, blokjes als vervanging."); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.transform.SetPositionAndRotation(pos, rot);
        go.isStatic = true;
        if (collider)
        {
            var b = LocalBounds(go);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = b.center; bc.size = b.size;
        }
        return go;
    }

    private static Bounds LocalBounds(GameObject go)
    {
        var b = new Bounds(); bool first = true;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            var mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = go.transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    /// <summary>Vervangt een ingebed modelmateriaal (op naam) door een van onze materialen.</summary>
    private static void SwapMaterial(GameObject go, string matName, Material m)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var ms = r.sharedMaterials; bool hit = false;
            for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name == matName) { ms[i] = m; hit = true; }
            if (hit) r.sharedMaterials = ms;
        }
    }

    /// <summary>Wereldpositie van het midden van de voorkant van het sub-mesh met dat materiaal (bv. het monitorscherm).</summary>
    private static bool ScreenCenter(GameObject go, string matName, out Vector3 world)
    {
        world = Vector3.zero;
        foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
        {
            var ms = mr.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i] == null || ms[i].name != matName) continue;
                var mesh = mr.GetComponent<MeshFilter>().sharedMesh;
                var sb = mesh.GetSubMesh(i).bounds;
                world = mr.transform.TransformPoint(new Vector3(sb.center.x, sb.center.y, sb.max.z));
                return true;
            }
        }
        return false;
    }

    private static Transform Group(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, bool collider, Vector3? euler, bool local)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        if (local) { go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero); }
        else { go.transform.position = pos; go.transform.rotation = Quaternion.Euler(euler ?? Vector3.zero); }
        go.transform.localScale = scale;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    /// <summary>Kubus. Standaard in wereldcoördinaten; local = true voor coördinaten t.o.v. de parent (bv. het gekantelde bed).</summary>
    private static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m, bool collider = false, Vector3? euler = null, bool local = false)
        => Prim(PrimitiveType.Cube, name, parent, pos, size, m, collider, euler, local || IsLocalParent(parent));

    private static GameObject Cyl(string name, Transform parent, Vector3 pos, float radius, float height, Material m, Vector3? euler = null, bool local = false)
        => Prim(PrimitiveType.Cylinder, name, parent, pos, new Vector3(radius * 2, height / 2, radius * 2), m, false, euler, local || IsLocalParent(parent));

    private static GameObject Tube(string name, Transform parent, Vector3 from, Vector3 to, float radius, Material m)
    {
        var go = Prim(PrimitiveType.Cylinder, name, parent, (from + to) / 2, new Vector3(radius * 2, Vector3.Distance(from, to) / 2, radius * 2), m, false, null, false);
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
        return go;
    }

    private static GameObject Capsule(string name, Transform parent, Vector3 pos, Vector3 scale, Material m, Vector3? euler = null)
        => Prim(PrimitiveType.Capsule, name, parent, pos, scale, m, false, euler, true);

    private static GameObject Sphere(string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        => Prim(PrimitiveType.Sphere, name, parent, pos, scale, m, false, null, true);

    /// <summary>Onderdelen van de dokter, het klembord en de stoel worden lokaal geplaatst; de rest in wereldcoördinaten.</summary>
    private static bool IsLocalParent(Transform parent)
    {
        for (var t = parent; t != null; t = t.parent)
            if (t.name == "Dokter" || t.name == "Bezoekersstoel" || t.name == "Bed_Matras") return true;
        return false;
    }

    private static GameObject Quad(string name, Transform parent, Vector3 pos, Vector2 size, Quaternion rot, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    private static Light NewLight(string name, Transform parent, LightType type, Vector3 pos, Color c, float intensity, float range, LightShadows shadows)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.position = pos;
        l.type = type; l.color = c; l.intensity = intensity; l.range = range; l.shadows = shadows;
        l.lightmapBakeType = LightmapBakeType.Realtime;
        return l;
    }

    private static AudioSource Source(string name, Transform parent, Vector3 pos, float volume, float spatial, float min = 1f, float max = 15f)
    {
        var s = new GameObject(name).AddComponent<AudioSource>();
        s.transform.SetParent(parent, false);
        s.transform.position = pos;
        s.playOnAwake = false;
        s.volume = volume;
        s.spatialBlend = spatial;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.minDistance = min; s.maxDistance = max;
        s.dopplerLevel = 0f;
        return s;
    }

    private static Material Lit(string name, Color c, float smooth, float metal = 0f)
    {
        var m = LoadOrCreate(name, () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Emissive(string name, Color c, float strength)
    {
        var m = LoadOrCreate(name, () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
        m.SetColor("_BaseColor", c * 0.6f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * strength);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Unlit(string name, Color c, bool transparent)
    {
        var src = Resources.Load<Material>(transparent ? "IRL/M_UnlitTransparent" : "IRL/M_UnlitOpaque");
        var m = LoadOrCreate(name, () => src != null ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Unlit")));
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material LoadOrCreate(string name, System.Func<Material> create)
    {
        string path = $"{MatDir}/M_Hosp_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = create();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
