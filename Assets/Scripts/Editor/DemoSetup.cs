using System.Linq;
using Oncologie.Core;
using Oncologie.IRL;
using Oncologie.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Demo-hulpjes:
///  • Oncologie → Bouw startmenu: maakt Assets/Scenes/Start_Menu.unity (titel + hoofdstukken) en zet die EERST in Build Settings.
///    De speler-rigs en ondertitels worden uit de keuken gekopieerd (de keuken zelf verandert niet).
///  • Oncologie → Keukengeluid toevoegen (open scène): zet KitchenAmbience in de open (keuken)scène.
/// </summary>
public static class DemoSetup
{
    private const string MenuPath = "Assets/Scenes/Start_Menu.unity";
    private const string IrlPath = "Assets/Scenes/IRL_Kitchen.unity";

    [MenuItem("Oncologie/Bouw startmenu")]
    public static void BuildMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var irl = EditorSceneManager.OpenScene(IrlPath, OpenSceneMode.Single);
        var flow = Object.FindAnyObjectByType<ExperienceFlowManager>(FindObjectsInactive.Include);
        string colon = flow != null ? flow.colonScene : "Colon_Immersive_Walk";

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        GameObject Copy(string name)
        {
            var src = irl.GetRootGameObjects().FirstOrDefault(g => g.name == name);
            if (src == null) { Debug.LogWarning($"Startmenu: '{name}' niet gevonden in de keuken."); return null; }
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

        var mgr = new GameObject("Startmenu");
        SceneManager.MoveGameObjectToScene(mgr, scene);
        var start = new GameObject("PlayerStart").transform;
        start.SetParent(mgr.transform, false);
        var rig = mgr.AddComponent<PlayerRigSelector>();
        rig.desktopPlayer = desktop; rig.xrRig = xr; rig.startPoint = start;
        var menu = mgr.AddComponent<StartMenu>();
        menu.colonScene = colon;

        var floor = new GameObject("Vloer_Collider");
        SceneManager.MoveGameObjectToScene(floor, scene);
        var bc = floor.AddComponent<BoxCollider>();
        bc.size = new Vector3(40f, 0.1f, 40f); bc.center = new Vector3(0f, -0.05f, 0f);

        EditorSceneManager.CloseScene(irl, true);
        RenderSettings.skybox = null;
        EditorSceneManager.SaveScene(scene, MenuPath);
        PutMenuFirst();
        Debug.Log("Startmenu gebouwd: " + MenuPath + " (eerste scène in Build Settings).");
    }

    /// <summary>Zet Start_Menu als eerste scène, de keuken als tweede (gebruikt door de andere builders).</summary>
    public static void PutMenuFirst()
    {
        var list = EditorBuildSettings.scenes.ToList();
        list.RemoveAll(s => s.path == MenuPath);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuPath) != null) list.Insert(0, new EditorBuildSettingsScene(MenuPath, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    [MenuItem("Oncologie/Keukengeluid toevoegen (open scène)")]
    public static void AddKitchenAmbience()
    {
        var scene = SceneManager.GetActiveScene();
        var existing = Object.FindAnyObjectByType<KitchenAmbience>(FindObjectsInactive.Include);
        if (existing == null)
        {
            var go = new GameObject("Keuken_Geluid");
            go.AddComponent<KitchenAmbience>();
            Undo.RegisterCreatedObjectUndo(go, "Keukengeluid");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Keukengeluid staat in " + scene.name + ".");
    }
}
