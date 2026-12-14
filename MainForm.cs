namespace PasswordVault;

public sealed class MainForm : Form, IMessageFilter
{
    static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(5);
    const int ClipboardSeconds = 30;

    readonly VaultStore _store = new();

    // lock screen
    readonly Panel _lockPanel = new() { Dock = DockStyle.Fill };
    readonly Label _lockMsg = new() { AutoSize = true };
    readonly TextBox _mp = new() { UseSystemPasswordChar = true, Width = 300 };
    readonly TextBox _mp2 = new() { UseSystemPasswordChar = true, Width = 300 };
    readonly Label _mp2Label = new() { Text = "Confirm master password", AutoSize = true };
    readonly Label _lockErr = new() { AutoSize = true, ForeColor = Color.Firebrick };
    readonly Button _unlockBtn = new() { Width = 140, Height = 30 };
    readonly Button _restoreBtn = new() { Text = "Restore from backup…", Width = 160, Height = 30 };

    // main screen
    readonly Panel _appPanel = new() { Dock = DockStyle.Fill, Visible = false };
    readonly TextBox _genOut = new() { ReadOnly = true, Font = new Font("Consolas", 12f), Dock = DockStyle.Top };
    readonly TrackBar _len = new() { Minimum = 8, Maximum = 64, Value = 20, TickFrequency = 8, Width = 220 };
    readonly Label _lenLbl = new() { AutoSize = true };
    readonly CheckBox _cU = new() { Text = "A–Z", Checked = true, AutoSize = true };
    readonly CheckBox _cL = new() { Text = "a–z", Checked = true, AutoSize = true };
    readonly CheckBox _cD = new() { Text = "0–9", Checked = true, AutoSize = true };
    readonly CheckBox _cS = new() { Text = "Symbols", Checked = true, AutoSize = true };
    readonly CheckBox _cA = new() { Text = "No look-alikes", AutoSize = true };
    readonly ProgressBar _meter = new() { Maximum = 100, Width = 220, Height = 8 };
    readonly Label _entropy = new() { AutoSize = true };
    readonly TextBox _search = new() { PlaceholderText = "Search…", Width = 250 };
    readonly ListView _list = new()
    {
        View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
        Dock = DockStyle.Fill, GridLines = false
    };

    readonly System.Windows.Forms.Timer _idleTimer = new() { Interval = 15_000 };
    readonly System.Windows.Forms.Timer _clipTimer = new() { Interval = ClipboardSeconds * 1000 };
    DateTime _lastActivity = DateTime.UtcNow;
    string? _clipText;

    // password monitor
    readonly CheckBox _monChk = new() { Text = "Password monitor", AutoSize = true, Margin = new Padding(14, 6, 3, 3) };
    readonly AppSettings _settings = AppSettings.Load();
    readonly PasswordMonitor _monitor = new();
    NotifyIcon? _tray;
    FillPopup? _popup;
    Form? _dialog;
    bool _exiting;
    DateTime _quietUntil = DateTime.MinValue;   // no new popup while we are typing into a field ourselves

    public MainForm()
    {
        Text = "Password Vault";
        ClientSize = new Size(760, 600);
        MinimumSize = new Size(640, 520);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); // the exe's embedded app icon

        BuildLockPanel();
        BuildAppPanel();
        Controls.Add(_appPanel);
        Controls.Add(_lockPanel);
        // added after the Fill panels so it docks first, along the bottom edge
        Controls.Add(new Label
        {
            Text = "by Wil Brown 2027", Dock = DockStyle.Bottom, Height = 22,
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = SystemColors.GrayText
        });

        Application.AddMessageFilter(this);
        FormClosed += (_, _) => { Application.RemoveMessageFilter(this); ClearClipboardIfOurs(); _monitor.Dispose(); _tray?.Dispose(); };
        _idleTimer.Tick += (_, _) => { if (_store.IsUnlocked && DateTime.UtcNow - _lastActivity > IdleLimit) LockVault(); };
        _clipTimer.Tick += (_, _) => { _clipTimer.Stop(); ClearClipboardIfOurs(); };
        _idleTimer.Start();
        SetupMonitor();

