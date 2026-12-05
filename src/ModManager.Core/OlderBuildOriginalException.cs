namespace ModManager.Core;

/// <summary>
/// A direct-inject turn-off refused because the only original 626 kept of a game file is from an older Steam build than
/// the one installed. Swapping it in would leave the game on a file from the previous version (#418), and turning the mod
/// off without it would leave no file at all. Nothing was moved.
///
/// <para>Its own type so <see cref="ErrorRemedy"/> passes the message through as written. The generic "try again after a
/// Refresh" can't help: the fix is getting the current file from Steam.</para>
/// </summary>
public sealed class OlderBuildOriginalException : InvalidOperationException
{
    public OlderBuildOriginalException(string message) : base(message) { }
}
