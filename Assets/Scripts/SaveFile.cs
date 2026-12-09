using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

/// <summary>
/// Šifrovaný formát savu: AES-256-CBC + HMAC-SHA256 (encrypt-then-MAC).
///
///   soubor = "SKS1" | IV (16 B) | šifrovaný JSON | HMAC (32 B)
///
/// Bez klíče se obsah nedá přečíst a každá změna (i o jediný bajt) shodí HMAC,
/// takže hra takový soubor odmítne. Klíč je navíc svázaný s profilem, takže save
/// jednoho profilu nejde zkopírovat jinému.
///
/// Čte a zapisuje se přes tuhle třídu z SaveManageru i z AccountManageru.
/// </summary>
public static class SaveFile
{
    // ─────────────────────────────────────────────────────────────────────
    //  TAJNÝ KLÍČ: tohle si před vydáním hry změň na vlastní náhodné hodnoty
    //  (2 × 32 bajtů). Klíč = A xor B. Po změně se starší savy přestanou číst.
    // ─────────────────────────────────────────────────────────────────────
    static readonly byte[] KeyA =
    {
        0x19, 0x3F, 0x34, 0x14, 0x60, 0x7D, 0xF5, 0x44, 0x3C, 0x75, 0xAA, 0xDB, 0x2C, 0x27, 0x46, 0x99,
        0x0B, 0xE9, 0x30, 0x1D, 0xBE, 0xA1, 0x38, 0xC5, 0xE7, 0x66, 0x1B, 0x98, 0x1A, 0x01, 0x1E, 0x17
    };
    static readonly byte[] KeyB =
    {
        0x4E, 0xA2, 0x7C, 0x81, 0x3E, 0x14, 0x5B, 0x69, 0xFB, 0x61, 0x78, 0xFF, 0x68, 0x4C, 0xA7, 0x7F,
        0xB2, 0x22, 0x7C, 0xED, 0xD9, 0x13, 0x84, 0xDA, 0x86, 0x28, 0x86, 0x73, 0x85, 0xCD, 0x55, 0x7C
    };

    static readonly byte[] Magic = { (byte)'S', (byte)'K', (byte)'S', (byte)'1' };
    const int IvLen = 16, MacLen = 32;

    // odvozené klíče se drží v paměti, ať se nepočítají při každém čtení
    static string cachedContext;
    static byte[] cachedEnc, cachedMac;

    // klíč se váže na aktuální profil (provider + přezdívka, nepřihlášený = "guest")
    static string Context =>
        PlayerProfile.IsSet ? PlayerProfile.Provider + "|" + PlayerProfile.Sanitize(PlayerProfile.Nickname) : "guest";

    static void DeriveKeys(out byte[] enc, out byte[] mac)
    {
        string ctx = Context;
        if (cachedContext != ctx)
        {
            var secret = new byte[KeyA.Length];
            for (int i = 0; i < secret.Length; i++) secret[i] = (byte)(KeyA[i] ^ KeyB[i]);

            using (var h = new HMACSHA256(secret))
            {
                cachedEnc = h.ComputeHash(Encoding.UTF8.GetBytes("enc|" + ctx));
                cachedMac = h.ComputeHash(Encoding.UTF8.GetBytes("mac|" + ctx));
            }
            cachedContext = ctx;
        }
        enc = cachedEnc; mac = cachedMac;
    }

    // ───────────────────────── PUBLIC API ─────────────────────────

    /// <summary>SaveData → šifrované bajty k zapsání do souboru.</summary>
    public static byte[] Pack(SaveData d)
    {
        byte[] plain = Encoding.UTF8.GetBytes(JsonUtility.ToJson(d, false));
        DeriveKeys(out byte[] encKey, out byte[] macKey);

        byte[] iv, cipher;
        using (var aes = Aes.Create())
        {
            aes.KeySize = 256;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = encKey;
            aes.GenerateIV();
            iv = aes.IV;
            using (var enc = aes.CreateEncryptor())
                cipher = enc.TransformFinalBlock(plain, 0, plain.Length);
        }

        var body = new byte[Magic.Length + IvLen + cipher.Length];
        Buffer.BlockCopy(Magic, 0, body, 0, Magic.Length);
        Buffer.BlockCopy(iv, 0, body, Magic.Length, IvLen);
        Buffer.BlockCopy(cipher, 0, body, Magic.Length + IvLen, cipher.Length);

        byte[] mac;
        using (var h = new HMACSHA256(macKey)) mac = h.ComputeHash(body);

        var result = new byte[body.Length + MacLen];
        Buffer.BlockCopy(body, 0, result, 0, body.Length);
        Buffer.BlockCopy(mac, 0, result, body.Length, MacLen);
        return result;
    }

    /// <summary>Šifrované bajty → SaveData. Vrací null, když je soubor poškozený nebo upravený.</summary>
    public static SaveData Unpack(byte[] raw)
    {
        try
        {
            if (raw == null || raw.Length < Magic.Length + IvLen + 16 + MacLen) return null;
            for (int i = 0; i < Magic.Length; i++)
                if (raw[i] != Magic[i]) return null;

            DeriveKeys(out byte[] encKey, out byte[] macKey);

            // 1) nejdřív ověřit HMAC (než se cokoliv dešifruje)
            int bodyLen = raw.Length - MacLen;
            var body = new byte[bodyLen];
            Buffer.BlockCopy(raw, 0, body, 0, bodyLen);

            byte[] expected;
            using (var h = new HMACSHA256(macKey)) expected = h.ComputeHash(body);

            int diff = 0;
            for (int i = 0; i < MacLen; i++) diff |= expected[i] ^ raw[bodyLen + i];
            if (diff != 0) return null;   // soubor byl změněn, nebo patří jinému profilu

            // 2) dešifrovat
            var iv = new byte[IvLen];
            Buffer.BlockCopy(raw, Magic.Length, iv, 0, IvLen);
            int cipherLen = bodyLen - Magic.Length - IvLen;
            var cipher = new byte[cipherLen];
            Buffer.BlockCopy(raw, Magic.Length + IvLen, cipher, 0, cipherLen);

            byte[] plain;
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = encKey;
                aes.IV = iv;
                using (var dec = aes.CreateDecryptor())
                    plain = dec.TransformFinalBlock(cipher, 0, cipher.Length);
            }

            return JsonUtility.FromJson<SaveData>(Encoding.UTF8.GetString(plain));
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Načte a dešifruje save ze souboru (null = neexistuje, je poškozený nebo upravený).</summary>
    public static SaveData Read(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var d = Unpack(File.ReadAllBytes(path));
            if (d == null)
                Debug.LogWarning("[Save] Soubor je poškozený, upravený nebo patří jinému profilu: " + path);
            return d;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Save] Soubor se nepodařilo přečíst (" + path + "): " + e.Message);
            return null;
        }
    }

    /// <summary>Čitelný JSON (jen pro vývoj: export a import v editoru / development buildu).</summary>
    public static string ToReadableJson(SaveData d) => JsonUtility.ToJson(d, true);
}
