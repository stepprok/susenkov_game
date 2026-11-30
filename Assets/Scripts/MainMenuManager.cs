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

    // Tlačítko "NOVÁ HRA" (nebo původní "HRÁT"): smaže starý save a začne od nuly
    public void PlayGame()
    {
        SaveManager.LoadOnStart = false;
        if (File.Exists(SavePath)) File.Delete(SavePath);
        LoadGameScene();
    }

    // Tlačítko "POKRAČOVAT": načte uloženou hru
    public void ContinueGame()
    {
        if (!File.Exists(SavePath)) return;
        SaveManager.LoadOnStart = true;
        LoadGameScene();
    }

    private void LoadGameScene()
    {
        if (!string.IsNullOrEmpty(gameScene)) SceneManager.LoadScene(gameScene);
        else SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex + 1);
    }

    public void OpenSettings()
    {
        if (mainMenuCanvas != null) mainMenuCanvas.SetActive(false);
        if (settingsCanvas != null) settingsCanvas.SetActive(true);
    }

    public void CloseSettings()
    {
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