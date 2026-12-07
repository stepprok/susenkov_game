using System;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

public static class PlayerProfile
{
    public static string Nickname = "";
    public static string Provider = "local";   // local / github / itch
    public static string ExternalId = "";
    public static string Token = "";           // jen GitHub
    public static string AvatarUrl = "";

    public static bool IsSet => !string.IsNullOrEmpty(Nickname);

    public static string Sanitize(string s)
    {
        return Regex.Replace(s ?? "", @"[^\p{L}\p{N}_\-]", "").ToLowerInvariant();
    }

    public static bool ValidNickname(string s)
    {
        string c = Sanitize(s);
        return c.Length >= 3 && c.Length <= 16;
    }

    public static string SaveFileName =>
        IsSet ? "save_" + Provider + "_" + Sanitize(Nickname) + ".json" : "save1.json";

    public static string SavePath =>
        System.IO.Path.Combine(Application.persistentDataPath, "Saves", SaveFileName);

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