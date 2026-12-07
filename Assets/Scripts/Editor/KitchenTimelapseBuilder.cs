using System.Linq;
using Oncologie.Core;
using Oncologie.IRL;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Oncologie → Bouw keuken door de jaren: maakt Keuken_Tijdsprong.unity als KOPIE van IRL_Kitchen.unity
/// (de keuken zelf wordt niet gewijzigd). In de kopie staat de verhaal-logica van de keuken uit en speelt
/// KitchenTimelapse de tijdsprong. Opnieuw uitvoeren na wijzigingen aan de keuken houdt beide gelijk.
/// Zet ook de scènevolgorde in Build Settings: keuken eerst (de oude proloog in de zwarte kamer zit niet meer in de flow).
/// </summary>
public static class KitchenTimelapseBuilder
{
    private const string Src = "Assets/Scenes/IRL_Kitchen.unity";
    private const string Dst = "Assets/Scenes/Keuken_Tijdsprong.unity";
    private const string LucModel = "Assets/an-elderly-man/source/an elderly man/untitled.fbx";

    [MenuItem("Oncologie/Bouw keuken door de jaren (tijdsprong)")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Dst) != null) AssetDatabase.DeleteAsset(Dst);
        if (!AssetDatabase.CopyAsset(Src, Dst)) { Debug.LogError("Kopiëren van de keuken mislukt."); return; }

        var scene = EditorSceneManager.OpenScene(Dst, OpenSceneMode.Single);
        var flow = Object.FindAnyObjectByType<ExperienceFlowManager>(FindObjectsInactive.Include);
        if (flow != null) flow.enabled = false; // geen intro/keuze/outro in deze scène
        foreach (var ct in Object.FindObjectsByType<ColonTransition>(FindObjectsInactive.Include)) ct.enabled = false;

        var go = new GameObject("Tijdsprong");
        var tl = go.AddComponent<KitchenTimelapse>();
        tl.flow = flow;
        tl.figureModel = AssetDatabase.LoadAssetAtPath<GameObject>(LucModel);
        EditorSceneManager.SaveScene(scene);

        // Build Settings: keuken eerst, dan de tijdsprong, de rest erachter (zwarte kamer achteraan, enkel voor het testmenu)
        var scenes = EditorBuildSettings.scenes.ToList();
        scenes.RemoveAll(s => s.path == Src || s.path == Dst);
        var timeline = scenes.FirstOrDefault(s => s.path.EndsWith("Timeline_DeDraad.unity"));
        if (timeline != null) { scenes.Remove(timeline); scenes.Add(timeline); }
        scenes.Insert(0, new EditorBuildSettingsScene(Src, true));
        scenes.Insert(1, new EditorBuildSettingsScene(Dst, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        DemoSetup.PutMenuFirst(); // startmenu (indien aanwezig) blijft de allereerste scène
        Debug.Log("Keuken door de jaren gebouwd: " + Dst);
    }
}
