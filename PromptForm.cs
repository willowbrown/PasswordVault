namespace PasswordVault;

/// <summary>Small modal dialog asking for a (masked) password.</summary>
public sealed class PromptForm : Form
{
    readonly TextBox _box = new() { UseSystemPasswordChar = true, Dock = DockStyle.Top };
    public string Value => _box.Text;

    public PromptForm(string title, string message)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        ClientSize = new Size(360, 110);

        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 190, Top = 72, Width = 75 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Left = 275, Top = 72, Width = 75 };
        var lbl = new Label { Text = message, Left = 10, Top = 10, Width = 340, Height = 20 };
        _box.Parent = null;
        _box.SetBounds(10, 36, 340, 24);
        _box.Dock = DockStyle.None;
        Controls.AddRange([lbl, _box, ok, cancel]);
        AcceptButton = ok; CancelButton = cancel;
    }

    public static string? Ask(IWin32Window owner, string title, string message)
    {
        using var f = new PromptForm(title, message);
        return f.ShowDialog(owner) == DialogResult.OK ? f.Value : null;
    }
}
