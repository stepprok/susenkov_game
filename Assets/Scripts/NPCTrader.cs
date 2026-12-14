using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct ItemChanceConfig
{
    public string rewardName;
    public int minCookies;
    public int maxCookies;
    [Range(0.1f, 100f)] public float spawnChanceWeight; // Procentuální / relativní šance (váha) na získání
}

public class NPCTrader : MonoBehaviour
{
    [Header("Nastavení obchodu")]
    public float interactDistance = 3.5f;
    public int numberOfOffers = 3; // Kolik věcí NPC nabízí najednou
    [Tooltip("Šance v %, že NPC nebude chtít obchodovat (losuje se jednou pro každé NPC).")]
    [Range(0f, 100f)] public float refuseChance = 30f;
    private bool? willingToTrade; // null = ještě nelosováno
    private bool leaving;         // už vybuchuje nebo mizí v zemi

    [Header("Násobky cen podle vzácnosti (Běžné zůstávají na 1×)")]
    [Tooltip("Neobvyklé věci (třída 3-4)")]
    public float uncommonPriceMultiplier = 1.5f;
    [Tooltip("Vzácné / epické věci (třída 5-6)")]
    public float rarePriceMultiplier = 2f;
    [Tooltip("Legendární věci (třída 7-8)")]
    public float legendaryPriceMultiplier = 3f;

    [Header("Katalog věcí")]
    [Tooltip("Zapnuto = NPC nabízí stovky věcí z ItemCatalog. Vypnuto = jen původních 36.")]
    public bool useExtendedCatalog = true;

    [Header("Seznam všech předmětů a šancí (Automaticky předvyplněno, když je prázdný)")]
    public List<ItemChanceConfig> allPossibleItems = new List<ItemChanceConfig>();

    // Vzácnost se bere z třídy věci v ItemCatalog (1-2 Běžné, 3-4 Neobvyklé, 5-6 Vzácné, 7-8 Legendární).
    // Věc, která v katalogu není, je Běžná (1×).
    private float PriceMultiplierFor(string itemName)
    {
        int tier = ItemCatalog.TierOf(itemName);
        if (tier >= 7) return legendaryPriceMultiplier;
        if (tier >= 5) return rarePriceMultiplier;
        if (tier >= 3) return uncommonPriceMultiplier;
        return 1f;
    }

    private List<TradeOffer> generatedOffers = new List<TradeOffer>();
    private Transform playerTransform;

    private void Start()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) playerTransform = player.transform;

        // Pokud je seznam prázdný, automaticky ho naplníme všemi vašimi věcmi a šancemi
        if (allPossibleItems.Count == 0)
        {
            InitializeItemsWithChances();
        }

        GenerateOffers();
    }

    private void InitializeItemsWithChances()
    {
        // všechny věci, třídy, ceny a šance jsou v ItemCatalog.cs (a stejné třídy používá výkup ve StallManageru)
        foreach (var it in ItemCatalog.All)
        {
            if (!useExtendedCatalog && !it.original) continue;

            allPossibleItems.Add(new ItemChanceConfig
            {
                rewardName = it.name,
                minCookies = it.minCookies,
                maxCookies = it.maxCookies,
                spawnChanceWeight = useExtendedCatalog ? it.weight : it.weightBase
            });
        }
    }

    private void GenerateOffers()
    {
        generatedOffers.Clear();
        if (allPossibleItems.Count == 0) return;

        List<ItemChanceConfig> availablePool = new List<ItemChanceConfig>(allPossibleItems);
        int count = Mathf.Min(numberOfOffers, availablePool.Count);

        for (int i = 0; i < count; i++)
        {
            ItemChanceConfig chosenConfig = GetRandomItemByChance(availablePool);
            availablePool.Remove(chosenConfig); // Aby NPC nenabízelo dvakrát to samé

            // základní cena z rozsahu min-max, pak násobek podle vzácnosti
            int baseCookies = Random.Range(chosenConfig.minCookies, chosenConfig.maxCookies + 1);
            int finalCookies = Mathf.Max(1, Mathf.RoundToInt(baseCookies * PriceMultiplierFor(chosenConfig.rewardName)));

            TradeOffer offer = new TradeOffer
            {
                rewardName = chosenConfig.rewardName,
                requiredCookies = finalCookies
            };
            generatedOffers.Add(offer);
        }
    }

    // Algoritmus pro výběr na základě procentuální šance (váhy)
    private ItemChanceConfig GetRandomItemByChance(List<ItemChanceConfig> pool)
    {
        float totalWeight = 0f;
        foreach (var item in pool)
        {
            totalWeight += item.spawnChanceWeight;
        }

        float randomValue = Random.Range(0f, totalWeight);
        float currentSum = 0f;

        foreach (var item in pool)
        {
            currentSum += item.spawnChanceWeight;
            if (randomValue <= currentSum)
            {
                return item;
            }
        }

        return pool[0]; // Pojistka
    }

    private void OnMouseDown()
    {
        if (playerTransform == null || leaving) return;

        float distance = Vector3.Distance(playerTransform.position, transform.position);
        if (distance <= interactDistance)
        {
            SFX.Klik();
            if (willingToTrade == null) willingToTrade = Random.value * 100f >= refuseChance;
            if (willingToTrade == false)
            {
                leaving = true;
                TraderUI.Ensure().OpenRefusal(this); // "Nemám zájem."
                NPCEffects.SinkDown(gameObject);
            }
            else if (TraderUI.Instance != null)
                TraderUI.Instance.Open(this, generatedOffers);
            else if (ShopManager.Instance != null)
                ShopManager.Instance.OpenShop(this, generatedOffers);
        }
    }

    public void OnTradeComplete()
    {
        SFX.NakupProdej();
        leaving = true;
        NPCEffects.Explode(gameObject);
        Destroy(gameObject, 0.2f);
        QuestManager.Instance?.NotifyTrade();
    }
}
