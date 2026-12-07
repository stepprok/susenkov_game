using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    [Header("Panely Canvasů")]
    public GameObject mainMenuCanvas;
    public GameObject settingsCanvas;

    [Header("Tlačítko Pokračovat (nepovinné)")]
    [Tooltip("Když ho přetáhneš sem, skryje se, pokud neexistuje save.")]
    public GameObject continueButton;

    [Header("Scéna hry")]
    [Tooltip("Když je prázdné, načte se další scéna v Build Profiles.")]
    public string gameScene = "nastaveni";

    private static string SavePath =>
        Path.Combine(Application.persistentDataPath, "Saves", "save1.json");

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (mainMenuCanvas != null) mainMenuCanvas.SetActive(true);
        if (settingsCanvas != null) settingsCanvas.SetActive(false);
        if (continueButton != null) continueButton.SetActive(File.Exists(SavePath));
    }

    public void PlayGame()
    {
        SaveManager.LoadOnStart = false;
        if (File.Exists(SavePath)) File.Delete(SavePath);
        LoadGameScene();
    }

    public void ContinueGame()
    {
        if (!File.Exists(SavePath)) return;
        SaveManager.LoadOnStart = true;
        LoadGameScene();
    }

    private void LoadGameScene()
    {
        if (!string.IsNullOrEmpty(gameScene)) LoadingScreen.Load(gameScene);
        else LoadingScreen.Load(SceneManager.GetActiveScene().buildIndex + 1);
    }

    public void OpenSettings()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.mainMenuCanvas = mainMenuCanvas;
            SettingsManager.Instance.settingsCanvas = settingsCanvas;
            SettingsManager.Instance.Open();
            return;
        }
        if (mainMenuCanvas != null) mainMenuCanvas.SetActive(false);
        if (settingsCanvas != null) settingsCanvas.SetActive(true);
    }

    public void CloseSettings()
    {
        if (SettingsManager.Instance != null) { SettingsManager.Instance.Close(); return; }
        if (settingsCanvas != null) settingsCanvas.SetActive(false);
        if (mainMenuCanvas != null) mainMenuCanvas.SetActive(true);
    }

    public void QuitGame()
    {
        Debug.Log("Hra se ukončuje...");
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}