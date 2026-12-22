using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Starts the game over: deletes every save file and loads the scene again.
// Player settings, like the music level, are kept.
// Saves are found by their name, so a new manager that saves to "<name>_save.json" is reset too.
public static class GameReset
{
    //Every manager saves to a file named like this, with .tmp and .bak copies next to it
    private const string SavePattern = "*_save.json*";

    public static void ResetProgress()
    {
        // Managers save on their own, in LateUpdate and when the app pauses. Switching the scene off
        // first means none of them can write the old progress back after the files are gone.
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects()) root.SetActive(false);

        // ResourceManager outlives scene loads, it would keep the old resources.
        // The copy in the reloaded scene takes its place and starts from an empty save.
        ResourceManager.Discard();

        foreach (string file in Directory.GetFiles(Application.persistentDataPath, SavePattern))
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException e)
            {
                Debug.LogWarning($"[GameReset] Could not delete {file}: {e.Message}");
            }
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(scene.buildIndex >= 0 ? scene.buildIndex : 0);
    }
}
