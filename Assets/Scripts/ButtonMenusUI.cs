using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class MenuButtonsController : MonoBehaviour
{
    [SerializeField] private int startSceneBuildIndex = 0;

    public void ReturnToStartScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(startSceneBuildIndex);
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
        Application.Quit();

#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#endif
    }
}