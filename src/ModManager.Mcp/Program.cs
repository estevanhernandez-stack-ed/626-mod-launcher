using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// English, whatever language Windows runs: Core's sentences come from its table by UI culture (L2).
ModManager.Mcp.McpCulture.Pin();

// The 626 Mod Launcher agent-access MCP server (stdio). It exposes the launcher's state to a local
// agent over the Model Context Protocol, running headless against ModManager.Core (the app need not
// be open): read tools, plus write tools (toggle, loadouts, intake, register, uninstall, save mods,
// theme) that keep the app's gates — ban-risk acknowledgment, allowFrameworks, confirm — and log every
// call to agent-log.jsonl. The live-app channel comes later.
// Apply the launcher's cached game-definition feed BEFORE the first tool answers anything. Without
// this the MCP reads the embedded snapshot while the app reads embedded + feed, and the two report
// different mod folders for the same game (A18). Best-effort: no cache or a failed gate simply leaves
// the embedded snapshot in place.
// The launcher passes the app's physical data folders (a Store-only install keeps them in the package's
// LocalCache, which this outside process would otherwise never see). Parse BEFORE the feed is applied and
// before any tool reads McpConfig. Notes go to stderr: stdout is the JSON-RPC channel.
var parsedArgs = ModManager.Mcp.McpArgs.Parse(args, ModManager.Mcp.McpConfig.DataRoot, ModManager.Mcp.McpConfig.LocalRoot);
ModManager.Mcp.McpConfig.DataRoot = parsedArgs.DataRoot;
ModManager.Mcp.McpConfig.LocalRoot = parsedArgs.LocalRoot;
foreach (var note in parsedArgs.Notes) Console.Error.WriteLine("626.mcp: " + note);

var feedApplied = ModManager.Mcp.McpManifest.Apply();

var builder = Host.CreateApplicationBuilder(args);

// stdout is the JSON-RPC channel — route ALL logging to stderr so it never corrupts the protocol.
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

var host = builder.Build();
// stderr, never stdout - stdout is the JSON-RPC channel.
host.Services.GetRequiredService<ILoggerFactory>()
    .CreateLogger("626.mcp")
    .LogInformation("game-definition feed: {State}", feedApplied ? "cached remote applied" : "embedded snapshot");

await host.RunAsync();
