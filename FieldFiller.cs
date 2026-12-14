using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace PasswordVault;

/// <summary>Fills a saved login into the password box (and the username box above it, if one is found).</summary>
internal static class FieldFiller
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    /// <returns>false when the window the user was in is no longer in front, so nothing was typed.</returns>
    public static bool Fill(FocusedField target, Entry entry, bool includeUsername)
    {
        try
        {
            if (GetForegroundWindow() != target.Window) return false;
            if (includeUsername && entry.Username.Length > 0 &&
                FindUsernameBox(target.Element) is { } user && FocusUsername(user, out int steps))
            {
                KeySender.SelectAll(); KeySender.TypeText(entry.Username);
                Thread.Sleep(120);
                ReturnToPassword(target, steps);
            }
            KeySender.SelectAll();
            KeySender.TypeText(entry.Password);
            return true;
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or COMException) { return false; }
    }

    /// <summary>Refocus the password box (after a dialog of ours took focus). Windows only lets a program
    /// take the foreground when it recently had input, so tap Alt first and retry briefly.</summary>
    public static bool Refocus(FocusedField target)
    {
        try
        {
            for (int i = 0; i < 10; i++)
            {
                keybd_event(0x12, 0, 0, 0); keybd_event(0x12, 0, 2, 0);   // Alt down/up
                SetForegroundWindow(target.Window);
                TrySetFocus(target.Element);   // some apps (Chrome) refuse; reactivating the window restores focus anyway
                Thread.Sleep(120);
                if (GetForegroundWindow() == target.Window && FocusIsPasswordBox()) return true;
            }
            return false;
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or COMException) { return false; }
    }

    static bool TrySetFocus(AutomationElement e)
    {
        // UI Automation refuses SetFocus when an app reports the element as not focusable (Chrome sometimes does).
        try { e.SetFocus(); return true; }
        catch (Exception ex) when (ex is InvalidOperationException or ElementNotAvailableException or COMException) { return false; }
    }

    static AutomationElement? Focused()
    {
        try { return AutomationElement.FocusedElement; }
        catch (Exception ex) when (ex is InvalidOperationException or ElementNotAvailableException or COMException) { return null; }
    }

    static bool FocusIsPasswordBox()
    {
        try { return Focused()?.Current.IsPassword == true; }
        catch (Exception ex) when (ex is ElementNotAvailableException or COMException) { return false; }
    }

    static bool IsSameBox(AutomationElement? a, AutomationElement b)
    {
        if (a is null) return false;
        try
        {
            var x = a.Current.BoundingRectangle; var y = b.Current.BoundingRectangle;
            return !x.IsEmpty && Math.Abs(x.Left - y.Left) < 2 && Math.Abs(x.Top - y.Top) < 2
                && Math.Abs(x.Width - y.Width) < 2 && Math.Abs(x.Height - y.Height) < 2;
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or COMException) { return false; }
    }

    /// <summary>
    /// Put keyboard focus in the username box. Tries UI Automation first; if the app refuses, steps back
    /// with Shift+Tab and checks where focus landed. <paramref name="steps"/> is how many Shift+Tabs were used.
    /// </summary>
    static bool FocusUsername(AutomationElement user, out int steps)
    {
        steps = 0;
        if (TrySetFocus(user)) { Thread.Sleep(120); if (IsSameBox(Focused(), user)) return true; }
        for (; steps < 3;)
        {
            KeySender.Tab(shift: true); steps++; Thread.Sleep(150);
            if (IsSameBox(Focused(), user)) return true;
        }
        for (int i = 0; i < steps; i++) { KeySender.Tab(shift: false); Thread.Sleep(100); }   // lost: walk back
        steps = 0;
        return false;
    }

    static void ReturnToPassword(FocusedField target, int steps)
    {
        if (steps > 0)
        {
            for (int i = 0; i < steps; i++) { KeySender.Tab(shift: false); Thread.Sleep(120); }
        }
        else
        {
            TrySetFocus(target.Element); Thread.Sleep(120);
        }
        // make sure we ended on a password box before typing the password into it
        for (int i = 0; i < 4 && !FocusIsPasswordBox(); i++) { KeySender.Tab(shift: false); Thread.Sleep(120); }
    }

    /// <summary>The nearest text box above the password box, looking in wider and wider containers.</summary>
    static AutomationElement? FindUsernameBox(AutomationElement password)
    {
        var pw = password.Current.BoundingRectangle;
        var cond = new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
            new PropertyCondition(AutomationElement.IsPasswordProperty, false),
            new PropertyCondition(AutomationElement.IsEnabledProperty, true));
        var walker = TreeWalker.ControlViewWalker;
        var scope = password;
        for (int level = 0; level < 8; level++)
        {
            scope = walker.GetParent(scope);
            if (scope is null || scope == AutomationElement.RootElement) return null;
            AutomationElement? best = null; double bestGap = double.MaxValue;
            foreach (AutomationElement c in scope.FindAll(TreeScope.Descendants, cond))
            {
                var r = c.Current.BoundingRectangle;
                if (r.IsEmpty || c.Current.IsOffscreen) continue;
                double gap = pw.Top - r.Top;                       // must be above the password box
                bool overlapsX = r.Left < pw.Right && r.Right > pw.Left;
                if (gap <= 0 || gap > 400 || !overlapsX) continue;
                if (gap < bestGap) { best = c; bestGap = gap; }
            }
            if (best != null) return best;
        }
        return null;
    }
}
