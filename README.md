# Password Vault

[![Build](https://github.com/willowbrown/PasswordVault/actions/workflows/build.yml/badge.svg)](https://github.com/willowbrown/PasswordVault/actions/workflows/build.yml)

A local, offline password generator and manager for Windows, written in C# (WinForms, .NET 10).

By Wil Brown, 2027.

## Features

- **Password generator** – length 8–64, upper/lower/digits/symbols, optional "no look-alikes" (`0O1lI|`). Uses `RandomNumberGenerator`, guarantees at least one character from every selected set, and shows an entropy estimate.
- **Encrypted vault** – add, edit, search and delete entries (name, username, password, URL, notes). Weak passwords are flagged.
- **Clipboard safety** – copied values are cleared after 30 seconds and are excluded from Windows clipboard history.
- **Auto-lock** – locks after 5 minutes of inactivity.
- **Backups** – export an encrypted backup, import one to merge entries, or restore one from the lock screen.
- **Change master password** – re-encrypts the vault with a fresh salt.

## Requirements

- Windows 10/11
- Visual Studio 2026 (or the .NET 10 SDK) to build

## Build and run

Open `PasswordVault.slnx` in Visual Studio 2026 and press F5, or from a terminal:

```powershell
dotnet run --project PasswordVault.csproj
```

## Security

| Item | Detail |
| --- | --- |
| Encryption | AES-256-GCM |
| Key derivation | PBKDF2-SHA256, 600,000 iterations, random 16-byte salt |
| File header | Magic, iteration count and salt are authenticated as associated data, so tampering is detected |
| Storage | `%APPDATA%\PasswordVault\vault.dat`, written via a temp file then replaced |
| Network | None. Nothing leaves your machine |

**There is no password recovery.** If you forget the master password, the vault cannot be opened. Export a backup regularly and keep it somewhere safe. A backup is protected by the master password in use when it was exported.

Limits: the vault key is held in memory while unlocked, and decrypted entries are .NET strings that cannot be reliably wiped. This protects data at rest, not against malware running on your PC.

## Project layout

| File | Purpose |
| --- | --- |
| `VaultStore.cs` | Encryption, file format, backup/restore |
| `PasswordGenerator.cs` | Generator and strength estimates |
| `Models.cs` | `Entry` and `VaultData` |
| `MainForm.cs` | Lock screen, generator, entry list |
| `EntryForm.cs` | Add/edit dialog |
| `PromptForm.cs` | Masked password prompt |
| `Assets/app.ico` | Application icon |
