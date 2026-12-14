namespace PasswordVault;

public sealed class Entry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string Url { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTime Updated { get; set; } = DateTime.UtcNow;
}

public sealed class VaultData
{
    public List<Entry> Entries { get; set; } = new();
}
