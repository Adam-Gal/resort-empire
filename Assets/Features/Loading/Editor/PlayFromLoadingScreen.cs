using UnityEditor;
using UnityEditor.SceneManagement;

// Editor menu switch: when on, Play starts from the loading screen like a build on the phone does,
// whatever scene is open. The loading screen then loads the game. The choice is kept between editor sessions.
[InitializeOnLoad]
public static class PlayFromLoadingScreen
{
    private const string MenuPath = "Resort Empire/Spúšťať od loading obrazovky";
    private const string PrefKey = "ResortEmpire.PlayFromLoadingScreen";
    private const string LoadingScenePath = "Assets/Features/Loading/Scenes/ResortLoading.unity";

    static PlayFromLoadingScreen()
    {
        // The menu check mark can only be set once the editor finished loading.
        EditorApplication.delayCall += () => Apply(EditorPrefs.GetBool(PrefKey, false));
    }

    [MenuItem(MenuPath)]
    private static void Toggle() => Apply(!EditorPrefs.GetBool(PrefKey, false));

    private static void Apply(bool enabled)
    {
        EditorPrefs.SetBool(PrefKey, enabled);
        EditorSceneManager.playModeStartScene = enabled ? AssetDatabase.LoadAssetAtPath<SceneAsset>(LoadingScenePath) : null;
        Menu.SetChecked(MenuPath, enabled);
    }
}
