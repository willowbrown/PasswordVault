using System.Security.Cryptography;

namespace PasswordVault;

public sealed record GeneratorOptions(
    int Length = 20,
    bool Upper = true,
    bool Lower = true,
    bool Digits = true,
    bool Symbols = true,
    bool AvoidLookAlikes = false);

public static class PasswordGenerator
{
    const string Upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    const string Lower = "abcdefghijklmnopqrstuvwxyz";
    const string Digits = "0123456789";
    const string Symbols = "!@#$%^&*()-_=+[]{};:,.?/~";
    const string LookAlikes = "0O1lI|";

    static List<string> Sets(GeneratorOptions o)
    {
        var sets = new List<string>();
        void Add(bool on, string s)
        {
            if (!on) return;
            if (o.AvoidLookAlikes) s = new string(s.Where(c => !LookAlikes.Contains(c)).ToArray());
            sets.Add(s);
        }
        Add(o.Upper, Upper); Add(o.Lower, Lower); Add(o.Digits, Digits); Add(o.Symbols, Symbols);
        return sets;
    }

    /// <summary>Cryptographically secure password with at least one char from each chosen set.</summary>
    public static string Generate(GeneratorOptions o)
    {
        var sets = Sets(o);
        if (sets.Count == 0) return "";
        int len = Math.Max(o.Length, sets.Count);
        string all = string.Concat(sets);

        var chars = new List<char>(len);
        foreach (var s in sets) chars.Add(s[RandomNumberGenerator.GetInt32(s.Length)]);
        while (chars.Count < len) chars.Add(all[RandomNumberGenerator.GetInt32(all.Length)]);

        RandomNumberGenerator.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(chars));
        return new string(chars.ToArray());
    }

    public static double EntropyBits(GeneratorOptions o, int length)
    {
        int pool = Sets(o).Sum(s => s.Length);
        return pool == 0 ? 0 : Math.Log2(pool) * length;
    }

    /// <summary>Rough estimate for an existing password.</summary>
    public static double EstimateBits(string p)
    {
        int pool = 0;
        if (p.Any(char.IsLower)) pool += 26;
        if (p.Any(char.IsUpper)) pool += 26;
        if (p.Any(char.IsDigit)) pool += 10;
        if (p.Any(c => !char.IsLetterOrDigit(c))) pool += 28;
        return pool == 0 ? 0 : Math.Log2(pool) * p.Length;
    }
}
