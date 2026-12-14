namespace PasswordVault.Tests;

public class LoginMatcherTests
{
    static Entry E(string name, string url = "") => new() { Name = name, Url = url };

    [Theory]
    [InlineData("https://www.github.com/login", "github")]
    [InlineData("accounts.google.com", "google")]
    [InlineData("https://shop.example.co.uk/x", "example")]
    [InlineData("localhost:8080", "localhost")]
    [InlineData("", "")]
    public void HostLabel_PicksTheSiteName(string url, string expected) =>
        Assert.Equal(expected, LoginMatcher.HostLabel(url));

    [Fact]
    public void Match_FindsEntryByNameInWindowTitle()
    {
        var entries = new[] { E("GitHub"), E("Fastmail"), E("Netflix") };
        var hits = LoginMatcher.Match(entries, "Sign in to GitHub - Google Chrome", "chrome");
        Assert.Equal(["GitHub"], hits.Select(e => e.Name));
    }

    [Fact]
    public void Match_FindsEntryByUrlHost()
    {
        var entries = new[] { E("Work mail", "https://mail.fastmail.com"), E("Other", "https://example.org") };
        var hits = LoginMatcher.Match(entries, "Inbox - fastmail - Microsoft Edge", "msedge");
        Assert.Equal(["Work mail"], hits.Select(e => e.Name));
    }

    [Fact]
    public void Match_RanksStrongerMatchFirst()
    {
        var entries = new[] { E("Maple"), E("Bank of Maple", "https://bankofmaple.example") };
        var hits = LoginMatcher.Match(entries, "Bank of Maple - Sign in", "firefox");
        Assert.Equal("Bank of Maple", hits[0].Name);
    }

    [Fact]
    public void Match_NothingForUnrelatedWindow() =>
        Assert.Empty(LoginMatcher.Match([E("GitHub")], "Quarterly report - Excel", "excel"));

    [Fact]
    public void Match_IgnoresVeryShortNames() =>
        Assert.Empty(LoginMatcher.Match([E("go")], "Google Search - Chrome", "chrome"));

    [Theory]
    [InlineData("Sign in to GitHub - Google Chrome", "chrome", "Sign in to GitHub")]
    [InlineData("Login — Mozilla Firefox", "firefox", "Login")]
    [InlineData("Steam", "steam", "Steam")]
    public void SuggestName_StripsBrowserSuffixOrUsesAppName(string title, string process, string expected) =>
        Assert.Equal(expected, LoginMatcher.SuggestName(title, process));

    [Fact]
    public void Settings_RoundTripAndTolerateBadFile()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(dir.FullName, "sub", "settings.json");
            Assert.False(AppSettings.Load(path).MonitorEnabled);          // missing file -> defaults
            new AppSettings { MonitorEnabled = true, MonitorPromptShown = true }.Save(path);
            Assert.True(AppSettings.Load(path).MonitorEnabled);
            Assert.True(AppSettings.Load(path).MonitorPromptShown);
            Assert.False(new AppSettings().MonitorPromptShown);               // the question has not been asked yet by default
            File.WriteAllText(path, "{not json");
            Assert.False(AppSettings.Load(path).MonitorEnabled);          // corrupt file -> defaults
        }
        finally { dir.Delete(true); }
    }
}
