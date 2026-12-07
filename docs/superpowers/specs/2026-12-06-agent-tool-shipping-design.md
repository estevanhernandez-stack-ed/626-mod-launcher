# Ship the agent tool to users: both installers, one cut

Status: decided, ready to plan, 2026-12-06. Origin: dashboard task "Ship the agent tool (MCP) in the Store package". Este's calls this session: the full tool set, copyable setup, both channels.

## The problem

The agent tool (`src/ModManager.Mcp/`, a stdio MCP server running headless on Core) ships on no channel at all:

- `scripts/build-velopack-release.ps1` publishes only `ModManager.App`. The v0.29.0 release assets hold no server.
- The Store bundle holds no server either. The 0.23.0 reviewer letter says so, and no rationale for leaving it out was ever recorded.
- The only way to run it is `dotnet run` from a source checkout, which is how this repo's `.mcp.json` runs it.

Release notes have called it "the agent tool" since 0.24.0. The v0.29.0 notes were corrected on 2026-12-06 to say it runs from a source checkout today.

## Decisions

| Question | Decision | Why |
| --- | --- | --- |
| Which tools ship | All 22 as they run today | The gates already exist and are tested: ban-risk acknowledgment refuses the batch, `allowFrameworks`, `confirm: true` on uninstall, and every call goes to `agent-log.jsonl`. A read-only agent is little reason to wire one up. |
| How the user registers it | Copyable setup: a `claude mcp add` line and a Claude Desktop JSON snippet, both naming the launcher | 626 never edits another app's config. Sanduhr's consent-gated `.claude.json` splice is about 600 lines plus its JSON engine, and it would add an extra item for the reviewer to weigh. It can follow later. |
| Which channels | Store and GitHub (Velopack) in the same cut | Neither has it, and both use the same copy-out. |
| Build shape | Self-contained, single-file, untrimmed | See below. |
| How Claude finds it | Copied out of the install to `%USERPROFILE%\.626modlauncher\`, behind a `.cmd` launcher | No App Execution Alias, so no manifest change. Avoids update-under-lock. See below. |

### Why untrimmed

Measured 2026-12-06, Store configuration, win-x64:

| Build | On disk | Result |
| --- | --- | --- |
| Single-file, untrimmed | 81.8 MB (34.8 MB deflated) | `tools/list` returned 22 tools, and `list_games` answered from the real registry |
| Single-file, trimmed | 17.2 MB, 69 trim warnings | Crashes on its first reply: "Reflection-based serialization has been disabled" |

Core serializes every persisted shape by reflection. A trim-safe server would need source-generated JSON contexts across all of Core, a separate project. The cost is about 35 MB of extra download, taking the Store bundle from roughly 88 MB to 123 MB. Revisit if Core ever moves to source-generated JSON.

### Why copy out, not an alias

Sanduhr's July design chose an `appExecutionAlias`, but what it shipped and got certified does something else. It copies the server into a stamped user folder behind a `.cmd` launcher. The reason is update-under-lock: up to about eight parallel Claude Code sessions keep the exe open. An exe inside the package, or in Velopack's `current\`, would stall Store servicing and Velopack's swap indefinitely. A new stamped folder never fights the lock.

The copy goes under `%USERPROFILE%`, not AppData. MSIX redirects a packaged app's AppData writes into the package's private store, where Claude could not find the server.

## The data-root problem

`McpConfig.DataRoot` hardcodes `%APPDATA%\ModManagerBuilder`. On a Store-only install, the app's `%APPDATA%\ModManagerBuilder` and `%LOCALAPPDATA%\ModManagerBuilder` really live in:

```text
%LOCALAPPDATA%\Packages\626LabsLLC.626ModLauncher_wz1chhb2h2v4a\LocalCache\Roaming\ModManagerBuilder
%LOCALAPPDATA%\Packages\626LabsLLC.626ModLauncher_wz1chhb2h2v4a\LocalCache\Local\ModManagerBuilder
```

The app is redirected there whenever the real folder didn't already exist. A server started by Claude runs outside the package, so it would read an empty registry or an unrelated one. Neb never shows this, because the GitHub build created the real folders first. Neb's package LocalCache holds no ModManagerBuilder, and that is also why the 0.29.0 packaged smoke wrote the real `games.json`.

**The app tells the server where its data is.** The app resolves the physical location of each root:

1. Write a probe file through the app's own view of the root.
2. Check whether it landed in the package's LocalCache counterpart or in the real folder.
3. Remove the probe.

The launcher passes the result to the server as arguments. The server accepts `--data-root <path>` (Roaming) and `--local-root <path>` (Local). With no arguments it keeps today's defaults, so the source-checkout `.mcp.json` and the tests are unchanged.

Off the Store, or when the app runs unpackaged, the probe finds the real folder, and the arguments match the defaults.

Inventoried 2026-12-06: the only read of the launcher's own Local folder is `McpManifest`, the cached game-definition feed. It moves to the local root. Two other `LocalApplicationData` uses stay on the real system folder, correctly:

- the EA import in `GameWriteTools`, which reads EA's own records;
- `RestorePointEngine`'s system-folder blocklist.

## Components

| Unit | Layer | What it does |
| --- | --- | --- |
| `McpArgs` | Mcp | Parses `--data-root` / `--local-root`, sets `McpConfig`, and runs before `McpManifest.Apply`. Unknown arguments are ignored. A missing path falls back to the default and is reported on stderr. |
| `ServerInfoTool` | Mcp | `BuiltUtc` reads `Environment.ProcessPath` when `Assembly.Location` is empty. Single-file fails to compile today on IL3000, a warning that is an error in this repo. The tool also gains `dataRoot` and `localRoot` fields, so an agent and the smoke can see which folders it answers from. The tool catalog version goes from 7 to 8. |
| `AgentToolInstall` | Core | Pure planning, no WinRT: the stamped version folder name, the launcher text, the setup strings (`claude mcp add --scope user 626-mod-launcher -- cmd /d /c "<launcher>"` plus the Desktop JSON with `cmd` and `["/d","/c","<launcher>"]`; `/d` skips the user's cmd AutoRun, whose output would corrupt the JSON-RPC channel), the prune plan (every stamped folder except the current one), `PlaceVersion` (copy beside the stamp, then rename in) and `CmdCanStart` (whether a client can start the launcher path through cmd at all). *(Updated after merge to match what shipped.)* |
| `DataRootProbe` | Core, with a filesystem seam | Given the app's view of a root and the package LocalCache counterpart, decides which is physical. Testable with temp folders. |
| `AgentToolService` | App | Refuses first when `CmdCanStart` says no (an account folder with `&` or `^`, or brackets and no space), before any copy. Places `mcp\ModManager.Mcp.exe` under the stamp through `PlaceVersion`, so the launcher's target never holds a half-copied exe, then writes the launcher atomically (temp file plus rename, ASCII, no BOM, CRLF) only when its bytes changed. Then it prunes, deleting only folders it can remove whole, and it must never delete a folder a running session has locked. **"Set up" is the launcher file existing**; nothing goes in app settings, so the state can't disagree with the disk. Set up, the startup refresh and Remove take turns on one lock. |
| Settings, "Agent tool" section | App | Before setup: one sentence and a "Set up the agent tool" button. After setup: the `claude mcp add` line and the Desktop JSON, each with Copy, a status line, and "Remove the agent tool". The launcher path isn't shown on its own line: both copyable strings carry it, and a third box only repeated them. All controls carry AutomationIds (`SettingsGroup.agent-tool`, `SettingsAgentToolSetUp`, `SettingsAgentToolCommand`, `SettingsAgentToolCopyCommand`, `SettingsAgentToolJson`, `SettingsAgentToolCopyJson`, `SettingsAgentToolRemove`, `SettingsAgentToolStatus`). |
| Startup refresh | App | When set up, run Set up again. The stamp is the server's version plus its write time, so an unchanged server places nothing and leaves the launcher's bytes alone; a changed one is copied, repointed and pruned. A Remove clicked during the refresh waits for it, and the refresh re-checks it is still set up before it starts. Best effort and silent. A failure leaves the old launcher working and is logged. |
| Build wiring | App csproj | Same shape as Sanduhr. A Store build or any publish runs a nested self-contained single-file publish of `ModManager.Mcp` and links the exe in as `mcp\ModManager.Mcp.exe`, with the outer Configuration (so Store builds Core without `FULL`). A plain Debug build doesn't carry it, so dev runs show "This build of 626 doesn't include the agent tool." The server's runtime is the publish's own RuntimeIdentifier when it names one (the Velopack script passes `-r` with `Platform=x64` regardless), otherwise `win-arm64` for an ARM64 platform and `win-x64` for everything else. The Store MSIX and the Velopack publish both pick up `mcp\` with no script change beyond confirming it is there. |

**"Remove the agent tool"** deletes the launcher, then every version folder it can remove whole, then any of `bin\`, `mcp\` and `.626modlauncher\` left empty. A copy a Claude session still runs stays, and the message says it goes on the next Set up or Remove. These are files 626 placed itself, outside any game folder, so the move-not-delete law for user and game files doesn't apply. **There is no confirm step**: Remove loses nothing that Set up can't put back in one click. The result message names the command that removes Claude's own entry (`claude mcp remove --scope user 626-mod-launcher`), which stays until the user runs it.

## Store submission

- **Seal:** `check-store-seal.ps1` adds `mcp\ModManager.Mcp.exe`, the single-file bundle, to its scan:
  - absent: `.626off`, `AntiCheatState`, the plugin loader;
  - present: the tool catalog, so the scan can't pass vacuously.
  
  Bundled assemblies are stored uncompressed, so a byte search finds them. Don't enable `EnableCompressionInSingleFile`.
- **Manifest:** unchanged. `runFullTrust` covers a second executable.
- **Reviewer letter:**
  - The package carries a second executable, the agent tool.
  - It is copied to the user's profile only when they click to set it up.
  - It runs only when the user's own MCP client starts it, communicates over local stdio, opens no network connection and adds no endpoint.
  - What an agent can read, what it can change, and the gates on those changes.
  - It never touches anti-cheat. On a ban-risk game, a write needs the same acknowledgment the app asks for.
- **Privacy:** `PRIVACY.md` and the 626labs.dev launcher section gain an agent-tool row. It runs locally and sends nothing to 626Labs. Its log is `agent-log.jsonl` under the data root. Removal adds `%USERPROFILE%\.626modlauncher\`.

## Tests

- `McpArgs`: both flags, either flag alone, none (defaults), a nonexistent path (falls back to the default), unknown arguments.
- `DataRootProbe`: probe lands in LocalCache, probe lands in the real folder, the root is unwritable (falls back to the real folder and reports it).
- `AgentToolInstall`: launcher text is ASCII and CRLF with no BOM, and quotes a path with spaces. The setup strings quote the launcher path. The prune plan keeps the current folder and lists the others.
- `ServerInfo`: built time comes from the process path when the assembly location is empty. `dataRoot` and `localRoot` echo the configured roots.
- **Build check:** a Store publish of the App contains `mcp\ModManager.Mcp.exe`, and the seal passes on it.

## Smoke (manual, `docs/smoke-tests/pending.md`)

1. **Fresh-identity packaged install.** A throwaway identity, with no real `%APPDATA%\ModManagerBuilder` touched by it. This is the case that proves the data root, because your Store install can't: its folders already exist.
   - Register a game in the app.
   - Click Set up.
   - Run the copied `claude mcp add` line.
   - In Claude, `list_games` returns that game, and `get_server_info` reports the data root inside the package LocalCache.
2. **Update under lock.** With a Claude session holding the server open, install a higher build. The new stamp is copied and the launcher repointed, and the old folder survives until the session ends.
3. **Velopack.** The same Set up and `list_games` on the GitHub build.
4. **A write through the gates.** `set_mod_enabled` on a ban-risk game is refused without acknowledgment, and the refusal is in `agent-log.jsonl`.

Restore the rig afterwards: remove the throwaway package and move `.626modlauncher` to the scratchpad.

## Out of scope

- Writing to `.claude.json`, or any other client's config, which Sanduhr's installer does.
- Trimming the server.
- arm64. The Store bundle is x64 only today, and the server follows the bundle.
- A live channel to the running app. The server stays headless on Core.
