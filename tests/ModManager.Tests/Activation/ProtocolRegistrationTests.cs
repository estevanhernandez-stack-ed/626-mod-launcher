using ModManager.Core.Activation;

namespace ModManager.Tests.Activation;

public class ProtocolRegistrationTests
{
    [Fact]
    public void The_key_lives_under_the_current_users_classes()
        => Assert.Equal(@"Software\Classes\mod626", ProtocolRegistration.KeyPath("mod626"));

    [Fact]
    public void The_command_quotes_the_exe_and_passes_the_url_as_one_argument()
        => Assert.Equal("\"C:\\Users\\a b\\626\\current\\ModManager.App.exe\" \"%1\"",
            ProtocolRegistration.Command(@"C:\Users\a b\626\current\ModManager.App.exe"));

    [Theory]
    [InlineData("\"C:\\626\\current\\ModManager.App.exe\" \"%1\"", true)]
    [InlineData("\"c:\\626\\CURRENT\\modmanager.app.exe\" \"%1\"", true)]
    [InlineData("\"C:\\Vortex\\Vortex.exe\" -d \"%1\"", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_registration_is_ours_only_when_it_starts_our_exe(string? command, bool ours)
        => Assert.Equal(ours, ProtocolRegistration.IsOurs(command, @"C:\626\current\ModManager.App.exe"));
}
