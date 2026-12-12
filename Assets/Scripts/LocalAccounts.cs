using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

/// <summary>
/// Účty vytvořené přímo ve hře (jméno + heslo). Jsou uložené jen v tomto počítači
/// v souboru Data/ucty.json. Heslo se neukládá, jen jeho otisk (PBKDF2 se solí).
/// </summary>
public static class LocalAccounts
{
    public const string Provider = "ucet";   // save: Data/ucet_<jmeno>.sav

    const int Iterations = 100000;

    [Serializable] class Account { public string name, salt, hash; }
    [Serializable] class AccountList { public List<Account> accounts = new List<Account>(); }

    static string FilePath => Path.Combine(PlayerProfile.DataFolder, "ucty.json");

    // null = soubor existuje, ale nejde přečíst (pak se nesmí přepsat)
    static AccountList Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AccountList();
            return JsonUtility.FromJson<AccountList>(File.ReadAllText(FilePath));
        }
        catch (Exception e)
        {
            Debug.LogError("[Účet] Nejde přečíst " + FilePath + ": " + e.Message);
            return null;
        }
    }

    static Account Find(AccountList list, string name)
    {
        string key = PlayerProfile.Sanitize(name);
        return list.accounts.Find(a => a.name == key);
    }

    public static bool Exists(string name)
    {
        var list = Load();
        return list != null && Find(list, name) != null;
    }

    /// <summary>Vytvoří účet. Vrací null, když se povedlo, jinak text chyby.</summary>
    public static string Register(string name, string password)
    {
        if (!PlayerProfile.ValidNickname(name)) return "Jméno musí mít 3 až 16 znaků (písmena, čísla, _ a -).";
        if (password == null || password.Length < 4) return "Heslo musí mít aspoň 4 znaky.";

        var list = Load();
        if (list == null) return "Soubor s účty je poškozený.";
        if (Find(list, name) != null) return "Účet s tímto jménem už existuje.";

        var salt = new byte[16];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);

        list.accounts.Add(new Account
        {
            name = PlayerProfile.Sanitize(name),
            salt = Convert.ToBase64String(salt),
            hash = Hash(password, salt)
        });

        try
        {
            Directory.CreateDirectory(PlayerProfile.DataFolder);
            File.WriteAllText(FilePath, JsonUtility.ToJson(list, true));
        }
        catch (Exception e)
        {
            Debug.LogError("[Účet] Uložení selhalo: " + e.Message);
            return "Účet se nepodařilo uložit.";
        }
        return null;
    }

    /// <summary>Ověří heslo. Vrací null, když sedí, jinak text chyby.</summary>
    public static string Check(string name, string password)
    {
        var list = Load();
        if (list == null) return "Soubor s účty je poškozený.";
        var a = Find(list, name);
        if (a == null) return "Takový účet neexistuje. Klikni na VYTVOŘIT ÚČET.";
        try
        {
            if (Hash(password ?? "", Convert.FromBase64String(a.salt)) != a.hash) return "Špatné heslo.";
        }
        catch (FormatException) { return "Soubor s účty je poškozený."; }
        return null;
    }

    static string Hash(string password, byte[] salt)
    {
        using (var k = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256))
            return Convert.ToBase64String(k.GetBytes(32));
    }
}
