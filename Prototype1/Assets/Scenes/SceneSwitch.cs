using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ScenceSwitch : MonoBehaviour
{
    public string sceneName;


    public void PlaySelected()
    {


        // Safety check: ensure the scene can be loaded (added to Build Settings)

        if (!Application.CanStreamedLevelBeLoaded(sceneName))

        {

            Debug.LogWarning($"ScenceSwitch: scene '{sceneName}' cannot be loaded. Make sure the scene name exactly matches and is added to Build Settings.");

            return;

        }


        SceneManager.LoadScene(sceneName);

    }


    // Optional: keep compatibility with existing inspector hookups that call by name

    public void switchScenes(string sceneName)

    {

        if (string.IsNullOrEmpty(sceneName))

        {

            Debug.LogWarning("ScenceSwitch.switchScenes called with empty sceneName.");

            return;

        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))

        {

            Debug.LogWarning($"ScenceSwitch: scene '{sceneName}' cannot be loaded. Make sure it's added to Build Settings.");

            return;

        }

        SceneManager.LoadScene(sceneName);

    }


    // Exit game - safe for Editor and build

    public void doExitGame()

    {

#if UNITY_EDITOR

        UnityEditor.EditorApplication.isPlaying = false;

#else

        Application.Quit();

#endif

    }

}