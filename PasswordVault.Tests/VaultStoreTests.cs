using System.Security.Cryptography;

namespace PasswordVault.Tests;

public sealed class VaultStoreTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "pwv-tests-" + Guid.NewGuid());
    string PathFor(string name) => Path.Combine(_dir, name);

    public VaultStoreTests() => Directory.CreateDirectory(_dir);
    public void Dispose() => Directory.Delete(_dir, recursive: true);

    const string Master = "correct horse battery";

    VaultStore NewVault(string file = "vault.dat")
    {
        var s = new VaultStore(PathFor(file));
        s.Create(Master);
        return s;
    }

    [Fact]
    public void Create_ThenUnlock_RoundTripsEntries()
    {
        var s = NewVault();
        s.Data.Entries.Add(new Entry { Name = "Site", Username = "me", Password = "p@ss", Notes = "n" });
        s.Save(); s.Lock();

        var s2 = new VaultStore(PathFor("vault.dat"));
        Assert.True(s2.Unlock(Master));
        var e = Assert.Single(s2.Data.Entries);
        Assert.Equal("Site", e.Name);
        Assert.Equal("p@ss", e.Password);
    }

    [Fact]
    public void Unlock_WrongPassword_Fails()
    {
        NewVault().Lock();
        var s = new VaultStore(PathFor("vault.dat"));
        Assert.False(s.Unlock("wrong password!"));
        Assert.False(s.IsUnlocked);
    }

    [Fact]
    public void Unlock_TamperedFile_Fails()
    {
        NewVault().Lock();
        var path = PathFor("vault.dat");
        var bytes = File.ReadAllBytes(path);
        bytes[^1] ^= 1;                       // ciphertext
        File.WriteAllBytes(path, bytes);
        Assert.False(new VaultStore(path).Unlock(Master));
    }

    [Fact]
    public void Unlock_TamperedHeader_Fails()
    {
        NewVault().Lock();
        var path = PathFor("vault.dat");
        var bytes = File.ReadAllBytes(path);
        bytes[10] ^= 1;                       // salt byte, authenticated as AAD
        File.WriteAllBytes(path, bytes);
        Assert.False(new VaultStore(path).Unlock(Master));
    }

    [Fact]
    public void Unlock_GarbageFile_FailsWithoutThrowing()
    {
        File.WriteAllBytes(PathFor("vault.dat"), new byte[] { 1, 2, 3 });
        Assert.False(new VaultStore(PathFor("vault.dat")).Unlock(Master));
    }

    [Fact]
    public void FileContents_DoNotContainPlaintext()
    {
        var s = NewVault();
        s.Data.Entries.Add(new Entry { Name = "UniqueSiteName", Password = "UniquePassword123" });
        s.Save();
        var text = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(PathFor("vault.dat")));
        Assert.DoesNotContain("UniqueSiteName", text);
        Assert.DoesNotContain("UniquePassword123", text);
    }

    [Fact]
    public void Save_UsesFreshNonceEachTime()
    {
        var s = NewVault();
        var a = File.ReadAllBytes(PathFor("vault.dat"));
        s.Save();
        var b = File.ReadAllBytes(PathFor("vault.dat"));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void ChangeMasterPassword_OldFailsNewWorks()
    {
        var s = NewVault();
        s.Data.Entries.Add(new Entry { Name = "x" });
        s.ChangeMasterPassword("a brand new passphrase");
        s.Lock();

        var s2 = new VaultStore(PathFor("vault.dat"));
        Assert.False(s2.Unlock(Master));
        Assert.True(s2.Unlock("a brand new passphrase"));
        Assert.Single(s2.Data.Entries);
    }

    [Fact]
    public void Lock_ClearsDataAndKey()
    {
        var s = NewVault();
        s.Data.Entries.Add(new Entry { Name = "x" });
        s.Lock();
        Assert.False(s.IsUnlocked);
        Assert.Empty(s.Data.Entries);
        Assert.Throws<InvalidOperationException>(() => s.Save());
    }

    [Fact]
    public void ImportBackup_MergesOnlyNewEntries()
    {
        var a = NewVault("a.dat");
        var shared = new Entry { Name = "shared" };
        a.Data.Entries.Add(shared);
        a.Data.Entries.Add(new Entry { Name = "only-in-a" });
        a.Save();
        a.ExportBackup(PathFor("backup.pwv"));

        var b = NewVault("b.dat");
        b.Data.Entries.Add(shared);           // same Id already present
        b.Save();

        Assert.Equal(1, b.ImportBackup(PathFor("backup.pwv"), Master));
        Assert.Equal(2, b.Data.Entries.Count);
    }

    [Fact]
    public void ImportBackup_WrongPassword_Throws()
    {
        var a = NewVault("a.dat");
        a.ExportBackup(PathFor("backup.pwv"));
        var b = NewVault("b.dat");
        Assert.ThrowsAny<CryptographicException>(() => b.ImportBackup(PathFor("backup.pwv"), "nope nope nope"));
    }

    [Fact]
    public void RestoreFile_ThenUnlock_Works()
    {
        var a = NewVault("a.dat");
        a.Data.Entries.Add(new Entry { Name = "kept" });
        a.Save();
        a.ExportBackup(PathFor("backup.pwv"));

        var fresh = new VaultStore(PathFor("restored.dat"));
        fresh.RestoreFile(PathFor("backup.pwv"));
        Assert.True(fresh.Unlock(Master));
        Assert.Equal("kept", Assert.Single(fresh.Data.Entries).Name);
    }

    [Fact]
    public void RestoreFile_RejectsNonVault()
    {
        File.WriteAllText(PathFor("junk.txt"), "hello world, not a vault");
        var s = new VaultStore(PathFor("target.dat"));
        Assert.Throws<InvalidDataException>(() => s.RestoreFile(PathFor("junk.txt")));
        Assert.False(s.Exists);
    }
}
