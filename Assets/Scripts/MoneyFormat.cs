using UnityEngine;

/// <summary>Jednotne formatovani penez. Male castky normalne, velke zkracene (12,3 mil.), aby se text nelamal.</summary>
public static class MoneyFormat
{
    static readonly string[] Suffix = { "", " tis.", " mil.", " mld.", " bil.", " brd.", " trl." };

    public static string Short(float v)
    {
        if (float.IsNaN(v) || float.IsInfinity(v)) return "0";
        if (v < 0.1f) return v.ToString("F3");
        if (v < 100000f) return v.ToString("F2");

        double d = v;
        int i = 0;
        while (d >= 1000.0 && i < Suffix.Length - 1) { d /= 1000.0; i++; }
        string num = d >= 100.0 ? d.ToString("F0") : d >= 10.0 ? d.ToString("F1") : d.ToString("F2");
        return num + Suffix[i];
    }
}
