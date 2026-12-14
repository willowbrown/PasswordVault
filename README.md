# Password Vault

[![Build](https://github.com/willowbrown/PasswordVault/actions/workflows/build.yml/badge.svg)](https://github.com/willowbrown/PasswordVault/actions/workflows/build.yml)

A local, offline password generator and manager for Windows, written in C# (WinForms, .NET 10).

By Wil Brown, 2027.

## Features

- **Password generator** – length 8–64, upper/lower/digits/symbols, optional "no look-alikes" (`0O1lI|`). Uses `RandomNumberGenerator`, guarantees at least one character from every selected set, and shows an entropy estimate.
- **Encrypted vault** – add, edit, search and delete entries (name, username, password, URL, notes). Weak passwords are flagged.
- **Clipboard safety** – copied values are cleared after 30 seconds and are excluded from Windows clipboard history.
- **Auto-lock** – locks after 5 minutes of inactivity.
- **Password monitor** (optional, off by default) – tick "Password monitor" and the app watches, using Windows UI Automation, for a password box getting focus in any other program or website. A small card appears beside it with **Fill** (username and password for a matching login), **Change password** (generates a new one, saves it and types it in) and **Add as a new login**. The card never takes keyboard focus, passwords are typed with `SendInput` rather than the clipboard, and the app keeps running in the system tray when you close its window (right-click the tray icon to exit). Matching uses each entry's name and URL against the window title, so browsers do not need an extension. It never reads what you type and has no network access; it works only while the vault is unlocked.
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
| `PasswordMonitor.cs` | Watches for password boxes gaining focus (UI Automation) |
| `FillPopup.cs` | The non-activating card beside the password box |
| `FieldFiller.cs`, `KeySender.cs` | Typing a login into the focused field |
| `LoginMatcher.cs` | Matches saved entries to the window a password box is in |
| `AppSettings.cs` | Small preferences file next to the vault |
| `EntryForm.cs` | Add/edit dialog |
| `PromptForm.cs` | Masked password prompt |
| `Assets/app.ico` | Application icon |
