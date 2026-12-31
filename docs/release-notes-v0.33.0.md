## What's new

**Desktop icons that start a game modded or vanilla.** Open the arrow on a game's **Play** button and choose
**Make desktop icons...**. You get a Modded icon, and a Vanilla one too if you tick the box. Click an icon and 626 puts
the game in that state and starts it, with no 626 window.

- 626 shows itself only when it needs you: a ban-risk acknowledgment, a Patch Day question, a game that is already
  running, or a game 626 no longer manages. The ban-risk question is never skipped.
- If 626 is already open, the icon hands the request to it. Clicking twice fast doesn't move your mods twice.
- An icon is an ordinary shortcut file on your desktop. Delete it to get rid of it; there is nothing else to undo.
- Under the hood, each icon opens a `mod626://play/<game>?mode=modded|vanilla` link. The installer registers it for
  your user only and removes it when you uninstall. The Store build declares it in its manifest.

## Fixes

- **"Play this" in Launch options starts ACE COMBAT 8 again.** A launch option now carries the same environment as the
  default launch, so the game starts through `EOSBootstrapper` instead of exiting mid-start.
- **A theme named in Russian or Chinese no longer replaces another one.** Each such name now saves to its own file.
- **A language that can't open no longer stops 626 at every start.** If the window fails to build in your saved
  language, 626 falls back to your Windows language, logs why, and starts.
- **YamlDotNet 18.1.2**, for the advisory GHSA-r5w3-c3gf-w53h.

**Full Changelog**: https://github.com/estevanhernandez-stack-ed/626-mod-launcher/compare/v0.32.0...v0.33.0
