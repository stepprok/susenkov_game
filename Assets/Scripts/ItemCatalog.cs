using System;
using System.Collections.Generic;

/// <summary>
/// Jeden společný seznam všech věcí ve hře: jejich třída (vzácnost 1-8) a rozsah ceny v sušenkách
/// pro obchod NPC. Čtou z něj:
///   - StallManager (výkupní ceny: třída věci určuje, kolik za ni dostaneš)
///   - NPCTrader    (co NPC nabízí a za kolik sušenek)
///
/// Novou věc přidáš jedním řádkem v BuildNew(), např.  Auto(3, "Hrnec Lopata");
/// Třídy: 1-2 Běžné, 3-4 Neobvyklé, 5-6 Vzácné (epické), 7-8 Legendární.
/// Názvy musí odpovídat názvům věcí ve hře (ceník se hledá podle části názvu).
/// </summary>
public static class ItemCatalog
{
    public struct Item
    {
        public string name;
        public int tier;          // 1-8
        public int minCookies;    // cena v obchodě NPC (sušenky)
        public int maxCookies;
        public float weight;      // relativní šance v nabídce NPC (všechny věci)
        public float weightBase;  // relativní šance, když se nabízí jen původních ~40 věcí
        public bool original;     // true = věc, která ve hře byla od začátku
    }

    // Kolik % nabídek NPC připadá na danou třídu (1-8). Váhy jednotlivých věcí se z toho dopočítají.
    static readonly float[] ShareByTier = { 20f, 22f, 20f, 14f, 10f, 7f, 4f, 3f };

    // Rozsah ceny pro nové věci podle třídy (původní věci mají vlastní ceny)
    static readonly int[] MinByTier = { 2, 3, 8, 12, 20, 28, 40, 50 };
    static readonly int[] MaxByTier = { 5, 7, 16, 22, 35, 50, 70, 85 };

    static List<Item> all;
    static Dictionary<string, int> tierByName;

    public static IReadOnlyList<Item> All { get { Ensure(); return all; } }

    /// <summary>Třída věci (1-8), nebo 0, když věc v katalogu není.</summary>
    public static int TierOf(string name)
    {
        Ensure();
        if (string.IsNullOrEmpty(name)) return 0;
        return tierByName.TryGetValue(name, out int t) ? t : 0;
    }

    static void Ensure()
    {
        if (all != null) return;
        all = new List<Item>(600);
        tierByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        BuildOriginals();
        BuildNew();
        Balance();
    }

    static void Add(string name, int tier, int min, int max, bool original)
    {
        if (tierByName.ContainsKey(name)) return;   // duplicity se ignorují
        tier = Math.Max(1, Math.Min(8, tier));
        tierByName[name] = tier;
        all.Add(new Item { name = name, tier = tier, minCookies = min, maxCookies = max, original = original });
    }

    static void Fixed(string name, int tier, int min, int max) { Add(name, tier, min, max, true); }

