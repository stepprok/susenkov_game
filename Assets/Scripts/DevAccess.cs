using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

/// <summary>
/// Kdo smi do developer menu. Pravidla:
///  0) V Unity editoru (UNITY_EDITOR) je kontrola preskocena - hrac je vzdy developer.
///     Tento bypass se kompiluje jen do editoru, v buildu hry neexistuje.
///  1) V buildu se hrac musi prihlasit pres GitHub a prihlaseni musi v TETO relaci potvrdit GitHub API (token),
///     takze pouha prezdivka "stepprok" v lokalnim uctu nestaci;
///  2) hash jeho GitHub loginu musi byt v seznamu nize (jmena nejsou v kodu citelna, jen SHA-256 se solí).
/// Pridani dalsiho vyvojare: vypocitej sha256("susenkov-dev-v1|" + login_malymi_pismeny) a pridej hash do Allowed.
/// POZOR: klient hry nikdy neni 100% bezpecny - kdo uplne prepise hru ve svem PC, muze kontrolu obejit.
/// Menu ale meni jen jeho vlastni lokalni save. Pokud budes mit online zebricek, over ho na serveru.
/// </summary>
public static class DevAccess
{
    const string Salt = "susenkov-dev-v1|";

    static readonly string[] Allowed =
    {
        "ce02e4d0317469e6eabc5bf09e7dbe083c0c1c9f249accc11cd22b6112daf3aa",
        "675509cc87cfb80205bb50c863c337d2520601ac746f2bef2b67ad80ba93283a",
    };

    // login, ktery GitHub potvrdil v teto relaci (nikdy se neuklada na disk)
    static string verifiedLogin;
    static bool verifiedAllowed;

    /// <summary>Zavolej po uspesnem dotazu na api.github.com/user (token platny).</summary>
    public static void OnGitHubVerified(string login)
    {
        verifiedLogin = PlayerProfile.Sanitize(login);
        string h = Hash(login);
        verifiedAllowed = false;
        foreach (var a in Allowed)
            if (string.Equals(a, h, StringComparison.Ordinal)) { verifiedAllowed = true; break; }
    }

    public static void Clear() { verifiedLogin = null; verifiedAllowed = false; }

    public static bool IsDeveloper
    {
        get
        {
#if UNITY_EDITOR
            // V Unity editoru je hrac vzdy developer (bez prihlaseni pres GitHub).
            return true;
#else
            return verifiedAllowed
                && PlayerProfile.IsSet
                && PlayerProfile.Provider == "github"
                && PlayerProfile.Sanitize(PlayerProfile.Nickname) == verifiedLogin;
#endif
        }
    }

    static string Hash(string login)
    {
        string s = Salt + (login ?? "").Trim().ToLowerInvariant();
        using (var sha = SHA256.Create())
        {
            var b = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
            var sb = new StringBuilder(64);
            foreach (var x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }
    }
}
