using Oncologie.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Oncologie → Ondertitels: papieren stijl toepassen
/// Zet SubtitleView op het ondertitel-canvas (Dialogue_Canvas) van de OPEN scène en koppelt de stijl
/// (Assets/Settings/SubtitleStyle.asset, wordt aangemaakt als hij niet bestaat).
/// Doe dit in IRL_Kitchen en bouw daarna de tijdsprong en de zwarte kamer opnieuw: die kopiëren het canvas.
/// Scènes zonder SubtitleView (bv. de darm) krijgen at runtime automatisch de standaardstijl via SubtitleUI.
/// </summary>
public static class SubtitleSetup
{
    private const string StylePath = "Assets/Settings/SubtitleStyle.asset";

    [MenuItem("Oncologie/Ondertitels: papieren stijl toepassen (open scène)")]
    public static void Apply()
    {
        var style = AssetDatabase.LoadAssetAtPath<SubtitleStyle>(StylePath);
        if (style == null)
        {
            style = ScriptableObject.CreateInstance<SubtitleStyle>();
            AssetDatabase.CreateAsset(style, StylePath);
            AssetDatabase.SaveAssets();
        }

        GameObject canvas = null;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t.name == "Dialogue_Canvas" && t.parent == null) { canvas = t.gameObject; break; }
        if (canvas == null) { Debug.LogWarning("Geen 'Dialogue_Canvas' gevonden in de open scène."); return; }

        var view = canvas.GetComponent<SubtitleView>();
        if (view == null) view = Undo.AddComponent<SubtitleView>(canvas);
        view.style = style;
        EditorUtility.SetDirty(view);
        EditorSceneManager.MarkSceneDirty(canvas.scene);
        EditorSceneManager.SaveScene(canvas.scene);
        Debug.Log("Papieren ondertitels toegepast op " + canvas.scene.name + ".");
    }
}
