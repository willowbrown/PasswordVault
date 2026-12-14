using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace PasswordVault;

/// <summary>A password box that just received keyboard focus in another program.</summary>
public sealed record FocusedField(AutomationElement Element, string WindowTitle, string ProcessName, Rectangle Bounds, IntPtr Window);

/// <summary>
/// Watches for keyboard focus landing in a password box in any other program (browsers included),
/// using Windows UI Automation. It never reads what is typed and has no network access.
/// </summary>
public sealed class PasswordMonitor : IDisposable
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, char[] s, int max);

    public event Action<FocusedField>? PasswordFieldFocused;
    /// <summary>Focus moved to something else in another program.</summary>
    public event Action? FocusLeft;

    AutomationFocusChangedEventHandler? _handler;
    public bool Running => _handler != null;

    // UI Automation handlers should be added and removed from a non-UI (MTA) thread.
    public Task StartAsync() => Task.Run(() =>
    {
        if (_handler != null) return;
        _handler = OnFocusChanged;
        Automation.AddAutomationFocusChangedEventHandler(_handler);
    });

    public Task StopAsync() => Task.Run(() =>
    {
        if (_handler == null) return;
        Automation.RemoveAutomationFocusChangedEventHandler(_handler);
        _handler = null;
    });

    void OnFocusChanged(object? sender, AutomationFocusChangedEventArgs e)
    {
        try
        {
            if (sender is not AutomationElement el) return;
            var cur = el.Current;
            if (cur.ProcessId == Environment.ProcessId) return;      // our own windows never count
            if (!cur.IsPassword) { PrimeIfBrowser(cur.ProcessId); FocusLeft?.Invoke(); return; }

            var hwnd = GetForegroundWindow();
            var buf = new char[512];
            var title = new string(buf, 0, GetWindowText(hwnd, buf, buf.Length));
            string proc;
            try { proc = Process.GetProcessById(cur.ProcessId).ProcessName; } catch (ArgumentException) { return; }
            var r = cur.BoundingRectangle;
            var bounds = r.IsEmpty ? Rectangle.Empty
                                   : new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height);
            PasswordFieldFocused?.Invoke(new FocusedField(el, title, proc, bounds, hwnd));
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or COMException) { }
    }

    // Browsers do not build the accessibility tree of a web page until some client asks for it, so a password
    // box on a page stays invisible to us. When focus lands in a browser window, ask once (a cheap query)
    // so the browser switches its page accessibility on. Redone every few minutes in case it was reset.
    readonly Dictionary<int, DateTime> _primed = new();
    readonly Dictionary<int, bool> _isBrowser = new();

    void PrimeIfBrowser(int pid)
    {
        bool browser;
        lock (_primed)
        {
            if (!_isBrowser.TryGetValue(pid, out browser))
            {
                try { browser = LoginMatcher.IsBrowser(Process.GetProcessById(pid).ProcessName); }
                catch (ArgumentException) { browser = false; }
                if (_isBrowser.Count > 500) { _isBrowser.Clear(); _primed.Clear(); }
                _isBrowser[pid] = browser;
            }
            if (!browser) return;
            if (_primed.TryGetValue(pid, out var last) && DateTime.UtcNow - last < TimeSpan.FromMinutes(5)) return;
            _primed[pid] = DateTime.UtcNow;
        }
        var hwnd = GetForegroundWindow();
        Task.Run(() =>
        {
            try
            {
                AutomationElement.FromHandle(hwnd).FindFirst(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.IsPasswordProperty, true));
            }
            catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException) { }
        });
    }

    public void Dispose()
    {
        if (_handler == null) return;
        try { Automation.RemoveAutomationFocusChangedEventHandler(_handler); } catch (Exception) { }
        _handler = null;
    }
}
