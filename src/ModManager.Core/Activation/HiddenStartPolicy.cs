namespace ModManager.Core.Activation;

public enum HiddenStartStep { Wait, Show, Exit }

/// <summary>When a hidden start ends (spec 2026-12-29, section 1 and Risks). Every path ends shown or exited: a request
/// that needs the person shows the window; a finished one exits once its launch check is done; a stuck one shows itself
/// at the deadline if work is in flight, and exits if nothing is.</summary>
public static class HiddenStartPolicy
{
    public static readonly TimeSpan Deadline = TimeSpan.FromMinutes(3);

    public static HiddenStartStep Next(bool shown, bool needsPerson, bool requestDone, bool launchCheckDone, bool busy, TimeSpan elapsed)
    {
        if (shown) return HiddenStartStep.Wait;            // a shown window is the person's to close
        if (needsPerson) return HiddenStartStep.Show;
        if (requestDone && launchCheckDone && !busy) return HiddenStartStep.Exit;
        if (elapsed >= Deadline) return busy ? HiddenStartStep.Show : HiddenStartStep.Exit;
        return HiddenStartStep.Wait;
    }
}
