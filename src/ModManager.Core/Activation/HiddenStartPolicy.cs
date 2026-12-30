namespace ModManager.Core.Activation;

public enum HiddenStartStep { Wait, Show, Exit }

/// <summary>When a hidden start ends (spec 2026-12-29, section 1 and Risks). Every path ends shown or exited: a request
/// that needs the person shows the window; a finished one exits once its launch check is done; a stuck one shows itself
/// at the deadline if work or the request is in flight, and exits if nothing is.</summary>
public static class HiddenStartPolicy
{
    public static readonly TimeSpan Deadline = TimeSpan.FromMinutes(3);

    public static HiddenStartStep Next(bool shown, bool needsPerson, bool requestDone, bool launchCheckDone, bool busy, TimeSpan elapsed)
    {
        if (shown) return HiddenStartStep.Wait;            // a shown window is the person's to close
        if (needsPerson) return HiddenStartStep.Show;
        if (requestDone && launchCheckDone && !busy) return HiddenStartStep.Exit;
        // At the deadline a request still in flight (a first load or a router that never returned) shows 626: exiting
        // would drop the request, and waiting would leave a hidden process for good.
        if (elapsed >= Deadline) return busy || !requestDone ? HiddenStartStep.Show : HiddenStartStep.Exit;
        return HiddenStartStep.Wait;
    }
}
