using ModManager.Core;

namespace ModManager.Tests;

/// <summary>
/// Pins the extended-length prefixes <see cref="FolderNames.ExactPath"/> returns, so moving them to consts (the L2
/// closing sweep) cannot change a path. Composes strings only; nothing touches the disk.
/// </summary>
public class FolderNamesExactPathTests
{
    [Fact]
    public void A_plain_name_is_the_plain_join()
        => Assert.Equal(@"C:\games\mods\Foo", FolderNames.ExactPath(@"C:\games\mods", "Foo"));

    [Fact]
    public void An_odd_name_under_a_local_root_gets_the_extended_prefix()
        => Assert.Equal(@"\\?\C:\games\mods\Foo.", FolderNames.ExactPath(@"C:\games\mods", "Foo."));

    [Fact]
    public void An_odd_name_under_a_share_gets_the_extended_unc_prefix()
        => Assert.Equal(@"\\?\UNC\server\share\mods\Foo ", FolderNames.ExactPath(@"\\server\share\mods", "Foo "));

    [Fact]
    public void An_already_extended_root_is_kept_as_it_is()
        => Assert.Equal(@"\\?\C:\games\mods\Foo.", FolderNames.ExactPath(@"\\?\C:\games\mods", "Foo."));
}