    // názvy odděl mezerou; cena se vezme podle třídy
    static void Auto(int tier, string names)
    {
        foreach (var n in names.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            Add(n, tier, MinByTier[tier - 1], MaxByTier[tier - 1], false);
    }

    // Váhy: každá třída dostane svůj podíl nabídek (ShareByTier), rozdělený rovnoměrně mezi její věci.
    static void Balance()
    {
        var count = new int[8];
        var countBase = new int[8];
        foreach (var it in all)
        {
            count[it.tier - 1]++;
            if (it.original) countBase[it.tier - 1]++;
        }

        for (int i = 0; i < all.Count; i++)
        {
            var it = all[i];
            int ti = it.tier - 1;
            it.weight = ShareByTier[ti] * 10f / count[ti];
            it.weightBase = it.original ? ShareByTier[ti] * 10f / countBase[ti] : 0f;
            all[i] = it;
        }
    }

    // ---------------------------------------------------------------- původní věci (ceny beze změny)
    static void BuildOriginals()
    {
        Fixed("RoughKnife", 1, 2, 5);
        Fixed("RoughHoe", 1, 2, 5);
        Fixed("Bowl", 1, 2, 4);
        Fixed("Plate", 1, 2, 4);
        Fixed("RoughPickaxe", 2, 3, 6);
        Fixed("RoughAxe", 2, 3, 6);
        Fixed("RoughShovel", 2, 3, 6);
        Fixed("RoughHammer", 2, 3, 6);
        Fixed("RoughSpear", 2, 4, 7);
        Fixed("Bag", 2, 5, 10);
        Fixed("Vase", 2, 5, 10);
        Fixed("Barrel", 2, 6, 12);
        Fixed("MetalKnife", 3, 8, 15);
        Fixed("MetalPickaxe", 3, 10, 18);
        Fixed("MetalAxe", 3, 10, 18);
        Fixed("MetalShovel", 3, 9, 16);
        Fixed("MetalHoe", 3, 8, 14);
        Fixed("MetalHammer", 3, 10, 18);
        Fixed("WoodenBat", 3, 8, 15);
        Fixed("WallLamp", 3, 8, 15);
        Fixed("CeilingLamp", 3, 10, 18);
        Fixed("BarnFork", 3, 10, 18);
        Fixed("MetalSpear", 4, 12, 20);
        Fixed("ClaveHammer", 4, 12, 22);
        Fixed("MetalBat", 4, 14, 25);
        Fixed("Steampunk", 4, 12, 22);
        Fixed("Chest", 4, 15, 25);
        Fixed("Flute", 4, 15, 28);
        Fixed("GolfBat", 5, 20, 35);
        Fixed("GolfClub", 5, 20, 35);
        Fixed("PanFlute", 5, 18, 32);
        Fixed("Guitar", 6, 25, 45);
        Fixed("Katana", 6, 30, 50);
        Fixed("Wand", 7, 35, 60);
        Fixed("Scythe", 7, 40, 70);
        Fixed("Staff", 8, 45, 80);
    }

    // ---------------------------------------------------------------- nové věci
    static void BuildNew()
    {
        // ===== Třída 1: běžné (domácnost, jídlo, základní materiál) =====
        Auto(1, "ShallowPlate SimpleCup SimpleMug WoodenSpoon WoodenLadle WoodenBucket ClayJug ClayPot ClayCup ");
        Auto(1, "ClayBowl Candle Torch Rope Twine Sack Basket Broom Rag ");
        Auto(1, "SoapBar Comb Brick Pebble Stick OakLog Feather Bone Needle ");
        Auto(1, "Thimble Button Spool Cork Funnel TinCan GlassBottle WoodenPlank Nail ");
        Auto(1, "Apple Bread Carrot Potato Egg Cheese Fish Mushroom Berries ");
        Auto(1, "Turnip Onion Cabbage Corn WheatSheaf MilkBottle FlourSack Pear Plum ");
        Auto(1, "Cherry Radish Leek Garlic Walnut Acorn Pinecone Seashell Twig ");
        Auto(1, "Clay Sand Flint Wool ");

        // ===== Třída 2: běžné (nářadí, kuchyň, oblečení, hračky, rudy) =====
        Auto(2, "Horseshoe Lantern OilLamp Candlestick WoodenShield Slingshot Sickle Pitchfork GardenRake ");
        Auto(2, "Handsaw Chisel Pliers Wrench BlacksmithTongs Crowbar FishingRod FishingNet Teapot ");
        Auto(2, "Kettle FryingPan CookingPot TinMug WaterFlask Canteen Backpack Satchel CoinPurse ");
        Auto(2, "WoodenCrate WoodenBox WoodenStool LeatherHat LeatherBoots WoolGloves WoolScarf LeatherBelt HoneyJar ");
        Auto(2, "SpongeCake ApplePie Sausage HamHock Pumpkin Watermelon CiderJug BeerMug JamJar ");
        Auto(2, "ButterBlock SugarSack SaltShaker Pillow Blanket LinenTowel Dustpan Washboard Clothespin ");
        Auto(2, "Matchbox Whistle BoneDice PlayingCards ToyBlock RagDoll PaperKite RubberBall Marbles ");
        Auto(2, "WoodenYoyo JigsawPuzzle CopperOre TinOre CoalLump Sulfur ");

        // ===== Třída 3: neobvyklé =====
        Auto(3, "Cauldron MetalBucket Quiver Scissors Sledgehammer HedgeShears Lockpick GardenSpade Compass ");
        Auto(3, "Hourglass Candelabra OilLantern BrassBell HuntingHorn WarDrum Tambourine Harmonica Ocarina ");
        Auto(3, "TravelerCloak WoolCoat LinenTunic LeatherArmor LeatherHelmet Saddle Bridle WineBottle MeadFlask ");
        Auto(3, "CheeseWheel RoastChicken OldBook Scroll OldMap Journal FeatherQuill InkBottle WoolRug ");
        Auto(3, "Curtain WoodenChair WoodenTable ParkBench WallShelf HandMirror BronzeMedal SilverCoin IronOre ");
        Auto(3, "IronBar CopperBar BronzeBar QuartzCrystal AmberStone HealingPotion ManaPotion StaminaPotion ");

        // ===== Třída 4: neobvyklé =====
        Auto(4, "IronAnvil Workbench Wardrobe WoodenBed Chandelier Painting GlobeMap PocketWatch Telescope ");
        Auto(4, "WizardHat WitchBroom Violin OldLute Trumpet OldBanjo Mandolin Xylophone SilverRing ");
        Auto(4, "Necklace Bracelet Goblet Trophy GoldCoin SilverBar SteelBar SilverOre JadeStone ");
        Auto(4, "GarnetGem TopazGem AmethystGem SpeedPotion StrengthPotion MagicInkwell Compendium ");

        // ===== Třída 5: vzácné (epické) =====
        Auto(5, "Statue Accordion Saxophone OldCello Trombone Bagpipes MusicBox GoldRing GoldNecklace ");
        Auto(5, "GoldBar GoldOre GoldGoblet Chalice Amulet Talisman RuneStone Spellbook WizardRobe ");
        Auto(5, "InvisibilityPotion Elixir TreasureMap JewelBox AncientCoin SkullGoblet OpalGem PearlGem RubyGem ");
        Auto(5, "SapphireGem ");

        // ===== Třída 6: vzácné (epické) =====
        Auto(6, "GrandfatherClock ConcertHarp GoldenChest GoldCrown JewelTiara EmeraldGem DiamondGem Grimoire CrystalBall ");
        Auto(6, "MagicRing MagicCloak MagicOrb AncientRelic AncientTablet TitaniumBar PlatinumBar ");

        // ===== Třída 7: legendární =====
        Auto(7, "MythrilBar PhoenixFeather PhoenixTear DragonScale GoldenIdol CursedChest RoyalScepter ArchmageStaff ShadowCloak ");
        Auto(7, "MoonStone SunStone VoidShard ");

        // ===== Třída 8: legendární =====
        Auto(8, "DragonEgg UnicornHorn HolyGrail CrownOfKings CelestialOrb WorldTreeSeed StarFragment ");

        // ===== Materiál × typ (např. IronAxe, GoldSword, DragonShield) =====
        string[] matName = { "Copper", "Bronze", "Iron", "Steel", "Silver", "Gold", "Titanium", "Diamond", "Obsidian", "Mythril", "Crystal", "Dragon", "Celestial" };
        int[] matTier = { 3, 3, 4, 4, 5, 5, 6, 6, 6, 7, 7, 8, 8 };
        string[] types = { "Knife", "Pickaxe", "Axe", "Spear", "Shovel", "Hoe", "Hammer", "Sword", "Dagger", "Mace", "Bow", "Shield", "Helmet", "Armor" };
        for (int m = 0; m < matName.Length; m++)
            foreach (var t in types)
                Auto(matTier[m], matName[m] + t);
    }
}
