namespace PasswordVault;

/// <summary>Works out which saved logins belong to the window a password field is in.</summary>
public static class LoginMatcher
{
    static readonly string[] BrowserProcesses = ["chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "iexplore"];
    static readonly string[] BrowserSuffixes =
        ["Google Chrome", "Microsoft Edge", "Mozilla Firefox", "Brave", "Opera", "Vivaldi", "Chromium"];

    public static bool IsBrowser(string processName) =>
        BrowserProcesses.Contains(processName, StringComparer.OrdinalIgnoreCase);

    /// <summary>Entries that look like they belong to this window, best match first.</summary>
    public static IReadOnlyList<Entry> Match(IEnumerable<Entry> entries, string windowTitle, string processName) =>
        entries.Select(e => (Entry: e, Score: Score(e, windowTitle, processName)))
               .Where(x => x.Score > 0)
               .OrderByDescending(x => x.Score)
               .ThenBy(x => x.Entry.Name, StringComparer.CurrentCultureIgnoreCase)
               .Select(x => x.Entry)
               .ToList();

    static int Score(Entry e, string title, string process)
    {
        int score = 0;
        var name = e.Name.Trim();
        if (name.Length >= 3)
        {
            if (Has(title, name)) score += 4;
            if (Has(process, name)) score += 4;
            // any distinctive word of the name ("Bank of Maple" -> "Maple")
            score += name.Split([' ', '-', '_', '.'], StringSplitOptions.RemoveEmptyEntries)
                         .Count(w => w.Length >= 4 && Has(title, w));
        }
        var label = HostLabel(e.Url);
        if (label.Length >= 3 && (Has(title, label) || Has(process, label))) score += 3;
        return score;
    }

    static bool Has(string haystack, string needle) =>
        haystack.Contains(needle, StringComparison.CurrentCultureIgnoreCase);

    /// <summary>"https://www.accounts.github.com/x" -> "github"; "" when there is no usable host.</summary>
    public static string HostLabel(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        var s = url.Trim();
        if (!s.Contains("://")) s = "https://" + s;
        if (!Uri.TryCreate(s, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host)) return "";
        var parts = uri.Host.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1) return parts[0];
        // co.uk / com.au style endings
        if (parts.Length >= 3 && parts[^1].Length == 2 && parts[^2].Length <= 3) return parts[^3];
        return parts[^2];
    }

    /// <summary>A starting point for the name of a new entry; the user can edit it.</summary>
    public static string SuggestName(string windowTitle, string processName)
    {
        if (!IsBrowser(processName))
            return processName.Length == 0 ? windowTitle.Trim()
                 : char.ToUpper(processName[0]) + processName[1..];
        var t = windowTitle.Trim();
        foreach (var b in BrowserSuffixes)
            foreach (var sep in new[] { " - ", " – ", " — " })
                if (t.EndsWith(sep + b, StringComparison.OrdinalIgnoreCase)) { t = t[..^(sep.Length + b.Length)]; break; }
        return t.Trim();
    }
}
