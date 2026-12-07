using UnityEngine;
using TMPro;

public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance;

    [Header("UI Elementy")]
    public TextMeshProUGUI levelText;

    [Header("Nastaven� levelu")]
    public int currentLevel = 1;
    public int upgradesPerLevel = 1;

    [Header("HUD - n�zev a dokon�en� �rovn�")]
    public string levelName = "Tutori�l";
    public int upgradesToComplete = 10;

    private int totalUpgradesBought = 0;

    public int TotalUpgradesBought => totalUpgradesBought;
    public float CompletionPercent => Mathf.Clamp01(totalUpgradesBought / (float)Mathf.Max(1, upgradesToComplete));

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        UpdateLevelUI();
    }

    public void AddUpgradeProgress()
    {
        totalUpgradesBought++;
        RecalculateLevel();
        UpdateLevelUI();
        Debug.Log($"Level zv��en! Celkem upgrad�: {totalUpgradesBought}, Aktu�ln� Level: {currentLevel}");
    }

    /// <summary>Pou��v� SaveManager po na�ten� hry.</summary>
    public void SetProgress(int upgradesBought)
    {
        totalUpgradesBought = Mathf.Max(0, upgradesBought);
        RecalculateLevel();
        UpdateLevelUI();
    }

    private void RecalculateLevel()
    {
        currentLevel = 1 + (totalUpgradesBought / Mathf.Max(1, upgradesPerLevel));
    }

    private void UpdateLevelUI()
    {
        if (levelText != null)
        {
            levelText.text = $"<b>Level: {currentLevel}</b>\n<size=75%>Upgrady: {totalUpgradesBought}</size>";
        }
    }
}