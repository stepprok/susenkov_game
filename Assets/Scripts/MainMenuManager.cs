using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuManager : MonoBehaviour
{
    [Header("Panely Canvasů")]
    public GameObject mainMenuCanvas;
    public GameObject settingsCanvas;

    [Header("Tlačítko Pokračovat (nepovinné)")]
    [Tooltip("Když ho přetáhneš sem, skryje se, pokud neexistuje save.")]
    public GameObject continueButton;

    [Header("Účet")]
    [Tooltip("Když prázdné, najde se ve scéně.")]
    public AccountManager accountManager;
    [Tooltip("Vlastní tlačítko. Když prázdné, vytvoří se automaticky v pravém horním rohu menu.")]
    public Button accountButton;
    [Tooltip("Bez přihlášení nejde Hrát ani Pokračovat.")]
    public bool requireAccount = true;

    [Header("Scéna hry")]
    [Tooltip("Když je prázdné, načte se další scéna v Build Profiles.")]
    public string gameScene = "nastaveni";

    private Text accountButtonText;

    private static string SavePath => PlayerProfile.SavePath;
    // i samotná záloha (.bak) se počítá, ať jde pokračovat, i když se hlavní soubor poškodil
    private static bool HasAnySave => File.Exists(SavePath) || File.Exists(SavePath + ".bak");

    private void Start()
{
    PlayerProfile.LoadLast();
    Time.timeScale = 1f;
    Cursor.lockState = CursorLockMode.None;
    Cursor.visible = true;

    if (mainMenuCanvas != null) mainMenuCanvas.SetActive(true);
    if (settingsCanvas != null) settingsCanvas.SetActive(false);

    if (accountManager == null) accountManager = FindFirstObjectByType<AccountManager>();
    RefreshContinueButton();
}

    // ------------------------------------------------ ÚČET
    public void OpenAccount()
{
    if (accountManager == null)
    {
        Debug.LogWarning("MainMenuManager: ve scéně chybí AccountManager.");
        return;
    }
    if (PlayerProfile.IsSet) accountManager.OpenProfile();
    else accountManager.OpenPanel();
}

    public void RefreshContinueButton()
    {
        if (continueButton != null) continueButton.SetActive(HasAnySave);
        if (accountButtonText != null)
            accountButtonText.text = PlayerProfile.IsSet ? PlayerProfile.Nickname.ToUpperInvariant() : "PŘIHLÁSIT SE";
    }

    private bool CheckAccount()
    {
        if (!requireAccount || PlayerProfile.IsSet) return true;
        OpenAccount();
        return false;
    }

    // ------------------------------------------------ HRA
    public void PlayGame()
    {
        if (!CheckAccount()) return;
        SaveManager.LoadOnStart = false;
        SaveManager.NewGameRequested = true;
        SaveManager.ArchiveSave();   // starý save se nemaže, přesune se do Data/Archiv
        LoadGameScene();
    }

    public void ContinueGame()
    {
        if (!CheckAccount()) return;
        if (!HasAnySave) return;
        SaveManager.LoadOnStart = true;
        LoadGameScene();
    }

    private void LoadGameScene()
    {
        if (!string.IsNullOrEmpty(gameScene)) LoadingScreen.Load(gameScene);
        else LoadingScreen.Load(SceneManager.GetActiveScene().buildIndex + 1);
    }

    // ------------------------------------------------ NASTAVENÍ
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
