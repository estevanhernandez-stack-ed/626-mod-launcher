## What's new

**The agent tool.** 626 can now hand Claude, or any app that speaks MCP, a passenger seat. In **Settings → Agent tool**, click **Set up the agent tool**, then run the one command it shows:

```
claude mcp add --scope user 626-mod-launcher -- cmd /d /c "C:\Users\<you>\.626modlauncher\bin\626-mcp.cmd"
```

Claude Desktop gets a JSON snippet to paste instead. 626 never edits another app's settings; you run or paste it yourself.

From then on Claude can:
- list your games and mods, and read what changed since your last good setup;
- turn mods on and off, install from an archive, apply loadouts and themes, and manage save mods;
- do all of it through the same checks the app uses.

A High ban-risk game still needs your acknowledgment in 626, and an agent can't give it. Removing a mod still needs an explicit confirm. Every call, refusals included, is written to `agent-log.jsonl`.

- **Local only.** It runs on your PC, only when the app you connected starts it, and talks to that app over a local pipe. No network connections, no listening port, no background service, nothing sent to 626 Labs.
- **In both installers.** The Microsoft Store build and the GitHub build both carry it. Set up copies it to `%USERPROFILE%\.626modlauncher\`, so a Claude session keeps running its own copy while 626 updates. The next start moves you to the new one and tidies up the old.
- **Easy to take back out.** **Remove the agent tool** in the same place deletes the copy and the launcher, then shows the `claude mcp remove` line for Claude's side. Do that before you uninstall 626: the copy lives outside the app.
- **Honest about odd account names.** If your Windows account folder has an `&` or `^` in it (or brackets and no space), Claude can't start a program from there, and Set up says so instead of handing you a command that quietly fails.

## Smaller things

- The README says to quit 626 before updating it from the Store; Windows can't replace the app while it's running.
- An arm64 build of the GitHub installer now carries an arm64 agent tool.

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/626-mod-launcher/compare/v0.29.0...v0.30.0
