using System;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

public static class PlayerProfile
{
    public static string Nickname = "";
    public static string Provider = "local";   // local (jen přezdívka) / ucet (jméno + heslo) / github / itch
    public static string ExternalId = "";
    public static string Token = "";           // jen GitHub
    public static string AvatarUrl = "";

    public static bool IsSet => !string.IsNullOrEmpty(Nickname);

    // Profil se načte hned po spuštění, i když pustíš v editoru rovnou scénu hry
    // (jinak by se postup uložil jako "guest" místo pod přezdívkou).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void LoadOnLaunch() => LoadLast();

    public static string Sanitize(string s)
    {
        return Regex.Replace(s ?? "", @"[^\p{L}\p{N}_\-]", "").ToLowerInvariant();
    }

    public static bool ValidNickname(string s)
    {
        string c = Sanitize(s);
        return c.Length >= 3 && c.Length <= 16;
    }

    // ------------------------------------------------ ULOŽENÝ POSTUP
    //
    // EDITOR:  <persistentDataPath>/Data/...   (stejně jako dřív)
    // BUILD:   <složka s .exe>/Sušenkov_Data/...
    //
    // Na Windows u buildu tedy např.:
    //   C:\Hry\Susenkov\Sušenkov_Data\local_franta.sav
    //
    // Obsah je šifrovaný (viz SaveFile.cs).

    public static string DataFolder
    {
        get
        {
#if UNITY_EDITOR
            // v editoru nech klasickou Unity cestu
            return System.IO.Path.Combine(Application.persistentDataPath, "Data");
#else
            // ve buildu: vedle .exe vytvoř složku Sušenkov_Data
            // Application.dataPath = .../Hra_Data  →  parent = složka s exe
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
            return System.IO.Path.Combine(root, "Sušenkov_Data");
#endif
        }
    }

    static string LegacyFolder =>
        System.IO.Path.Combine(Application.persistentDataPath, "Saves");

    public static string SaveFileName =>
        IsSet ? Provider + "_" + Sanitize(Nickname) + ".sav" : "guest.sav";

    // název v původním formátu (složka Saves), kvůli převodu starých savů
    static string LegacyFileName =>
        IsSet ? "save_" + Provider + "_" + Sanitize(Nickname) + ".json" : "save1.json";

    /// <summary>Plná cesta k savu aktuálního profilu. Složka se vytvoří, starý save se převede.</summary>
    public static string SavePath
    {
        get
        {
            try
            {
                System.IO.Directory.CreateDirectory(DataFolder);
                MigrateLegacy();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Profile] Složku Data se nepodařilo připravit: " + e.Message);
            }
            return System.IO.Path.Combine(DataFolder, SaveFileName);
        }
    }

    /// <summary>Čitelná (nešifrovaná) varianta savu, jen pro vývoj. Viz SaveManager.</summary>
    public static string PlainDebugPath =>
        System.IO.Path.ChangeExtension(SavePath, ".json");

    // Jen v editoru a development buildu: starý nešifrovaný save ze složky Saves se zkopíruje do Data
    // jako .json a SaveManager ho při startu zašifruje. V release buildu se staré savy nepřebírají,
    // protože by šly použít ke cheatování.
    static void MigrateLegacy()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        string plainPath = System.IO.Path.Combine(DataFolder, System.IO.Path.GetFileNameWithoutExtension(SaveFileName) + ".json");
        string newPath = System.IO.Path.Combine(DataFolder, SaveFileName);
        string oldPath = System.IO.Path.Combine(LegacyFolder, LegacyFileName);
        if (System.IO.File.Exists(newPath) || System.IO.File.Exists(plainPath) || !System.IO.File.Exists(oldPath)) return;

        System.IO.File.Copy(oldPath, plainPath);
        Debug.Log("[Profile] Starý save zkopírován k importu: " + oldPath + "  ->  " + plainPath);
#endif
    }

    /// <summary>Otevře složku Data v průzkumníku (hodí se na hledání savů).</summary>
    public static void OpenDataFolder()
    {
        try { System.IO.Directory.CreateDirectory(DataFolder); } catch { }
        Application.OpenURL("file://" + DataFolder.Replace("\\", "/"));
    }

    // ------------------------------------------------ PŘIHLÁŠENÍ
    public static void Set(string nick, string provider, string id = "", string token = "", string avatar = "")
    {
        Nickname = nick; Provider = provider; ExternalId = id; Token = token; AvatarUrl = avatar;
        PlayerPrefs.SetString("profile_nick", nick);
        PlayerPrefs.SetString("profile_provider", provider);
        PlayerPrefs.SetString("profile_id", id);
        PlayerPrefs.SetString("profile_token", Protect(token));
        PlayerPrefs.SetString("profile_avatar", avatar ?? "");
        PlayerPrefs.Save();
    }

    public static void LoadLast()
    {
        Nickname = PlayerPrefs.GetString("profile_nick", "");
        Provider = PlayerPrefs.GetString("profile_provider", "local");
        ExternalId = PlayerPrefs.GetString("profile_id", "");
        Token = Unprotect(PlayerPrefs.GetString("profile_token", ""));
        AvatarUrl = PlayerPrefs.GetString("profile_avatar", "");
    }

    public static void Logout()
    {
        Nickname = ""; Provider = "local"; ExternalId = ""; Token = ""; AvatarUrl = "";
        PlayerPrefs.DeleteKey("profile_nick");
        PlayerPrefs.DeleteKey("profile_provider");
        PlayerPrefs.DeleteKey("profile_id");
        PlayerPrefs.DeleteKey("profile_token");
        PlayerPrefs.DeleteKey("profile_avatar");
        PlayerPrefs.Save();
    }

    // lehké zakódování tokenu (není to šifrování, jen aby nebyl vidět jako čistý text)
    static string Protect(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        byte[] b = Encoding.UTF8.GetBytes(s);
        byte[] k = Encoding.UTF8.GetBytes(SystemInfo.deviceUniqueIdentifier + "susenkov");
        for (int i = 0; i < b.Length; i++) b[i] ^= k[i % k.Length];
        return Convert.ToBase64String(b);
    }

    static string Unprotect(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        try
        {
            byte[] b = Convert.FromBase64String(s);
            byte[] k = Encoding.UTF8.GetBytes(SystemInfo.deviceUniqueIdentifier + "susenkov");
            for (int i = 0; i < b.Length; i++) b[i] ^= k[i % k.Length];
            return Encoding.UTF8.GetString(b);
        }
        catch { return ""; }
    }
}
