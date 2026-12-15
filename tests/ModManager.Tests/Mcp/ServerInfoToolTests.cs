using System.Text.Json;
using ModManager.Mcp;
using ModManager.Mcp.Tools;
using Xunit;

namespace ModManager.Tests.Mcp;

[Collection("McpDataRoot")]
public class ServerInfoToolTests
{
    [Fact]
    public void A_single_file_build_dates_itself_by_the_process_file()
    {
        // In a single-file app Assembly.Location is empty; the exe is the file whose age matters.
        Assert.Equal(@"C:\x\ModManager.Mcp.exe", ServerInfoTool.ChooseBuiltFile("", @"C:\x\ModManager.Mcp.exe"));
        Assert.Equal(@"C:\x\ModManager.Mcp.exe", ServerInfoTool.ChooseBuiltFile(null, @"C:\x\ModManager.Mcp.exe"));
        Assert.Equal(@"C:\b\ModManager.Core.dll", ServerInfoTool.ChooseBuiltFile(@"C:\b\ModManager.Core.dll", @"C:\x\a.exe"));
        Assert.Null(ServerInfoTool.ChooseBuiltFile(null, null));
    }

    [Fact]
    public void It_reports_the_folders_it_answers_from_and_catalog_10()
    {
        var (data, local) = (McpConfig.DataRoot, McpConfig.LocalRoot);
        try
        {
            McpConfig.DataRoot = @"C:\probe\Roaming\ModManagerBuilder";
            McpConfig.LocalRoot = @"C:\probe\Local\ModManagerBuilder";
            var json = JsonSerializer.SerializeToElement(ServerInfoTool.GetServerInfo());
            Assert.Equal(@"C:\probe\Roaming\ModManagerBuilder", json.GetProperty("dataRoot").GetString());
            Assert.Equal(@"C:\probe\Local\ModManagerBuilder", json.GetProperty("localRoot").GetString());
            Assert.Equal(10, json.GetProperty("catalogVersion").GetInt32());
        }
        finally { (McpConfig.DataRoot, McpConfig.LocalRoot) = (data, local); }
    }
}
