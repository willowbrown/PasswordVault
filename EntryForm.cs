namespace PasswordVault;

public sealed class EntryForm : Form
{
    readonly TextBox _name = new(), _user = new(), _pass = new() { UseSystemPasswordChar = true },
                     _url = new(), _notes = new() { Multiline = true, ScrollBars = ScrollBars.Vertical };
    readonly Button _show = new() { Text = "Show" };
    readonly Entry _entry;
    readonly Func<string> _generate;

    public EntryForm(Entry entry, bool isNew, Func<string> generate)
    {
        _entry = entry; _generate = generate;
        Text = isNew ? "New entry" : "Edit entry";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        ClientSize = new Size(440, 330);

        int y = 12;
        void Field(string label, Control c, int width = 410)
        {
            Controls.Add(new Label { Text = label, Left = 15, Top = y, Width = 300, Height = 16 });
            c.SetBounds(15, y + 18, width, 24); Controls.Add(c); y += 52;
        }
        Field("Site / name", _name);
        Field("Username / email", _user);
        Field("Password", _pass, 270);
        _show.SetBounds(292, _pass.Top - 1, 60, 26);
        var gen = new Button { Text = "Generate", Left = 357, Top = _pass.Top - 1, Width = 68, Height = 26 };
        Controls.AddRange([_show, gen]);
        Field("URL", _url);
        Controls.Add(new Label { Text = "Notes", Left = 15, Top = y, Width = 300, Height = 16 });
        _notes.SetBounds(15, y + 18, 410, 50); Controls.Add(_notes);

        var save = new Button { Text = "Save", Left = 270, Top = 295, Width = 75 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Left = 350, Top = 295, Width = 75 };
        Controls.AddRange([save, cancel]);
        AcceptButton = save; CancelButton = cancel;

        _name.Text = entry.Name; _user.Text = entry.Username; _pass.Text = entry.Password;
        _url.Text = entry.Url; _notes.Text = entry.Notes;

        _show.Click += (_, _) =>
        {
            _pass.UseSystemPasswordChar = !_pass.UseSystemPasswordChar;
            _show.Text = _pass.UseSystemPasswordChar ? "Show" : "Hide";
        };
        gen.Click += (_, _) =>
        {
            _pass.Text = _generate();
            _pass.UseSystemPasswordChar = false; _show.Text = "Hide";
        };
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_name.Text))
            {
                MessageBox.Show(this, "Name is required.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _entry.Name = _name.Text.Trim(); _entry.Username = _user.Text.Trim(); _entry.Password = _pass.Text;
            _entry.Url = _url.Text.Trim(); _entry.Notes = _notes.Text; _entry.Updated = DateTime.UtcNow;
            DialogResult = DialogResult.OK;
        };
    }
}
