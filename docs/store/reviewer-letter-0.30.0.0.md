# Notes for certification — reviewer letter — v0.30.0.0 (the agent tool)

> **Verified against the real package, not against master.** Built 2026-12-06 from `chore/store-0.30.0` (master
> `4b00c7a` plus the version bump) with `-p:Version=0.30.0.0`. Identity, version and capability were read out of
> the inner `AppxManifest.xml`. The seal ran with `-SkipBuild` against this build, so the hash is the scanned bundle.
> The packaged `mcp\ModManager.Mcp.exe` is 78.1 MB, file version 0.30.0.0.
>
> ```text
> File      : src/ModManager.App/AppPackages/ModManager.App_0.30.0.0_Store_Test/
>             ModManager.App_0.30.0.0_x64_Store.msixbundle
> Size      : 117.7 MB (123,395,264 bytes)
> SHA-256   : 391E2BE223AAF827470D04867089106AAA79EFC6D21EC29921724BAA618515DD
> Identity  : 626LabsLLC.626ModLauncher
> Publisher : CN=177BCE59-0966-4975-9962-10E36652141F
> Version   : 0.30.0.0            (application x64)
> Capability: runFullTrust  — the only one declared; no manifest extensions
> Seal      : OK — plugin loader + EAC-disable absent (app and agent tool); Nexus compiled in
> Tests     : 4364 passing (Core, master 4b00c7a)
> Submodule : external/626-mod-plugins pinned at nexus-v0.14.0 (87a1bdc)
> Endpoints : none added since 0.29.0.0 (the agent tool has no network code: no HttpClient,
>             WebRequest, socket or listener anywhere in src/ModManager.Mcp)
> ```
>
> **The honest headline.** This is the first release where the package carries a second executable, and the first
> where the app writes outside its own data folders and the game folders the user chose. Both happen only when the
> user clicks Set up. The precedent is Sanduhr (same publisher, certified), which ships the same copy-out pattern for
> its own MCP server. Nothing about anti-cheat, capabilities or endpoints changed, and no data is collected. The
> privacy statement already describes the agent tool (`PRIVACY.md`, the paragraph beginning "If you set up the
> agent tool").

---

```text
Hello reviewer,

Thank you for your time on version 0.30.0.0. This release adds one
optional feature: the agent tool.

WHAT CHANGED

1. The package now contains a second program, mcp\ModManager.Mcp.exe.
   It is our own code, built in the same pipeline as the app and from
   the same source, so it carries the same mod rules. It is a Model
   Context Protocol (MCP) server: it lets an AI assistant the user
   runs on their own PC (for example Claude) list the user's games and
   mods and make changes on the user's behalf.

2. Settings > Agent tool > Set up, clicked by the user, copies that
   program to %USERPROFILE%\.626modlauncher\mcp\<version>\ and writes
   a small ASCII batch file, %USERPROFILE%\.626modlauncher\bin\
   626-mcp.cmd, that starts it. Nothing is downloaded: the copy is
   byte-for-byte the file in the package.

   It is copied out because the assistant, not this app, starts it,
   and needs a path that stays the same across updates. A running
   assistant session keeps its own copy open, so a Store update never
   has to replace a file that is in use.

3. The app does not edit any other application's configuration. It
   shows the one command or JSON snippet the user runs or pastes
   themselves to connect their assistant.

4. Settings > Agent tool > Remove deletes those files again.

HOW THE AGENT TOOL BEHAVES

- It runs only when the user's assistant starts it, and talks to that
  assistant over standard input and output. It opens no network
  connection, listens on no port, installs no service and adds no
  startup entry.
- It works through the same rules as the app. Disabling a mod moves
  files to a holding folder and never deletes them. On a game marked
  as a ban risk, turning a mod on is refused unless the user has
  acknowledged the risk in the app itself, and the agent tool cannot
  give that acknowledgment. Removing a mod requires an explicit
  confirmation. Every call, including refusals, is written to a local
  log file.
- It cannot start a game.

ANTI-CHEAT

Nothing changed. The three launches named in our 0.28.1.0 letter
(Elden Ring through Seamless Co-op or Mod Engine 2 when the user has
installed them, and ACE COMBAT 8's offline launch) are the only ones
that start a game without its anti-cheat, and "Play vanilla" still
always starts through the store client with anti-cheat on. The agent
tool has no way to start a game. Neither program modifies, disables,
removes or replaces anti-cheat software or its files.

WHAT THIS DOES NOT ADD

- No new capabilities. runFullTrust remains the only one declared.
  No manifest extensions.
- No new network endpoints. The agent tool makes no network
  connections at all.
- No new data collection. Still no telemetry and no account of its
  own. Our privacy statement describes the agent tool, where it is
  copied, and how to remove it.
- No runtime code loading. The agent tool is compiled into the
  package and is the same file the user's copy contains.

WHY runFullTrust IS STILL REQUIRED

Unchanged from previous submissions. The app manages mod files inside
game installation folders chosen by the user, outside any sandboxed
location, launches games through the user's store clients or the
game's own executable, and reads store install records from the local
machine. Copying the agent tool to the user's profile folder is
ordinary Win32 file I/O under the same capability.

VERIFICATION

The submitted package was checked with a build-time seal script that
reads the compiled binaries, now including the agent tool, and
asserts that no runtime code-loading mechanism and no anti-cheat
disabling mechanism is present, and that the Nexus integration is
compiled in. All are verified for this build.

The change is covered by the automated test suite (4364 tests).
Set up, update and remove were run on the packaged app's own files,
including an update while an assistant session held the previous
copy open. The packaged app was also installed fresh, with no earlier
data, and the agent tool answered from that install's own data
folder and refused to turn on a mod for a game whose ban risk had not
been acknowledged.

Thank you again.
```

---

## What is deliberately not in the letter

- PR numbers (#441, #442, #443), the review fix pass, and the deferred-minor history.
- `cmd /d /c` and the AutoRun detail: an implementation choice, not something a reviewer weighs.
- The refusal on account folders named with `&` or `^`. It's an edge, and it refuses rather than doing anything.
- The case 1 detail. It passed 2026-12-06 on a loose-registered throwaway identity built from master `5564db4`;
  the full run is in `docs/smoke-tests/pending.md`. The refusal ran on a stand-in game, because the real Elden
  Ring's acknowledgment lives in the shared `_626mods` folder. **Re-run it on the release bundle if anything under
  `src/ModManager.Mcp` or `AgentTool` changes before submission.**
- Sanduhr by name. The precedent is ours to know. The reviewer sees this app's own behavior described in full.
