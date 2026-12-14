namespace PasswordVault;

/// <summary>
/// The small card shown beside a password box. It never takes keyboard focus, so the box
/// the user clicked into keeps it while they pick an action.
/// </summary>
public sealed class FillPopup : Form
{
    const int WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8;
    readonly System.Windows.Forms.Timer _autoHide = new() { Interval = 30_000 };

    public FillPopup(string heading, string detail, IEnumerable<(string Label, Action Click)> actions)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = SystemColors.Window; Font = new Font("Segoe UI", 9f);
        Padding = new Padding(1);

        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = SystemColors.Window
        };
        flow.Controls.Add(new Label { Text = "🔐 " + heading, Font = new Font(Font, FontStyle.Bold), AutoSize = true });
        flow.Controls.Add(new Label
        {
            Text = detail, AutoSize = false, Width = 290, Height = 18, ForeColor = SystemColors.GrayText,
            AutoEllipsis = true, Margin = new Padding(3, 0, 3, 6)
        });
        foreach (var (label, click) in actions)
        {
            var b = new Button { Text = label, Width = 290, Height = 28, TextAlign = ContentAlignment.MiddleLeft, UseVisualStyleBackColor = true };
            b.Click += (_, _) => { Close(); click(); };
            flow.Controls.Add(b);
        }
        var dismiss = new Button { Text = "Not now", Width = 290, Height = 26, UseVisualStyleBackColor = true };
        dismiss.Click += (_, _) => Close();
        flow.Controls.Add(dismiss);
        Controls.Add(flow);
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;

        _autoHide.Tick += (_, _) => Close();
        FormClosed += (_, _) => _autoHide.Dispose();
        Paint += (_, e) => e.Graphics.DrawRectangle(SystemPens.ControlDark, 0, 0, Width - 1, Height - 1);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST; return cp; }
    }

    /// <summary>Show just under <paramref name="field"/> (or near the cursor when its position is unknown).</summary>
    public void ShowNear(Rectangle field)
    {
        var anchor = field.IsEmpty ? new Rectangle(Cursor.Position, new Size(1, 1)) : field;
        var screen = Screen.FromRectangle(anchor).WorkingArea;
        PerformLayout();
        int x = Math.Clamp(anchor.Left, screen.Left, Math.Max(screen.Left, screen.Right - Width));
        int y = anchor.Bottom + 6;
        if (y + Height > screen.Bottom) y = Math.Max(screen.Top, anchor.Top - Height - 6);
        Location = new Point(x, y);
        Show();
        _autoHide.Start();
    }
}
