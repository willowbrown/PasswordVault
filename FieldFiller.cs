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
            if (includeUsername && entry.Username.Length > 0 && FindUsernameBox(target.Element) is { } user)
            {
                user.SetFocus(); Thread.Sleep(120);
                KeySender.SelectAll(); KeySender.TypeText(entry.Username);
                Thread.Sleep(120);
                target.Element.SetFocus(); Thread.Sleep(120);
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
                target.Element.SetFocus();
                Thread.Sleep(120);
                if (GetForegroundWindow() == target.Window) return true;
            }
            return false;
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or COMException) { return false; }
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
