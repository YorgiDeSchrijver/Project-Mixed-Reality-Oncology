using System.Collections.Generic;
using System.IO;
using System.Linq;
using Oncologie.Core;
using Oncologie.IRL;
using Oncologie.Timeline;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Oncologie → Bouw zwarte kamer (De Draad): maakt de scène Timeline_DeDraad opnieuw aan.
/// - kopieert de speler-rigs (desktop + XR), ondertitels en EventSystem uit de keuken (de keuken zelf wordt niet gewijzigd);
/// - schrijft de procedurele klanken als WAV naar Assets/Audio/Timeline (vervang ze gerust door echte opnames, zelfde naam);
/// - zet de scène achteraan in Build Settings (ze wordt geladen door de klok in het slechte einde, niet bij de start).
/// Alles in de scène zelf wordt runtime door TimelineDirector opgebouwd.
/// </summary>
public static class TimelineSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/Timeline_DeDraad.unity";
    private const string IrlPath = "Assets/Scenes/IRL_Kitchen.unity";
    private const string AudioDir = "Assets/Audio/Timeline";
    private const string VolumePath = "Assets/Settings/Timeline_Volume.asset";
    private const string LucModel = "Assets/an-elderly-man/source/an elderly man/untitled.fbx";
    private const string WaveFbx = "Assets/an-elderly-man/Waving.fbx";

    [MenuItem("Oncologie/Bouw zwarte kamer (De Draad)")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var clips = WriteAudio();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.fog = false;
        RenderSettings.reflectionIntensity = 0f;

        // Rigs en ondertitels uit de keuken kopiëren
        var irl = EditorSceneManager.OpenScene(IrlPath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        GameObject Copy(string name)
        {
            var src = irl.GetRootGameObjects().FirstOrDefault(g => g.name == name);
            if (src == null) { Debug.LogWarning($"Zwarte kamer: '{name}' niet gevonden in de keuken."); return null; }
            var c = Object.Instantiate(src);
            c.name = name;
            SceneManager.MoveGameObjectToScene(c, scene);
            return c;
        }
        var desktop = Copy("Test Player");
        var xr = Copy("XR Origin (XR Rig)");
        Copy("EventSystem");
        Copy("Dialogue_Manager");
        Copy("Dialogue_Canvas");
        EditorSceneManager.CloseScene(irl, true);

        // Regie
        var mgr = new GameObject("DeDraad_Regie");
        var start = new GameObject("PlayerStart").transform;
        start.SetParent(mgr.transform, false);
        var rig = mgr.AddComponent<PlayerRigSelector>();
        rig.desktopPlayer = desktop; rig.xrRig = xr; rig.startPoint = start;
        var audio = mgr.AddComponent<TimelineAudio>();
        audio.clips = clips.Select(kv => new TimelineAudio.Entry { sound = kv.Key, clip = kv.Value }).ToList();
        var dir = mgr.AddComponent<TimelineDirector>();
        dir.sound = audio;
        dir.figureModel = AssetDatabase.LoadAssetAtPath<GameObject>(LucModel);
        dir.waveClip = AssetDatabase.LoadAllAssetsAtPath(WaveFbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__"));

        // Vloer (onzichtbaar) zodat de desktop-speler en teleport ergens op staan
        var floor = new GameObject("Vloer_Collider");
        var bc = floor.AddComponent<BoxCollider>();
        bc.size = new Vector3(200f, 0.1f, 200f); bc.center = new Vector3(0f, -0.05f, 0f);

        // Galm: de zwarte kamer klinkt groot en etherisch
        var rev = new GameObject("Galm").AddComponent<AudioReverbZone>();
        rev.reverbPreset = AudioReverbPreset.Concerthall;
        rev.minDistance = 60f; rev.maxDistance = 200f;

        // Bloom laat het goud gloeien
        var vol = new GameObject("PostProcess").AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = VolumeProfileAsset();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuildSettings(ScenePath);
        Debug.Log("Zwarte kamer gebouwd: " + ScenePath + " (achteraan in Build Settings; de keuken blijft de eerste scène).");
    }

    private static Dictionary<Synth.Sound, AudioClip> WriteAudio()
    {
        Directory.CreateDirectory(AudioDir);
        var paths = new Dictionary<Synth.Sound, string>();
        foreach (Synth.Sound s in System.Enum.GetValues(typeof(Synth.Sound)))
        {
            string path = $"{AudioDir}/DeDraad_{s}.wav";
            if (!File.Exists(path)) File.WriteAllBytes(path, Synth.ToWav(Synth.Generate(s)));
            paths[s] = path;
        }
        AssetDatabase.Refresh();
        var result = new Dictionary<Synth.Sound, AudioClip>();
        foreach (var kv in paths)
        {
            var imp = AssetImporter.GetAtPath(kv.Value) as AudioImporter;
            if (imp != null)
            {
                var st = imp.defaultSampleSettings;
                bool loop = Synth.IsLoop(kv.Key);
                st.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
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
        if (profile != null) return profile;
        Directory.CreateDirectory(Path.GetDirectoryName(VolumePath));
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, VolumePath);
        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.7f);
        bloom.intensity.Override(1.4f);
        bloom.scatter.Override(0.72f);
        AssetDatabase.AddObjectToAsset(bloom, profile);
        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.32f);
        AssetDatabase.AddObjectToAsset(vig, profile);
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
}