        ShowLock();
    }

    // Any mouse/keyboard message counts as activity.
    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg is 0x0100 or 0x0201 or 0x0204 or 0x0200) _lastActivity = DateTime.UtcNow; // KEYDOWN, L/RBUTTONDOWN, MOUSEMOVE
        return false;
    }

    // ---------------- lock screen ----------------
    void BuildLockPanel()
    {
        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            Anchor = AnchorStyles.None, Padding = new Padding(10)
        };
        var title = new Label { Text = "🔐 Password Vault", Font = new Font("Segoe UI", 18f, FontStyle.Bold), AutoSize = true };
        var pwLabel = new Label { Text = "Master password", AutoSize = true, Margin = new Padding(3, 12, 3, 0) };
        _mp2Label.Margin = new Padding(3, 8, 3, 0);
        var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
        buttons.Controls.AddRange([_unlockBtn, _restoreBtn]);
        flow.Controls.AddRange([title, _lockMsg, pwLabel, _mp, _mp2Label, _mp2, _lockErr, buttons]);
        _lockPanel.Controls.Add(flow);
        _lockPanel.Resize += (_, _) => flow.Location = new Point((_lockPanel.Width - flow.Width) / 2, Math.Max(20, (_lockPanel.Height - flow.Height) / 3));

        _unlockBtn.Click += (_, _) => UnlockOrCreate();
        AcceptButton = _unlockBtn;
        _restoreBtn.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Vault backup (*.pwv;*.dat)|*.pwv;*.dat|All files|*.*" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try { _store.RestoreFile(dlg.FileName); ShowLock(); _lockErr.ForeColor = Color.SeaGreen; _lockErr.Text = "Backup restored. Unlock with its master password."; }
            catch (Exception ex) { _lockErr.ForeColor = Color.Firebrick; _lockErr.Text = ex.Message; }
        };
    }

    void ShowLock()
    {
        bool has = _store.Exists;
        _mp2.Visible = _mp2Label.Visible = _restoreBtn.Visible = !has;
        _unlockBtn.Text = has ? "Unlock" : "Create vault";
        _lockMsg.Text = has ? "Enter your master password to unlock."
                            : "No vault yet. Choose a master password (min 10 chars).\nThere is NO recovery if you forget it.";
        _lockErr.Text = ""; _mp.Clear(); _mp2.Clear();
        _appPanel.Visible = false; _lockPanel.Visible = true;
        AcceptButton = _unlockBtn;
        _mp.Focus();
    }

    void UnlockOrCreate()
    {
        _lockErr.ForeColor = Color.Firebrick; _lockErr.Text = "";
        var pw = _mp.Text;
        if (pw.Length == 0) { _lockErr.Text = "Enter a password."; return; }
        UseWaitCursor = true; Application.DoEvents();
        try
        {
            if (_store.Exists)
            {
                if (!_store.Unlock(pw)) { _lockErr.Text = "Wrong master password (or corrupted vault)."; return; }
            }
            else
            {
                if (pw.Length < 10) { _lockErr.Text = "Use at least 10 characters."; return; }
                if (pw != _mp2.Text) { _lockErr.Text = "Passwords do not match."; return; }
                _store.Create(pw);
            }
        }
        finally { UseWaitCursor = false; }

        _mp.Clear(); _mp2.Clear();
        _lockPanel.Visible = false; _appPanel.Visible = true;
        _lastActivity = DateTime.UtcNow;
        RefreshGenerator(); RefreshList();
        if (!_settings.MonitorPromptShown) BeginInvoke(AskAboutMonitor);
    }

    void LockVault()
    {
        ClosePopup(); _dialog?.Close();
        foreach (var f in OwnedForms) f.Close();
        _store.Lock();
        _list.Items.Clear(); _genOut.Clear();
        ClearClipboardIfOurs();
        ShowLock();
    }

    // ---------------- main screen ----------------
    void BuildAppPanel()
    {
        // generator group
        var gen = new GroupBox { Text = "Generator", Dock = DockStyle.Top, Height = 190, Padding = new Padding(10) };
        var genBody = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };

        var lenRow = new FlowLayoutPanel { AutoSize = true };
        lenRow.Controls.AddRange([new Label { Text = "Length", AutoSize = true, Margin = new Padding(3, 10, 3, 0) }, _len, _lenLbl]);
        _lenLbl.Margin = new Padding(3, 10, 3, 0);
        var optRow = new FlowLayoutPanel { AutoSize = true };
        optRow.Controls.AddRange([_cU, _cL, _cD, _cS, _cA]);
        var genBtns = new FlowLayoutPanel { AutoSize = true };
        var regen = new Button { Text = "Regenerate", AutoSize = true };
        var copyGen = new Button { Text = "Copy", AutoSize = true };
        var useGen = new Button { Text = "Save as new entry…", AutoSize = true };
        genBtns.Controls.AddRange([regen, copyGen, useGen]);
        _genOut.Width = 700;
        genBody.Controls.AddRange([_genOut, _meter, _entropy, lenRow, optRow, genBtns]);
        gen.Controls.Add(genBody);

        _len.Scroll += (_, _) => RefreshGenerator();
        foreach (var c in new[] { _cU, _cL, _cD, _cS, _cA }) c.CheckedChanged += (_, _) => RefreshGenerator();
        regen.Click += (_, _) => RefreshGenerator();
        copyGen.Click += (_, _) => CopyText(_genOut.Text, "Password");
        useGen.Click += (_, _) => AddEntry(_genOut.Text);

        // list
        _list.Columns.Add("Name", 220);
        _list.Columns.Add("Username", 240);
        _list.Columns.Add("Strength", 100);
        _list.Columns.Add("Updated", 140);
        _list.DoubleClick += (_, _) => EditSelected();
        _search.TextChanged += (_, _) => RefreshList();

        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 8, 0, 4) };
        var add = new Button { Text = "+ Add", AutoSize = true };
        var edit = new Button { Text = "Edit", AutoSize = true };
        var cu = new Button { Text = "Copy username", AutoSize = true };
        var cp = new Button { Text = "Copy password", AutoSize = true };
        var del = new Button { Text = "Delete", AutoSize = true };
        bar.Controls.AddRange([_search, add, edit, cu, cp, del]);
        add.Click += (_, _) => AddEntry("");
        edit.Click += (_, _) => EditSelected();
        cu.Click += (_, _) => { if (Selected() is { } e) CopyText(e.Username, "Username"); };
        cp.Click += (_, _) => { if (Selected() is { } e) CopyText(e.Password, "Password"); };
        del.Click += (_, _) => DeleteSelected();

        // footer
        var foot = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        var exp = new Button { Text = "Export encrypted backup…", AutoSize = true };
        var imp = new Button { Text = "Import backup…", AutoSize = true };
        var chg = new Button { Text = "Change master password", AutoSize = true };
        var lck = new Button { Text = "Lock", AutoSize = true };
        foot.Controls.AddRange([exp, imp, chg, lck, _monChk]);
        exp.Click += (_, _) => Export();
        imp.Click += (_, _) => Import();
        chg.Click += (_, _) => ChangeMaster();
        lck.Click += (_, _) => LockVault();

        var note = new Label
        {
            Dock = DockStyle.Bottom, AutoSize = false, Height = 20, ForeColor = SystemColors.GrayText,
            Text = "AES-256-GCM · PBKDF2-SHA256 600k · auto-locks after 5 min · clipboard clears after 30 s"
        };

        // docking order: last added docks first
        _appPanel.Controls.Add(_list);
        _appPanel.Controls.Add(bar);
        _appPanel.Controls.Add(gen);
        _appPanel.Controls.Add(note);
        _appPanel.Controls.Add(foot);
        _appPanel.Padding = new Padding(10);
    }

    GeneratorOptions Options() => new((_len.Value), _cU.Checked, _cL.Checked, _cD.Checked, _cS.Checked, _cA.Checked);

    void RefreshGenerator()
    {
        _lenLbl.Text = _len.Value.ToString();
        var opts = Options();
        var p = PasswordGenerator.Generate(opts);
        _genOut.Text = p.Length > 0 ? p : "(select at least one character type)";
        double bits = p.Length > 0 ? PasswordGenerator.EntropyBits(opts, p.Length) : 0;
        _entropy.Text = p.Length > 0 ? $"≈ {bits:0} bits of entropy" : "";
        _meter.Value = (int)Math.Min(100, bits / 1.28);
    }

    static string StrengthLabel(string p) => PasswordGenerator.EstimateBits(p) switch
    {
        < 45 => "Weak", < 70 => "Fair", < 100 => "Good", _ => "Strong"
    };

    void RefreshList()
    {
        if (!_store.IsUnlocked) return;
        var q = _search.Text.Trim();
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var e in _store.Data.Entries
                     .Where(e => q.Length == 0 || $"{e.Name} {e.Username} {e.Url}".Contains(q, StringComparison.CurrentCultureIgnoreCase))
                     .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var item = new ListViewItem(e.Name) { Tag = e };
            item.SubItems.Add(e.Username);
            var s = StrengthLabel(e.Password);
            item.SubItems.Add(s);
            item.SubItems.Add(e.Updated.ToLocalTime().ToString("g"));
            if (s == "Weak") item.ForeColor = Color.Firebrick;
            _list.Items.Add(item);
        }
        _list.EndUpdate();
    }

    Entry? Selected() => _list.SelectedItems.Count > 0 ? (Entry)_list.SelectedItems[0].Tag! : null;

    void AddEntry(string password)
    {
        var e = new Entry { Password = password };
        using var f = new EntryForm(e, true, () => PasswordGenerator.Generate(Options()));
        if (f.ShowDialog(this) != DialogResult.OK) return;
        _store.Data.Entries.Add(e); _store.Save(); RefreshList();
    }

    void EditSelected()
    {
        if (Selected() is not { } e) return;
        using var f = new EntryForm(e, false, () => PasswordGenerator.Generate(Options()));
        if (f.ShowDialog(this) != DialogResult.OK) return;
        _store.Save(); RefreshList();
    }

    void DeleteSelected()
    {
        if (Selected() is not { } e) return;
        if (MessageBox.Show(this, $"Delete \"{e.Name}\" permanently?", "Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        _store.Data.Entries.Remove(e); _store.Save(); RefreshList();
    }

    // ---------------- backup / master password ----------------
    void Export()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "Vault backup (*.pwv)|*.pwv", FileName = $"vault-backup-{DateTime.Now:yyyy-MM-dd}.pwv"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _store.ExportBackup(dlg.FileName);
        MessageBox.Show(this, "Encrypted backup saved. It needs your current master password to open.", "Export");
    }

    void Import()
    {
        using var dlg = new OpenFileDialog { Filter = "Vault backup (*.pwv;*.dat)|*.pwv;*.dat|All files|*.*" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var pw = PromptForm.Ask(this, "Import", "Master password of that backup:");
        if (pw is null) return;
        try
        {
            int n = _store.ImportBackup(dlg.FileName, pw);
            RefreshList();
            MessageBox.Show(this, $"{n} entries imported.", "Import");
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or InvalidDataException or System.Text.Json.JsonException)
        {
            MessageBox.Show(this, "Import failed: wrong password or invalid file.", "Import", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    void ChangeMaster()
    {
        var a = PromptForm.Ask(this, "Change master password", "New master password (min 10 characters):");
        if (a is null) return;
        if (a.Length < 10) { MessageBox.Show(this, "Too short.", "Change master password"); return; }
        var b = PromptForm.Ask(this, "Change master password", "Confirm new master password:");
        if (b != a) { MessageBox.Show(this, "Passwords did not match.", "Change master password"); return; }
        UseWaitCursor = true;
        try { _store.ChangeMasterPassword(a); }
        finally { UseWaitCursor = false; }
        MessageBox.Show(this, "Master password changed.", "Change master password");
    }

    // ---------------- password monitor ----------------
    void SetupMonitor()
    {
        var monItem = new ToolStripMenuItem("Password monitor") { CheckOnClick = true };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open Password Vault", null, (_, _) => ShowMainWindow());
        menu.Items.Add(monItem);
        menu.Items.Add("Lock", null, (_, _) => LockVault());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => { _exiting = true; Close(); });
        _tray = new NotifyIcon { Icon = Icon, Text = "Password Vault", ContextMenuStrip = menu, Visible = _settings.MonitorEnabled };
        _tray.DoubleClick += (_, _) => ShowMainWindow();

        new ToolTip().SetToolTip(_monChk,
            "When a password box gets focus in another program or website, offer to fill a saved login,\n" +
            "change its password, or add it as a new login. Keeps running in the tray when this window is closed.");
        _monChk.Checked = monItem.Checked = _settings.MonitorEnabled;
        _monChk.CheckedChanged += (_, _) => { monItem.Checked = _monChk.Checked; SetMonitor(_monChk.Checked); };
        monItem.CheckedChanged += (_, _) => _monChk.Checked = monItem.Checked;

        _monitor.PasswordFieldFocused += f => { if (IsHandleCreated) BeginInvoke(() => OnPasswordField(f)); };
        _monitor.FocusLeft += () => { if (IsHandleCreated) BeginInvoke(ClosePopup); };
        if (_settings.MonitorEnabled) _ = _monitor.StartAsync();

        FormClosing += (_, e) =>
        {
            if (_exiting || !_settings.MonitorEnabled || e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true; Hide();   // keep watching from the tray
            if (_settings.TrayHintShown) return;
            _settings.TrayHintShown = true; _settings.Save();
            _tray!.ShowBalloonTip(5000, "Password Vault is still running",
                "The password monitor keeps watching from the tray. Right-click the icon to exit.", ToolTipIcon.Info);
        };
    }

    /// <summary>Asked once, the first time the vault is unlocked, because the monitor is off until someone turns it on.</summary>
    void AskAboutMonitor()
    {
        if (_settings.MonitorPromptShown || !_store.IsUnlocked) return;
        _settings.MonitorPromptShown = true; _settings.Save();   // ask only once, whatever the answer
        if (_settings.MonitorEnabled) return;
        var answer = MessageBox.Show(this,
            "Turn on the password monitor?\n\n" +
            "When a password box gets focus in a browser or another program, Password Vault pops up a small card " +
            "that can fill your saved login, change its password, or add it as a new login.\n\n" +
            "It never reads what you type and has no network access. It runs from the system tray and only works " +
            "while the vault is unlocked. You can switch it off any time with the \"Password monitor\" box at the bottom of this window.",
            "Password monitor", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer == DialogResult.Yes) _monChk.Checked = true;
    }

    void SetMonitor(bool on)
    {
        _settings.MonitorEnabled = on; _settings.Save();
        if (_tray != null) _tray.Visible = on;
        if (on) _ = _monitor.StartAsync();
        else { _ = _monitor.StopAsync(); ClosePopup(); }
    }

    void ShowMainWindow()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    void ClosePopup() { _popup?.Close(); _popup = null; }

    void OnPasswordField(FocusedField f)
    {
        ClosePopup();
        if (DateTime.UtcNow < _quietUntil) return;
        if (!_settings.MonitorEnabled) return;
        var actions = new List<(string, Action)>();
        if (!_store.IsUnlocked)
        {
            actions.Add(("Unlock vault…", ShowMainWindow));
        }
        else
        {
            var matches = LoginMatcher.Match(_store.Data.Entries, f.WindowTitle, f.ProcessName);
            foreach (var e in matches.Take(3))
                actions.Add(($"Fill “{e.Name}”" + (e.Username.Length > 0 ? $"  ·  {e.Username}" : ""), () => FillEntry(f, e)));
            if (matches.Count > 0)
                actions.Add(($"Change password for “{matches[0].Name}”…", () => SaveFromField(f, matches[0])));
            actions.Add(("Add as a new login…", () => SaveFromField(f, null)));
        }
        _popup = new FillPopup(_store.IsUnlocked ? "Password Vault" : "Password Vault is locked",
                               f.WindowTitle.Length > 0 ? f.WindowTitle : f.ProcessName, actions);
        _popup.ShowNear(f.Bounds);
    }

    void FillEntry(FocusedField f, Entry e)
    {
        _lastActivity = DateTime.UtcNow; _quietUntil = DateTime.UtcNow.AddSeconds(6);
        Task.Run(() => FieldFiller.Fill(f, e, includeUsername: true)).ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully && t.Result) return;
            if (IsHandleCreated) BeginInvoke(() => _tray?.ShowBalloonTip(4000, "Couldn't fill that",
                "The window changed before it could be filled. Click the password box and try again.", ToolTipIcon.Warning));
        });
    }

    /// <summary>Change an existing login's password (existing != null) or add a new login, then type it in.</summary>
    void SaveFromField(FocusedField f, Entry? existing)
    {
        _lastActivity = DateTime.UtcNow;
        var draft = existing is null
            ? new Entry { Name = LoginMatcher.SuggestName(f.WindowTitle, f.ProcessName) }
            : new Entry { Id = existing.Id, Name = existing.Name, Username = existing.Username, Url = existing.Url, Notes = existing.Notes };
        draft.Password = PasswordGenerator.Generate(Options());

        using var form = new EntryForm(draft, existing is null, () => PasswordGenerator.Generate(Options())) { TopMost = true };
        _dialog = form;
        var result = form.ShowDialog();
        _dialog = null;
        if (result != DialogResult.OK || !_store.IsUnlocked) return;

        var saved = existing ?? draft;
        if (existing != null)
        {
            existing.Name = draft.Name; existing.Username = draft.Username; existing.Password = draft.Password;
            existing.Url = draft.Url; existing.Notes = draft.Notes; existing.Updated = draft.Updated;
        }
        else _store.Data.Entries.Add(draft);
        _quietUntil = DateTime.UtcNow.AddSeconds(8);
        _store.Save(); RefreshList();

        CopyText(saved.Password, "Password"); // handy for a "confirm password" box; clears after 30 s
        Task.Run(() => FieldFiller.Refocus(f) && FieldFiller.Fill(f, saved, includeUsername: existing is null)).ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully && t.Result) return;
            if (IsHandleCreated) BeginInvoke(() => _tray?.ShowBalloonTip(5000, "Saved — password copied",
                "Couldn't type it in automatically. Click the password box and paste (Ctrl+V).", ToolTipIcon.Info));
        });
    }

    // ---------------- clipboard ----------------
    void CopyText(string text, string what)
    {
        if (string.IsNullOrEmpty(text)) return;
        var data = new DataObject();
        data.SetText(text);
        // ask Windows clipboard history / cloud sync to ignore this item
        data.SetData("ExcludeClipboardContentFromMonitorProcessing", new byte[] { 1, 0, 0, 0 });
        try { Clipboard.SetDataObject(data, true, 5, 100); }
        catch (System.Runtime.InteropServices.ExternalException) { return; }
        _clipText = text;
        _clipTimer.Stop(); _clipTimer.Start();
        Text = $"Password Vault — {what} copied (clears in {ClipboardSeconds}s)";
        var reset = new System.Windows.Forms.Timer { Interval = 2500 };
        reset.Tick += (_, _) => { Text = "Password Vault"; reset.Dispose(); };
        reset.Start();
    }

    void ClearClipboardIfOurs()
    {
        if (_clipText is null) return;
        try { if (Clipboard.ContainsText() && Clipboard.GetText() == _clipText) Clipboard.Clear(); }
        catch (System.Runtime.InteropServices.ExternalException) { }
        _clipText = null;
    }
}
