using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PasswordVault;

/// <summary>Encrypted vault file: AES-256-GCM, key from PBKDF2-SHA256 (600k iterations).</summary>
public sealed class VaultStore
{
    const int SaltSize = 16, NonceSize = 12, TagSize = 16, KeySize = 32;
    const int DefaultIterations = 600_000;
    static readonly byte[] Magic = "PWV1"u8.ToArray();

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PasswordVault", "vault.dat");

    readonly string _path;
    byte[]? _key;
    byte[]? _salt;
    int _iterations = DefaultIterations;

    public VaultData Data { get; private set; } = new();
    public bool IsUnlocked => _key != null;
    public bool Exists => File.Exists(_path);

    public VaultStore(string? path = null) => _path = path ?? DefaultPath;

    static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, KeySize);

    public void Create(string masterPassword)
    {
        _salt = RandomNumberGenerator.GetBytes(SaltSize);
        _iterations = DefaultIterations;
        _key = Derive(masterPassword, _salt, _iterations);
        Data = new VaultData();
        Save();
    }

    /// <summary>Returns false if the password is wrong or the file is corrupt.</summary>
    public bool Unlock(string masterPassword)
    {
        try
        {
            var (data, key, salt, iter) = Decrypt(File.ReadAllBytes(_path), masterPassword);
            Data = data; _key = key; _salt = salt; _iterations = iter;
            return true;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or InvalidDataException)
        {
            return false;
        }
    }

    public void Lock()
    {
        if (_key != null) CryptographicOperations.ZeroMemory(_key);
        _key = null; _salt = null; Data = new VaultData();
    }

    public void ChangeMasterPassword(string newPassword)
    {
        _salt = RandomNumberGenerator.GetBytes(SaltSize);
        _iterations = DefaultIterations;
        if (_key != null) CryptographicOperations.ZeroMemory(_key);
        _key = Derive(newPassword, _salt, _iterations);
        Save();
    }

    public void Save()
    {
        if (_key == null || _salt == null) throw new InvalidOperationException("Vault is locked.");
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var tmp = _path + ".tmp";
        File.WriteAllBytes(tmp, Encrypt());
        File.Move(tmp, _path, overwrite: true); // atomic-ish replace so a crash can't corrupt the vault
    }

    public byte[] Encrypt()
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plain = JsonSerializer.SerializeToUtf8Bytes(Data);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];
        // header (magic + iterations + salt) is authenticated as associated data
        var header = BuildHeader(_iterations, _salt!);
        using (var aes = new AesGcm(_key!, TagSize))
            aes.Encrypt(nonce, plain, cipher, tag, header);
        CryptographicOperations.ZeroMemory(plain);

        using var ms = new MemoryStream();
        ms.Write(header); ms.Write(nonce); ms.Write(tag); ms.Write(cipher);
        return ms.ToArray();
    }

    static byte[] BuildHeader(int iterations, byte[] salt)
    {
        using var ms = new MemoryStream();
        ms.Write(Magic);
        ms.Write(BitConverter.GetBytes(iterations));
        ms.Write(salt);
        return ms.ToArray();
    }

    static (VaultData data, byte[] key, byte[] salt, int iter) Decrypt(byte[] blob, string password)
    {
        int headerLen = Magic.Length + 4 + SaltSize;
        if (blob.Length < headerLen + NonceSize + TagSize || !blob.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new InvalidDataException("Not a vault file.");

        int iter = BitConverter.ToInt32(blob, Magic.Length);
        if (iter < 100_000 || iter > 10_000_000) throw new InvalidDataException("Bad iteration count.");
        var salt = blob.AsSpan(Magic.Length + 4, SaltSize).ToArray();
        var header = blob.AsSpan(0, headerLen);
        var nonce = blob.AsSpan(headerLen, NonceSize);
        var tag = blob.AsSpan(headerLen + NonceSize, TagSize);
        var cipher = blob.AsSpan(headerLen + NonceSize + TagSize);

        var key = Derive(password, salt, iter);
        var plain = new byte[cipher.Length];
        using (var aes = new AesGcm(key, TagSize))
            aes.Decrypt(nonce, cipher, tag, plain, header); // throws CryptographicException on wrong password
        var data = JsonSerializer.Deserialize<VaultData>(plain) ?? new VaultData();
        CryptographicOperations.ZeroMemory(plain);
        return (data, key, salt, iter);
    }

    // ---- backup / restore ----
    public void ExportBackup(string file)
    {
        if (!IsUnlocked) throw new InvalidOperationException("Vault is locked.");
        File.WriteAllBytes(file, Encrypt());
    }

    /// <summary>Merge entries from a backup (needs that backup's master password). Returns number added.</summary>
    public int ImportBackup(string file, string backupPassword)
    {
        var (data, key, _, _) = Decrypt(File.ReadAllBytes(file), backupPassword);
        CryptographicOperations.ZeroMemory(key);
        var have = Data.Entries.Select(e => e.Id).ToHashSet();
        int n = 0;
        foreach (var e in data.Entries)
            if (have.Add(e.Id)) { Data.Entries.Add(e); n++; }
        Save();
        return n;
    }

    /// <summary>Replace the vault file with a backup (used from the lock screen).</summary>
    public void RestoreFile(string file)
    {
        var blob = File.ReadAllBytes(file);
        if (blob.Length < Magic.Length || !blob.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new InvalidDataException("Not a vault backup.");
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllBytes(_path, blob);
    }
}
