# Pending smoke tests

Running log of post-merge smoke needs the orchestrator can't verify automatically. Each entry: what shipped, what to test, why it matters. Strike entries through (or move to a "Cleared" section) once smoked.

> **The machine-readable half is `smoke.json`, beside this file** (backlog E3). This document is the
> prose record and stays the place to write a new entry in full; the catalogue is what an agent
> executes and what a run reports against. `scripts/smoke-run.ps1` reads it, and `SmokeCatalogueTests`
> fails the build if the two disagree about which cases exist.
>
> **Triage is complete (2026-10-02): nothing in the catalogue is `untriaged`.** It holds 103 live cases
> (31 harness, 71 human, 1 agentable) plus 18 `retired` entries. Those are sections below that were triaged as
> duplicates of a catalogue case, or superseded, and are kept as history. A NEW section added here
> starts untriaged until it is walked with Este. Untriaged means nobody has said whether it was exercised, which is not the same as
> untested and not the same as pending. That distinction is the whole reason the catalogue exists:
> read this file as a to-do list and you re-test things that were fine in May; read it as history and
> you ship believing something was covered when it never was.

> **2026-05-29 remediation status (verified against `git log` + code).** The 2026-05-28 live ER + Safe Clear pass surfaced 7 issues (`docs/superpowers/plans/2026-05-28-smoke-remediations.md`, decision log 2026-05-28). The priority-1/2 fixes are now **merged** — the old BLOCKED banners below have been cleared where the fix shipped:
>
> | Remediation | Status | Evidence |
> |---|---|---|
> | Task 1 — IniEdit bare-CR corruption | ✅ merged | `cf8aa3d` (PR #81) — `DetectNewline`/`NormalizeNewlines`, `.bak` byte-exact |
> | Task 2 — Safe Clear refusal fails open (bootstrapper games) | ✅ merged | `db1b6b2` + `bce00ae` (PR #82) — engine-runtime-exe match + fail-closed probe |
> | Task 3 — Play-vanilla with direct-inject DLLs crashes | ✅ merged | `946f4dc` + `66907a1` (PR #83) — vanilla step-aside verdict |
> | F3 — Seamless catalog config path wrong | ✅ merged | `bacc3d6` — covers all 3 Seamless layouts |
> | Task 4 — loader "required" → conditional framing | ✅ PR #88, live-smoked | `SelfProvidesProxy` + amber "MAY NEED"; amber confirmed on screen 2026-05-30 |
> | Task 5 — exe launch doesn't ensure Steam running | ✅ PR #89, live-smoked | `NeedsSteamRunning` + `SteamService.IsRunning`/`EnsureRunning`; Steam-closed → auto-start → Seamless launched, confirmed 2026-05-30 |
> | Task 6 — loader row hidden while its mods active | ✅ PR #93, decoupled + merged 2026-05-30 | inline distinguished LOADER row; toggling the loader moves only its own `dinput8.dll` — DECOUPLED (the cascade was built, then dropped after live testing showed the hosted `mods\` mods are inert-but-harmless with the loader off) |
> | Task 7 — Safe Clear success gives no confirmation | ⛔ OPEN | no `SafeClearSummary` / `SuccessBar` |
>
> Net: the merged fixes need a **live re-smoke** (code-verified, not yet exercised on the rig). Task 7 is the one remaining ⛔ item. Safe Clear is still only 1-of-8 live-smoked. Merged-fix re-smokes are consolidated in the new section at the bottom.

---


## Triage pass — 2026-08-17

First run of `scripts/smoke-run.ps1` plus Este walking the cases it cannot reach. **20 verified by
harness, 12 needed a person; of those twelve Este settled five.** Full run evidence:
`artifacts/smoke/results.json` (gitignored — re-run to regenerate).

**Verified by Este:**

- **Real Elden Ring saves work** — the BND4 walk (PR #49) is exercised in the field.
- **WSE tool zips install by drop** — the Windrose tools. Covers the tool-intake half of the Mod
  dashboard section.
- **Steam build-update warning fires** — he gets the "this game was updated, check your mods" note in
  normal use. Covers the Steam build-update (Phase 2) section.

**Unblocked, and now schedulable:**

- **UE4SS-missing dependency chips (PR #51)** and **framework intake (ELM)** were both marked BLOCKED
  on remediation Task 4. Task 4 shipped; the banners were never removed. Both are smokeable — see the
  corrected banners in each section.
- **Safe Clear round-trip + the UE4SS test** were planned together on the clean box and were what Este
  was starting when the add / repaint bug stopped him. **That bug shipped fixed in v0.18.1**, so the
  session that got blocked can now run.

**Second pass with Este, same day — five more settled:**

- **Drop-zip framework install works** ("it does go to where it needs to go, so far").
- **UE4SS-missing chips work** — "when it's not in the right spot, it definitely shows red." One
  loose end he raised and could not resolve from memory: the mods kept working while the chip was
  red, which would mean a UE4SS lived somewhere else. Worth a look — a red chip over a working setup
  is the false positive the Task 4 "MAY NEED" work exists to avoid.
- **Vanilla vs modded launch works** — launching Elden Ring the regular way does not bring Seamless
  Co-op in.
- **Nexus OAuth works**, and **download sends you to the mod page**. (Endorse is a separate action and
  was not named — still unconfirmed.)
- **Safe Clear refusal was a misread on my part, not his.** The case is not "cancelling the dialog
  works" — it is that Safe Clear must REFUSE to start while the game is running. Still open.

### The ban-risk gate has never fired, and there is no evidence it ever has

Este: *"the ban risk shows up. I've seen it, I just haven't seen it pop up when I start the game."*
That splits in two, and only half is expected behaviour.

- **Palworld is `medium`.** `BanRiskRules.ShouldGateEnable` gates on `high` only; medium and low are
  banner-only. No prompt is correct here.
- **Elden Ring is `high`** (remote feed, Steam app id 1245620) and has 11 mods.

**CORRECTION 2026-08-18: `ban-risk-acks.json` DOES exist** —
`<steamRoot>/_626mods/elden-ring/ban-risk-acks.json`, contents `["elden-ring"]`, written
2026-08-17 15:54. The original search looked in `%LOCALAPPDATA%\ModManagerBuilder`; per-game state
lives in the per-game data dir under the Steam root (`Scanner.DataDirForGame`). Elden Ring HAS been
acknowledged.

**Briefly filed as an unexplained defect, then disproved by running it.** The claim was that the gate
fired despite `IsAcked` being true, dated from screenshot timestamps that turned out to be
worthless — all six captures in `artifacts/banrisk/` carry mtimes **2 milliseconds apart**, and that
run had five- and six-second sleeps between them, so something rewrote them in a batch long after the
fact. Este questioned the timeline and was right to.

**Live repro 2026-08-18, and the gate is correct.** With `ban-risk-acks.json` containing
`elden-ring`, enabling a mod raises **no** dialog and the mod goes on. Disabling raises none either,
as designed. The gate fired the previous evening because the game was not yet acked at that moment;
the ack was recorded during that session and now suppresses it exactly as intended.

Two lessons kept rather than the finding: **a file mtime is not a timestamp of the event you care
about**, and the first repro attempt matched the always-present ban-risk BANNER instead of the dialog,
reporting a repro that was really a toggle in the ungated direction. The dialog is distinguishable —
it alone says *"Disabling is always reversible."*

Most likely benign: the gate ships from 2026-06-15 and those mods were enabled in May, and it only
fires on *enable* — already-on mods never re-trigger it. That is an explanation, not a verification.
Nobody has watched this gate work, and it is the one law in the repo that must not fail quietly.

**Test it without touching Elden Ring.** `monster-hunter-wilds` is `high` risk in the feed AND is the
Vortex-takeover fixture (16 staged mods, not yet in 626). Adding it and enabling one mod should raise
the gate. One action covers both open cases — and if the prompt does not appear, that is the finding.

### Ban-risk enable gate — VERIFIED 2026-08-17, by an agent that could not pass it

Driven through UIA against Elden Ring (`high` risk, feed appid 1245620). Disabling did not gate,
which is correct. Re-enabling raised the dialog: *"This game uses anti-cheat. Enabling mods for
online play can get your account banned. Disabling is always reversible."* Escape cancelled it, the
enable was refused, the mod stayed off, and **`ban-risk-acks.json` was never written** — the agent
reached the gate and did not satisfy it, which is the law working as designed.

The same dialog also verifies **feat/ban-safe-loaders Task 4**: it surfaces *Get Mod Engine 2* and
*Launch Seamless Co-op* under "The safe way to mod this game", with `Cancel` as the primary button
and `Enable anyway` secondary. Evidence in `artifacts/banrisk/`.

### UE4SS dependency chips — the test found a FALSE GREEN instead

Este's recollection was red-chip-but-mods-worked. The live test found the opposite and worse: with
`UE4SS.dll` moved aside and `dwmapi.dll` left in place, 626 reported `27 of 27 enabled` with zero
chips while the game threw *"Failed to load UE4SS.dll"* and `UE4SS.log` was never written. Filed as
**A13**. There is no second UE4SS.dll on the machine — that hypothesis is closed.

**Monster Hunter Wilds is NOT installed**, correcting an earlier note here: that folder is Fluffy Mod
Manager (`Modmanager.exe`, no game exe) and no `appmanifest_2246340.acf` exists. Vortex is staging 21
mods for a game that is not on the box. High-risk games that ARE installed: Elden Ring (in 626),
Helldivers 2, Marvel Rivals, Phasmophobia.

**Still genuinely open:** Safe Clear refusal while the game runs, Nexus endorse, and Vortex takeover
(which now needs a different fixture).

**Vortex takeover has a fixture now.** Six Vortex-staged games on the main box:
`monsterhunterwilds` (21 staged mods), `windrose` (19), `eldenring` (5), `assassinscreedshadows` (2),
`marvelsspiderman2` (2), `doomthedarkages` (1).

**CORRECTION 2026-08-18, twice over.** Monster Hunter Wilds was **not installed** when recommended —
that folder held Fluffy Mod Manager and there was no Steam appmanifest; the recommendation came from
a staging-folder count without checking the game existed. Este has since reinstalled it.

And **`taken-over.json` DOES exist** — `<steamRoot>/_626mods/windrose/taken-over.json`, written
2026-06-03, claiming the UE4SS Mods folder. **Vortex takeover HAS run.** The original claim searched
`%LOCALAPPDATA%` rather than the per-game data dir. The case needs re-scoping: what is untested is
takeover on a game where 626 has no prior state, not takeover at all. Windrose's `R5\vortex.deployment.json` is a stale
leftover, not a live conflict: it names one mod (`BonfireRadius_2x`) that is no longer on disk.

**A harness caveat that shapes what a dev build can smoke.** The Debug build cannot load the Nexus
plugin — `app-errors.log` shows a repeating `FileNotFoundException` for
`ModManager.Plugins.Abstractions, Version=0.14.0.0`. So every Nexus-dependent case is unrunnable on a
local Debug build regardless of fixtures, and the updates view reads 0 rows on it while the home badge
says 7. Smoke Nexus surfaces against a release or Store build.

---

## PR #49 — BND4 file-table walk (merged 2026-05-26)

> **STATUS — SMOKED 2026-05-27 (per Este).** ER save editing exercised on real saves and working; steps 1-3 considered cleared. Confirm step 4 (edit -> in-game round-trip) if not already run.

**Shipped:** ER save editor's reader + writer now locate save sections by BND4 entry NAME (`USER_DATA011` for the save header, `USER_DATA000`..`USER_DATA009` for the 10 character slots) instead of hardcoded byte offsets like `0x019003B0`. Future ER patches that reshape the file layout still work; patches that rename the save-header entry fail loud with `InvalidDataException` listing the names that WERE found — never silently corrupt a save.

**Synthesized-fixture tests cover** the read/write contract, the resilience claim (12-entry layout + relocated section + renamed header), and the per-entry bounds check at the parser seam. **What they can't cover:** real bytes shipped by FromSoft. The read path is the higher-regression-risk class.

**Smoke steps:**
- [ ] Open a real Elden Ring save in the Saves dialog → Characters section populates with correct name / level / runes / stats matching in-game values.
- [ ] Open a Seamless Co-op save (`.co2`) → Characters section populates correctly.
- [ ] Open a real save with NO active characters (every slot empty) → empty list, no exception toast.
- [ ] (Optional, higher value) Edit a stat on a real save → confirm the edit lands, a snapshot appears in the Snapshots list, and the in-game character reflects the change after launch.

---

## PR #51 — Mod-dependency detection (merged 2026-05-26)

> **UNBLOCKED 2026-08-17.** The Task 4 blocker below cleared and nobody removed the banner. `SelfProvidesProxy` is in `KnownDirectInjectMod`, the `MAY NEED` framing is in `ModRowViewModel.cs:306-309`, and `FrameworkDeps` now carries the conditional note ("Only needed if you run a direct-inject mod that doesn't bring its own proxy; Seamless Co-op and ReShade do"). This section is smokeable. Este plans the UE4SS-missing run on the clean box.
>
> *Original banner, kept for the record:* BLOCKED on remediation Task 4 (still OPEN as of 2026-05-29) — smoking then would have re-asserted the wrong thing.

**Shipped:** Every mod row in a framework-gated game (UE4SS, BepInEx, SMAPI, ME2, DLL proxy, Forge/Fabric) gets a red `NEEDS X` chip with a clickable get-link when the framework isn't installed. Post-drop status line names the missing framework and host (`". Heads up: this mod needs UE4SS — get it at github.com."`). Pure-core probe covered by 13 unit tests; App wiring verified by build only.

**Smoke steps:**
- [ ] Switch to Windrose on a machine where `R5/Binaries/Win64/ue4ss/UE4SS.dll` does NOT exist → every mod row shows a red `NEEDS UE4SS` chip; clicking opens the UE4SS releases page in the browser.
- [ ] Restore the UE4SS folder + click Redetect → chips disappear (Redetect funnels through `ReloadModsAsync`, which triggers the framework refresh).
- [ ] With UE4SS still missing, drop a `.pak` mod onto the window → post-drop status line ends with `. Heads up: this mod needs UE4SS — get it at github.com.`
- [ ] Switch to Elden Ring with neither `dinput8.dll` nor `modengine2_launcher.exe` present → direct-inject rows show `NEEDS DLL PROXY...`; folder rows (if any) show `NEEDS MOD ENGINE 2`. Drop a direct-inject mod → drop-line says "needs DLL proxy" (not ME2 — the chip-vs-drop-line agreement fix in commit `534c507`).
- [ ] Install `dinput8.dll` → DLL proxy chip disappears on direct-inject rows; ME2 chip remains on folder rows.

---

## PR #?? — Mod dashboard (Windrose-first tools + INI editor) (merged 2026-05-27)

> **STATUS — UNBLOCKED 2026-05-29 (CRLF fix merged `cf8aa3d`).** The INI editor's bare-CR corruption is fixed in Core (`DetectNewline`/`NormalizeNewlines`; `.bak` stays byte-exact). The INI-editor steps below are ready for live re-smoke. Tools-panel steps were always standing — both groups are live-smokable now.

**Shipped:** Per-game **mod dashboard** surface above the mod list. Two day-one features:

1. **Tools panel** — drop-zip installable third-party tools (WSE Save Editor + WSE Save Fix day-one catalog entries, by RimmyCode / WSE Project). Smart classifier in the existing drop pipeline routes tools to `ToolIntake.Install` (extract → pick runnable → register). Save-editing tools auto-snapshot the save folder before launching. Right-click a tool button → configure dialog (change runnable, toggle EditsSaves, rename, uninstall). Known-but-uninstalled catalog tools show `[Get ↗]` chips that open Nexus.
2. **Inline INI editor** — pencil icon on any mod row whose folder contains `.ini` files. Click → in-app text editor → save creates a `.bak` first (snapshot-before-write, ten retained per file). Restore previous reads the most recent `.bak`.

**Honor-the-builders:** NOTICE attribution block + Settings → About "Installed tools" section + tool button tooltip — all explicitly say "catalog metadata only, never bundled."

**Synthesized-fixture tests cover** classifier + intake + registry round-trip + INI snapshot retention. **What they can't cover:** the actual click → snapshot → Process.Start → exit detection flow on Windows, and the WinUI dialogs.

**Smoke steps:**
- [ ] Switch to Windrose, drop a tool zip whose filename contains "WSE Save Editor" → toast confirms catalog-matched install, button appears in the tools row, snapshot ran before any extraction.
- [ ] Drop an unknown utility zip with a single `.exe` and no mod signatures → toast says "Installed [name] as a tool for [game]", button appears (heuristic install).
- [ ] Click an installed tool tagged `EditsSaves: true` → status reads "Snapshotting save before launching…" → a new snapshot lands in the Saves dialog → tool process launches → close it → toast updates with the snapshot label.
- [ ] Right-click a tool button → configure dialog opens with current values populated → change the runnable → save → next click launches the new runnable. Click Uninstall → install folder + registry entry both removed.
- [ ] With a clean Windrose (no tools installed yet) → tools row shows `[Get WSE Save Editor ↗]` and `[Get WSE Save Fix ↗]` chips → click one → Nexus page opens in browser.
- [ ] Find a mod with `.ini` files → pencil icon appears on the row → click → editor dialog opens with file contents → edit + save → confirm a `.bak` lands in `_626mods/<game>/.ini-history/<modId>/` → re-open editor → Restore Previous loads the prior contents into the textbox → Save commits the restored state (now there are TWO `.bak`s).
- [ ] Drop a `.pak` mod zip → routes through normal mod intake (NOT tool intake) — confirms the mod-signature-wins rule.
- [ ] Settings → About → confirm the "Installed tools" section lists each installed tool with the never-bundled disclaimer.

**Why these matter:** every layer below the dialogs is unit-tested, but the click-to-launch flow, Process.Exited threading marshal, snapshot-then-launch ordering, and the WinUI dialog plumbing only get exercised on a real Windows machine.

---

## PR #?? — Framework intake (Elden Mod Loader) (merged YYYY-MM-DD)

> **UNBLOCKED 2026-08-17.** Task 4 shipped; see the note on PR #51 above. The chip-text steps (1, 4) that were waiting on it are now smokeable along with the mechanics.
>
> *Original banner, kept for the record:* BLOCKED on remediation Task 4 — the "required Elden Mod Loader" framing drove an unnecessary install in a live ER session.

**Shipped:** Per [`docs/superpowers/specs/2026-05-27-framework-intake-design.md`](../superpowers/specs/2026-05-27-framework-intake-design.md):

1. **ER chip rename** — `NEEDS DLL PROXY (DINPUT8/VERSION/WINHTTP)` → `NEEDS Elden Mod Loader`. Get-link points at Nexus mods/117.
2. **Drop-zip framework intake** — new Pre-check 0 in `AddModsAsync` runs before the existing engine-specific branches. `KnownFramework.Classify` matches catalog entries (day-one: Elden Mod Loader for FromSoft) by signature-files-all-present. On match: confirmation dialog → `FrameworkInstaller.Install` at game root with replaced files backed up to `_626mods/<game>/frameworks/<id>/backup/`. Manifest written atomically (camelCase JSON).
3. **Looks-like-framework nudge** — when a FromSoft zip has a proxy DLL at its root but doesn't match the catalog: nudge dialog with a GitHub feedback link.
4. **Settings → Installed frameworks** — lists every framework the launcher installed across all per-game data dirs. Per row: display name, author + install time + path, Get-link, Uninstall button (restores backup + removes installed files + tears down the framework dir).

**Honor-the-builders:** NOTICE attribution block calls out Elden Mod Loader (by TechieW) with "metadata only, never bundled" language. Settings → Installed frameworks shows author credit + Get-link per row.

**Synthesized-fixture tests cover:** `KnownFramework.Classify` (catalog match + engine-scoping + looks-like heuristic + nested-DLL no-match), `FrameworkInstaller.Install` (extraction + backup + manifest + forbidden-path refusal + directory-traversal refusal + no-overwrite-no-backup-snapshot), `FrameworkRegistry.List + Uninstall` (manifest enumeration + file restore + idempotent partial state). **What they can't cover:** the actual dialog flow on Windows + the post-install chip-disappear via `ReloadModsAsync`.

**Smoke steps:**

- [ ] Switch to Elden Ring without Elden Mod Loader installed → every direct-inject mod row reads `NEEDS Elden Mod Loader`; clicking the chip opens `https://www.nexusmods.com/eldenring/mods/117` in the browser.
- [ ] Drop the ELM zip into the launcher → confirmation dialog opens with the file list + author credit → confirm → toast: `Installed Elden Mod Loader (N files at game root)` → chip disappears on next reload → ELM's `dinput8.dll` is at the game root.
- [ ] Settings → Installed frameworks → ELM row visible with author + install date + path → click Uninstall → ELM files gone from game root; any backed-up files restored; chip returns on next reload.
- [ ] Make a copy of `dinput8.dll`, zip it alone (so it doesn't match ELM's signature which requires `mod_loader_config.ini` too) → drop it → feedback nudge dialog appears → "Open feedback link" launches the GitHub issue template; "Continue as mod" or Cancel both work.
- [ ] Manually craft a zip with `eldenring.exe` inside → drop it → install refused with a toast naming the forbidden path; no files extracted at game root.
- [ ] Drop a regular `.pak` or direct-inject mod zip → falls through to the existing intake unchanged; no framework confirmation dialog appears.

**Why these matter:** the install + uninstall paths touch the game root with file overwrites — the unit tests verify the backup + rollback math but the actual Windows file ops + the dialog flow only exercise on a real machine.

---

## PR #?? — Unified-catalog Phase 1: direct-inject mod config discovery (F3) (merged YYYY-MM-DD)

> **STATUS — UNBLOCKED 2026-05-29 (both blockers merged).** (a) Catalog path fixed in `bacc3d6` — the resolver now checks all three Seamless layouts, `SeamlessCoop/seamlesscoopsettings.ini` first ([KnownDirectInjectMod.cs:56](../../src/ModManager.Core/Catalog/KnownDirectInjectMod.cs#L56)). (b) Bare-CR corruption fixed in `cf8aa3d`. Steps below are ready for live re-smoke on a real Seamless install.

**Shipped:** Per [`docs/superpowers/specs/2026-05-27-unified-catalog-direct-inject-config-design.md`](../superpowers/specs/2026-05-27-unified-catalog-direct-inject-config-design.md):

- New `KnownDirectInjectMod` schema in `ModManager.Core.Catalog` (kind-tagged; future phases fold Tools + Frameworks into the same shape).
- Migrated `DirectInject.Catalog` from the private `Signature` array — same detection behavior, plus a new `ConfigPaths` field per entry. Seamless Co-op's path: `SeamlessCoop/seamlesscoopsettings.ini` + `ersc_settings.ini`.
- `DirectInjectModConfigResolver` looks up a mod's known config files, applies per-user override, returns only paths that exist on disk.
- Row builder hook — direct-inject rows now get a pencil icon when the catalog's known INI exists on disk (Seamless Co-op specifically).
- Settings → Direct-inject mod configs — minimum-viable override UX. Per-row "Override…" file picker; saved override re-renders rows on dialog close.

**Smoke steps:**

- [ ] On ER with Seamless Co-op installed at `<gameRoot>/Game/SeamlessCoop/` → mod list shows the Seamless Co-op row → pencil icon visible → click → INI editor opens with the actual `seamlesscoopsettings.ini` contents → edit + save → `.bak` lands under `<gameData>/.ini-history/seamless-coop/`.
- [ ] Custom-location scenario: move your Seamless INI to a different drive (e.g. `D:\some-other-place\settings.ini`) → pencil icon disappears. Settings → Direct-inject mod configs → row for Seamless's INI shows the catalog default → click "Override…" → pick the moved INI → status reads "Override saved for Seamless Co-op → D:\..." → close Settings → pencil icon returns; clicking it edits the override location.
- [ ] On ER WITHOUT Seamless installed → no Seamless row, no pencil icon, no errors. (Confirms the resolver returns empty when the catalog default doesn't exist on disk and no override is set.)
- [ ] Folder-tracked mods on any engine still get their existing recursive `*.ini` glob behavior — pencil icon visible for any mod with `.ini` files in its folder.

**Why these matter:** the resolver path is unit-tested but the row-render hook + Settings picker integration only exercise on a real Windows machine with a real Seamless install.

---

## Safe Clear + Restore (Phase 1B) (merged YYYY-MM-DD)

> **STATUS — 1 of 8 live-smoked; Scenario 4 fix merged, needs re-smoke (2026-05-29).** Step-1 orientation PASSED. Scenario 4 (game-running refusal) FAILED on 2026-05-28 — refusal didn't fire for bootstrapper-launched games — but is now **fixed** (`db1b6b2` matches engine runtime exes like `eldenring.exe`/`start_protected_game.exe`; `bce00ae` fails closed when the probe is unavailable, PR #82). Re-smoke Scenario 4 to confirm live. Remaining 6 scenarios STANDING and destructive on a live rig — run them only with a backup. Note: Scenario "Safe Clear success confirmation" (remediation Task 7) is still OPEN — the dialog closes without a success message.

**Shipped:** Per [`docs/superpowers/specs/`](../superpowers/specs/) — Settings → Reset launcher surface. User picks a clear mode ("Return to vanilla" or "Leave mods active"), optionally creates a restore point (timestamped archive of game folder + mod data + Nexus auth), optionally keeps Nexus connected, then executes. A `626-launcher-how-to-launch.txt` sheet is written at the game root describing the resulting state. Restore points are listed in Settings → Restore points; restoring one reverses the clear and removes the sheet. A `safe-clear.lock` file guards crash recovery: sealed point → offer restore; unsealed/missing → offer discard.

**Synthesized-fixture tests cover:** archive round-trip (tar/compress + extract), lock file state machine (sealed vs. unsealed), sheet text generation per clear mode, conflict detection (game root mismatch), Nexus-exclude logic, and forbidden-path gate during restore. **What they can't cover:** the WinUI dialog flow, process-running detection against a live game, actual Windows file moves + archive creation at scale, recovery dialog routing on next launch, and the end-to-end round-trip across a real two-drive install.

**Smoke steps:**

- [ ] **Vanilla clear + restore round-trip (two-drive ideal):** With a game on D: and `%APPDATA%` on C:, and a game that has at least one mod + a framework (e.g. ELM) + a direct-inject mod (e.g. Seamless Co-op): Settings → Reset launcher → "Return to vanilla", Create restore point ON, Keep Nexus ON → Clear. Confirm: dialog reports success + closes; launcher drops to empty-state; the game folder is vanilla + launches normally; `626-launcher-how-to-launch.txt` exists at the game root and says the game was returned to vanilla; Nexus still connected. Then Settings → Restore points → the new timestamped point is listed (games + size) → Restore → confirm → the game + its mods come back; the in-game-folder sheet is removed.

- [ ] **Leave-mods-active clear:** Reset → "Leave mods active" → Clear. Confirm: game stays modded + launchable; the sheet says "your mods are still active, launch with \<the mod launcher\>" + the required-launcher caveat; restore brings the launcher view back.

- [ ] **Keep-Nexus OFF:** Reset with the Keep-Nexus toggle OFF → Clear. Confirm: after the clear, Nexus is disconnected (re-auth required on next launch); `nexus.json` is absent and was NOT copied into the restore point.

- [ ] **Game-running refusal:** Launch the game process, then Settings → Reset → Clear. Confirm: dialog shows a refusal ("Close \<game\> before resetting") in the InfoBar and stays open; nothing is archived or moved; the game process is unaffected.

- [ ] **Skip archive:** Reset with "Create a restore point" UNCHECKED → Clear. Confirm: launcher resets; Settings → Restore points shows no new entry; the mod files were MOVED (not deleted) — verify the mod files still exist on disk in the restore-points working directory; nothing destroyed.

- [ ] **Interrupted-clear recovery:** Simulate a leftover `%APPDATA%\ModManagerBuilder\safe-clear.lock` before next launch. Two sub-cases: (a) lock points at a SEALED restore point → recovery dialog on next launch offers "Restore your saved setup" → confirm routes correctly into restore flow; (b) lock points at an UNSEALED or missing restore point → recovery dialog offers "Discard the incomplete archive" → confirm cleans up the partial state and continues to normal launch.

- [ ] **Restore conflict:** Clear a game (producing a restore point), then re-add a game with the same game id but a DIFFERENT game root path, then Settings → Restore points → Restore the earlier point. Confirm: restore is refused with a conflict message (the game root moved); nothing is overwritten; the restore point is intact.

- [ ] **Off-boarding sheet honesty (sideloaded mods):** On a game with at least one sideloaded mod (no recorded source URL), run a clear. Confirm: the `626-launcher-how-to-launch.txt` sheet lists those mods as "source not recorded — sideloaded" and leads with "your mods are preserved in the restore point" — a missing URL never implies a missing mod.

**Why these matter:** the archive + lock + restore state machine is unit-tested, but the WinUI dialog flow, process-running detection against a live game EXE, actual cross-drive file moves + archive creation at scale, and the recovery-dialog routing on next cold launch only exercise on a real Windows machine with a real game install.

---

## ReloadModsAsync unification — App behavior unchanged (2026-05-29)

After unifying mod listing on `ModListing.Resolve` (App + MCP share one read path), verify each engine world still renders identically:
1. [x] **Direct-inject world** — switch to elden-ring (Seamless + EML installed). **CLEARED 2026-05-29 (per Este): "looks the same as before"** on a live dev instance — Seamless Co-op + EML-loaded DLL mods, same chips, no bare "DLL mod loader" row.
2. [ ] **Scanner world** — switch to a BepInEx game (e.g. R.E.P.O.).
   - Expected: mod list unchanged; `classification.json` still refreshes on disk (the migrate + persist writes stayed App-side), no stale entries.
3. [ ] **Mod Engine 2 world** — switch to an ME2 config-backed game if available.
   - Expected: mod list unchanged from before the refactor.
4. [ ] Toggle a direct-inject mod off/on.
   - Expected: still reversible (moves to holding, returns), no behavior change.

---

## Loader visible + independently toggleable (DECOUPLED — 2026-05-30)

The DLL mod loader (Elden Mod Loader = `dinput8.dll`) now stays a visible row when hosting mods, marked with a **LOADER** chip, and toggling it moves **only its own `dinput8.dll`** — the hosted `mods\` mods are left in place. (The cascade this entry originally described was dropped: live testing proved the hosted `mods\` mods sit inert-but-harmless when the loader is off — they don't load, but cause no crash and the game launches fine, so dragging them to holding solved a non-problem. See PR #93 / handoff `docs/superpowers/handoffs/2026-05-30-decouple-loader-toggle.md`.) Core is unit-tested (`DirectInjectLoaderRowTests`, 6 cases: row present/tagged, disabled-loader tagged, disable-moves-only-dinput8, re-enable-restores-only-dinput8, transient flag); these confirm the App wiring + UX on a real install.

1. **Loader visible + chipped** — ER with Seamless + EML installed (`Game/dinput8.dll` + `Game/mods/*.dll`): the mod list shows a **DLL mod loader** row with a cyan **LOADER** chip, alongside its hosted mods (AdjustTheFov, etc.). Previously the loader row vanished — this is the fix.
2. **Toggle the loader OFF → only `dinput8.dll` moves** — toggle the loader row off → its own `dinput8.dll` goes to holding; the hosted `mods\*.dll` stay exactly where they are (still listed, just inert without the loader). The game's own files (eldenring.exe) are untouched. Game still launches.
3. **Toggle the loader ON → `dinput8.dll` restored byte-for-byte** — the hosted mods never moved, so nothing else changes.
4. **Individual hosted-mod toggle unchanged** — toggling a single hosted mod (e.g. AdjustTheFov) off/on still works independently.
5. **Toggle while the game is running** (the rollback path) — launch ER, then toggle the loader OFF → it should fail (the running-game guard) and leave `dinput8.dll` in the play folder (nothing stranded in holding). Same per-mod guard every other direct-inject row uses.

---

## 2026-05-28 remediation fixes — merged, need live re-smoke (2026-05-29)

These four shipped after the live session and are code-verified only. Each needs one live confirmation on the rig.

- [x] **IniEdit CRLF (Task 1, `cf8aa3d`) — PASSED 2026-05-30.** Edited Seamless `ersc_settings.ini` via the pencil → Save → on-disk bytes still CRLF (CR=59, LF=59, **bare-CR=0**); a byte-exact `.bak` landed in `_626mods/elden-ring/.ini-history/`. Forensic confirmation the bug was real: pre-fix `.bak` snapshots from 05/28 show **bare-CR=53/59**, every post-fix save shows bare-CR=0.
- [ ] **Safe Clear game-running refusal (Task 2, PR #82):** launch ER via Seamless (`ersc_launcher.exe` exits, `eldenring.exe` runs) → Settings → Reset → Clear → must **Refuse** ("Close ELDEN RING before resetting"); nothing archived or moved. Also: if the game-running probe can't enumerate, the clear refuses rather than proceeding.
- [x] **Play-vanilla step-aside (Task 3, PR #83) — FAILED then FIXED (PR #90), PASSED 2026-05-30.** First smoke: picking vanilla with `dinput8.dll` active crashed straight to `0xc000007b`, **no dialog**. Root cause: `AnyActiveProxyDll` scanned the mod-row list, which drops the loader row (owner of `dinput8.dll`) when its `mods\` has contents — guard went blind. Same root cause as the loader-vanishes-from-UI bug. Fix (PR #90): guard now checks **physical** top-level proxy-DLL presence via pure `DirectInject.AnyProcessLoadProxy`, decoupled from `Enabled()`. Re-smoke: guard dialog now fires before the crash. ✅
- [x] **Seamless catalog path (F3, `bacc3d6`) — PASSED 2026-05-30** (implicitly, via the IniEdit smoke). The Seamless row's pencil opened the real `SeamlessCoop/ersc_settings.ini` (the LukeYui-middle layout — catalog covers all three) and the edit round-tripped. Pencil found the right file, not a wrong/empty path.

## Still-open remediation backlog

Tracked in `docs/superpowers/plans/2026-05-28-smoke-remediations.md`:

- **Task 4** ✅ shipped (PR #88) + live-smoked — amber "MAY NEED" confirmed.
- **Task 5** ✅ shipped (PR #89) + live-smoked — Steam-closed → auto-start → Seamless launched.
- **Task 6** ✅ shipped (PR #93) + live-smoked — inline distinguished LOADER row; toggling the loader moves only its own `dinput8.dll` (DECOUPLED; the cascade was built then dropped after live testing showed the hosted `mods\` mods are inert-but-harmless with the loader off).
- **Task 7** ✅ shipped (`fix/safe-clear-success-confirm`) — Safe Clear now confirms on success: the Reset-launcher dialog shows a Success InfoBar naming the restore point + pointing to Settings → Restore points, and stays open (button relabels to "Done") so the message is seen before close. Needs live re-smoke (below). **This was the last open remediation — Tasks 1–7 are all shipped.**

---

## Safe Clear success confirmation (Task 7 — 2026-05-30)

Before this, a successful Safe Clear closed the dialog instantly — no confirmation, no pointer to the restore point. Now `SafeClearSummary.SuccessMessage` (pure Core, 4 tests) formats the confirmation and `SafeClearDialog` shows it in the existing `ResultBar` InfoBar switched to `Severity=Success`, keeping the dialog open until the user clicks **Done**.

1. **Vanilla clear + restore point ON** — Settings → Reset launcher → "Return to vanilla (restorable)", "Create a restore point" ON → Clear. Expected: dialog **stays open**; a green InfoBar reads "Reset complete. Saved a restore point from `<friendly date+time>`. Find it in Settings → Restore points."; primary button now says **Done**; clicking Done closes the dialog and the launcher refreshes. Confirm the named restore point actually appears in Settings → Restore points.
2. **Leave-mods-active clear** — Reset → "Leave mods active" → Clear. Expected: same green confirmation + restore-point line + Done button. (Message is mode-neutral — "Reset complete." — by design: the result doesn't carry the end-state, so it never claims "vanilla" on a leave clear.)
3. **Restore point OFF** — Reset with "Create a restore point" UNCHECKED → Clear. Expected: green InfoBar says "Reset complete. No restore point was created." and does NOT point to Settings → Restore points (nothing was saved). Done closes.
4. **With a warning** — if a non-fatal warning occurs (e.g. a Keep-Nexus path that can't copy), the green InfoBar still confirms success + restore point, then appends "Note: `<warning text>`".
5. **Friendly timestamp** — confirm the InfoBar shows a human stamp like `2026-05-30 14:32`, never the raw `20260530-143200`.
6. **Failure path unchanged** — a refused/failed clear still shows the red (Error) InfoBar and keeps the dialog open to retry; the button stays "Clear".

**Why this matters:** the formatter is unit-tested, but the InfoBar render, the keep-open-then-Done flow, the Error→Success severity switch, and the button relabel only exercise on a real WinUI dialog.

---

## Vortex takeover — break free from Vortex management (2026-06-02)

> **STATUS — no unit-test coverage (WinUI takeover UI).** The ownership probe + archive math (`ToolOwnership`, `VortexManifest`, taken-over registry) are pure-Core and tested; the banner, the on-block dialog, the dismiss-for-session behavior, and the re-deploy banner only exercise on a real WinUI instance against a real Vortex-managed folder.

**Shipped:** Per the Vortex Takeover plan (Task 10). The launcher detects folders a Vortex deploy still owns (marker files `vortex.deployment.*.json` / `__folder_managed_by_vortex`), surfaces a "break free" banner, locks owned mods read-only until taken over, and gates uninstall/toggle behind an on-block dialog. Take-over archives the marker out to `<gameDataDir>/vortex-takeover/<location>/` and records the folder in `taken-over.json` (camelCase) — the archive + registry are the reversible record (no UI undo yet). Re-deploy is detected separately and never re-locks an already-taken-over folder.

**Smoke steps:**

1. **Owned folder → banner + read-only rows.** With a game whose mod folder still holds a Vortex marker (`vortex.deployment.*.json` or `__folder_managed_by_vortex`), open the launcher on that game. EXPECT: a banner "Some folders here are managed by Vortex" with "Take them over" / "Dismiss" appears above the mod list, and mods in that folder show as read-only (no uninstall/toggle).
2. **Take them over.** Click "Take them over". EXPECT: status line confirms the takeover; the banner disappears; the folder's mods become managed (uninstall/toggle now available). On disk, the Vortex marker is moved out to `<gameDataDir>/vortex-takeover/<location>/` (folder no longer reads as owned), and `taken-over.json` lists the folder.
3. **On-block dialog (uninstall in a still-owned folder).** Try to uninstall a mod in a still-owned folder WITHOUT using the banner. EXPECT: the on-block dialog "Vortex manages this folder — take it over?" appears; confirming takes over the folder then proceeds; "Not now" cancels the uninstall.
4. **Dismiss persists for the session.** Dismiss the banner, then trigger a rescan (switch games and back, or redetect). EXPECT: the dismissed banner stays hidden for the session.
5. **Reversibility check.** After a takeover, confirm the archived marker exists under `vortex-takeover/`. (Undo is not yet surfaced in the UI — the archive + `taken-over.json` are the reversible record.)
6. **Re-deploy case (if you have Vortex).** After taking a folder over, re-deploy in Vortex so a marker reappears. EXPECT: a "Vortex re-deployed into a folder you took over" banner with "Take over again"; the folder's mods STAY managed (not re-locked).

**Why these matter:** the ownership resolver + marker-archive + registry round-trip are unit-tested, but the banner render, the read-only row state, the on-block dialog routing, the dismiss-for-session flag, and the re-deploy-without-re-lock behavior only exercise on a real WinUI instance with a real Vortex-managed install.

---

## PR (feat/vanilla-modded-launch) — honest vanilla vs modded launch (2026-06-03)

> **STATUS — NEEDS LIVE SMOKE.** UI behavior + on-disk step-aside/restore; covered by unit tests at the Core layer (FrameworkDisable, VanillaLaunch, DirectInjectSingleFile) but the launch-button flow + in-game vanilla run can't be unit-verified.

**Shipped:** The launch split-button now tells the truth per engine. "Play vanilla" used to be a static label that lied on file-presence games (pak/UE4SS mods load on any launch). Now it's a real two-mode launch: **Play vanilla** steps EVERY active loader aside (pak mod rows → holding, UE4SS proxy `dwmapi.dll` → `frameworks/ue4ss/disabled-proxy/`, direct-inject proxies → `_626/vanilla-proxy/`) and they STAY aside until **Play modded** restores EXACTLY the prior-active set (a deliberately-off mod stays off — the "8 of 12" guarantee). Stateful, no game-exit detection. One smart split-button whose label tracks on-disk mode; the opposite mode is in the dropdown. Reversible (move-to-holding, never delete; a stash-write failure rolls back the moves).

**Smoke steps (Windrose — pak + UE4SS):**
1. With mods enabled, the button reads "▶ Play (modded)" (or the effective target). Open the dropdown → "Play vanilla (no mods)" is the top item.
2. Click "Play vanilla". EXPECT: status "Vanilla mode — mods stepped aside"; the mod rows show OFF; the button re-labels to "▶ Play vanilla". On disk: pak mods moved to the disabled holding root, `dwmapi.dll` moved to `<gameData>/frameworks/ue4ss/disabled-proxy/`, and `<gameData>/vanilla-stash.json` lists exactly what was active.
3. Launch in-game and confirm it's actually vanilla — no UE4SS console, no pak mods loaded.
4. Back in the launcher, dropdown → "Play modded (restore mods)". EXPECT: the EXACT prior-active set comes back (a mod you'd deliberately left off stays off); button reads "▶ Play (modded)"; `vanilla-stash.json` gone.
5. Manual-toggle-clears-vanilla: step aside (Play vanilla), then manually toggle one mod row back ON. EXPECT: the stash clears and the button reverts to "▶ Play (modded)" (it stops claiming vanilla while a mod is live).
6. FromSoft (Elden Ring) check if available: Play vanilla steps the Seamless/dinput8 proxy aside too (vanilla isn't a lie there either); Play modded restores it.
7. **VARIANT FAMILY (regression — found in live smoke 2026-06-03, fixed):** with a multi-variant family like Faster Ships (FasterShips10 / _B / aaUltraFastShips collapsed onto one row with option chips), have ONE variant enabled. Play vanilla. EXPECT: the ENABLED VARIANT's `.pak` (e.g. `FasterShips10_P.pak`) is moved out of `~mods` — verify on disk, not just the row state. The original bug stepped aside the family's *representative* member (often the wrong/already-off variant) and left the active variant loading. `vanilla-stash.json` must list the real variant name (`FasterShips10`), not the representative. Play modded restores exactly that variant.

**Why it matters:** the label was actively misleading on the exact games that prompted this (Windrose). The reversibility law is load-bearing — a failed step-aside or stash-write must never strand the user's mod set in holding with no record. The auditor found + we fixed the stash-write-rollback gap. **Variant families** were the subtle miss: the family row's representative `Mod` isn't the active variant (that's in the option chips), so `ActiveModRows` had to expand families to their enabled variant members by real name — otherwise the active variant's pak never stepped aside (Faster Ships "seemed off" but still loaded). The in-game run + on-disk variant check are the parts tests can't reach (the App VM isn't unit-testable here).

---

## PR (feat/paks-root-base-game-filter) — loader-less UE-pak games (Witchfire) (2026-06-06)

> **STATUS — NEEDS LIVE SMOKE.** Core logic is unit-tested (PakClassifier, paks-root scan, base-pak guard incl. mirrors, preset auto-detect, Form round-trip); the App add-game flow + the on-disk result need a real-rig pass.

**Shipped:** Loader-less Unreal-pak games (no UE4SS) keep mods directly in `<Project>/Content/Paks` alongside the base game — Witchfire is the case. A new `paks-root` location form lets the launcher manage that folder while filtering base-game paks out (`PakClassifier`: name `pakchunk*-WindowsNoEditor` OR size ≥ 1.5GB). A hard guard refuses to ever move/delete a base-classified pak (covers `loc.Abs` + mirrors, on both the disable-move and uninstall-delete paths). The `ue-pak` add-game detection auto-picks: `~mods`/`LogicMods` subfolder present → loader convention; else → `paks-root` on `Content/Paks`. Single `UePakModLocation` primitive drives both the add-time seeder and the runtime `ModLocator` resolver (no drift).

**Smoke steps (Witchfire — loader-less UE-pak):**
1. Remove Witchfire from the launcher if present (its old entry has the wrong `Content/Paks/~mods` location from before this fix). Re-add it from Steam.
2. EXPECT: the launcher configures the mod location as `Witchfire/Content/Paks` with form `paks-root` (check games.json: `"path": "Witchfire/Content/Paks"`, `"form": "paks-root"`).
3. EXPECT in the mod list: the 2 mods show — `pakchunk30-2x-witchfire` and `zz_Funner_Witchfire`. The base game paks (`pakchunk0-WindowsNoEditor.pak` ~3.9GB, `pakchunk0optional-WindowsNoEditor.pak` ~591MB) DO NOT appear as rows.
4. Toggle a mod off → its pak moves to the disabled holding folder (reversible); toggle back → returns. The base game paks never appear and can't be disabled.
5. Confirm in-game: the 2 mods load as before (this fix only changes management, not how the paks load).

**Why it matters:** the prior add silently pointed Witchfire at a non-existent `Content/Paks/~mods`, so no mods were detected. The base-game filter is reversibility-critical — listing `pakchunk0` as a mod and letting the user disable it would break the game; the guard + classifier ensure the 4GB base pak can never be moved or deleted. App-VM/add-flow behavior isn't unit-testable here (test project can't reference the WinUI App), so the re-add + on-disk check are the parts only a live rig can confirm.

---

## PR #116 follow-on — per-mod UE4SS chip (false-chip fix) (2026-06-06)

> **STATUS — NEEDS LIVE SMOKE.** Core rule unit-tested (FrameworkApplicability.ModNeedsUe4ss); the row-chip gating is App-VM (not unit-testable here) — verify on the rig.

**Shipped:** The "needs UE4SS" chip was assigned engine-wide on every ue-pak row, so plain content paks (Witchfire) were falsely flagged. Now it's per-mod: a pure-Core `ModNeedsUe4ss(mod, locationPath)` returns true only for Lua/script mods (`Loader=="ue4ss"`) and Blueprint LogicMods paks (location leaf == `LogicMods`); the row-builder drops the UE4SS chip for any row that doesn't need it. Plain content paks in `~mods` or a `paks-root` location show no chip.

**Smoke steps:**
1. **Witchfire** (loader-less, plain content paks): the 2 mod rows show NO "needs UE4SS" chip. (Was: both falsely chipped.)
2. **Windrose** with UE4SS NOT installed: a Lua/script mod row (e.g. a `ue4ss/Mods` mod) STILL shows the "needs UE4SS" chip; a LogicMods pak row STILL shows it; a plain `~mods` content pak shows NO chip.
3. **Windrose** with UE4SS installed: no chips anywhere (framework present) — unchanged behavior.

**Why it matters:** UE4SS loads Lua scripts + Blueprint LogicMods; plain content paks load with no framework (there isn't even a UE4SS download for Witchfire). The old engine-wide chip told content-pak users to install something they don't need. The gating is App-VM logic the test project can't reach, so the per-mod-kind behavior is the part only a live rig confirms.

---

## Richer Steam detection (v0.6.2)
- Add Game → pick a popular game installed on Steam (e.g. Cyberpunk 2077): Name, Engine, Mod folder, App ID, AND Game folder all fill; Add works without Browse. Expected: game registers in one step.
- Add Game → pick a popular game NOT installed: Game folder stays blank, Browse still works. Expected: no crash, manual path still possible.
- Add Game → "Quick add from Steam" list shows cover art per game; games with no cached art show the empty placeholder, not a broken image.
- Main-window game switcher (top-bar ComboBox) shows each game's cover art beside its name (open + selected/closed state); non-Steam or no-art games show the placeholder swatch, not a broken image.

## App-wide exception sink (v0.6.2)
- Trigger an unhandled exception in a UI handler (e.g. temporarily throw in a button click): the app does NOT die or freeze, and `%LOCALAPPDATA%\ModManagerBuilder\app-errors.log` gets a timestamped `ui` line. Expected: a logged near-miss, not a silent dead UI. (Behavior is entry-point glue the test project can't reach — only a live rig confirms it.)

## Steam build-update warning (Phase 2)
- Switch to an installed Steam game for the first time on this build: no warning (baseline set silently). Re-switch: still no warning.
- Simulate an update: edit the game's `appmanifest_*.acf` `buildid` to a different value (or let Steam update it), then re-switch to the game in the launcher → the "Steam updated <game> — your installed mods may need rechecking" banner appears.
- Click "Mods rechecked" → banner clears and stays cleared on the next switch (baseline re-recorded). Confirm `games.json` shows the new `lastKnownSteamBuildId`.
- A non-Steam game (no app id) never shows the banner.

## Steam install-state filter (v0.6.2)
- Add Game → "Quick add from Steam": games with a pending Steam **update** (StateFlags=6, e.g. Marvel Rivals / Helldivers 2 / Wallpaper Engine) STILL appear — they're installed, just update-pending. Expected: not wrongly hidden.
- Start downloading a not-yet-installed game in Steam, then open Add Game while it's mid-download → it does NOT appear in the quick-add list. Expected: only fully-installed games are offered.
- Multi-library edge (if reproducible): the same app id installed in one library and mid-move/partial in another → the fully-installed copy is the one listed. (App-side IO + multi-library dedup — not unit-coverable; only a live rig with two libraries confirms.)

## Steam show-all picker (Phase 3)
- Add Game → the quick-add list is ordered most-recently-played first (your recent games at the top).
- Engine-undetected games (Marvel Rivals, Helldivers 2) now appear as "Set up" rows with art, not a plain text note. Clicking "Set up" pre-fills the manual form (name, game folder, app id) and leaves the engine for you to pick; Add then registers it.
- A fully-detected game still one-click-adds via the checkable list unchanged.

## Nexus enrichment — surfaced fields
- A mod identified via Nexus (md5/metadata) shows its endorsement count and a real download count on the row (download count was always blank before).
- A mod whose Nexus page was removed/taken down (available=false) shows a "Removed from Nexus" hint instead of a dead link.
- metadata.json carries nexusModId / nexusFileId / version for identified mods (persisted, survives a rescan — the groundwork for the future updates check).

---

## Nexus by-mod-id poll — refresh stats + updates-available (2026-06-14)

> **STATUS — NEEDS LIVE SMOKE.** Core is fully unit-tested (rate-limit parse + typed 429, `updated.json` mapper, `NexusRefresh` primitive + sweep/candidate/period selection, `NexusPollStamp`, `NexusLatestVersion` three-places carry-through + round-trip). The manual menu action, the debounced auto-check service, the setting toggle, and the UPDATE chip are App wiring the test project can't reach — verify against a real Nexus account with a personal API key on a modded library. See `docs/superpowers/specs/2026-06-14-nexus-by-mod-id-poll-design.md`.

**Shipped:** Refresh live Nexus stats on the *existing* library by polling Nexus **by mod id** (no archive re-find), and flag when a newer version exists on Nexus. One Core refresh primitive (`NexusRefresh.RefreshOne`: `GetMod` by id → refresh endorsements/downloads/available + capture `NexusLatestVersion`, preserve the installed `Version`/`NexusFileId`) fed two ways — a full manual sweep ("Refresh Nexus stats") and a debounced `updated.json`-narrowed auto-check on game load. Rate-limit-hardened client underneath (`x-rl-*` headers parsed, typed `NexusRateLimitException` on 429, ToS `Application-Name`/`Application-Version` headers). `UpdateAvailable` is computed (`NexusLatestVersion != Version`), never trusted blindly from disk.

**Smoke steps (Nexus connected with a personal API key, on a modded library — Windrose or Elden Ring with Backfilled or URL-identified mods):**

- [ ] **(a) Refresh fills stats with no archive.** On a game whose mods were identified earlier (have `nexusModId` or a Nexus `url` in `metadata.json`) but show blank/stale endorsements + downloads, open the game-options menu → "Refresh Nexus stats…". EXPECT: status line reads `Refreshed N mod(s), M update(s) available`; the rows now show live endorsement + download counts — with **no archive re-find** (the original zips aren't needed). Mods with no resolvable id (CurseForge-only, or no id/url) are silently skipped.
- [ ] **(b) UPDATE chip + tooltip on a newer-on-Nexus mod.** Have at least one mod where Nexus has a newer version than what's installed (or simulate by editing `metadata.json` so `version` is older than the live Nexus version). After a Refresh, EXPECT: that row shows the accent **UPDATE** chip; hovering it shows the tooltip `Nexus has {latest} — you have {installed}` with the real version strings. A mod that's current shows no chip.
- [ ] **(c) Auto-check flags a recently-updated mod within 24h of launch.** With the "Check for mod updates automatically" setting ON (default) and a mod that was updated on Nexus inside the poll window, switch to / load the game after >24h since the last poll for that game. EXPECT: the one `updated.json` call narrows to changed candidates, only those get refreshed, and the recently-updated mod gains the UPDATE chip without a manual sweep. Confirm `%LOCALAPPDATA%\ModManagerBuilder\last-nexus-poll-<gameId>.txt` updates to the poll time, and the next load inside 24h does NOT re-poll (debounced).
- [ ] **(d) Offline / rate-limited degrades silently.** Disconnect the network (or hammer the API to trip a 429), then load a game (auto-check path) — EXPECT: no crash, no error toast; the auto-check swallows the failure (logged via `AppDiagnostics`, never surfaced) and the session continues with the last-known stats. Run "Refresh Nexus stats…" while rate-limited — EXPECT: the sweep stops cleanly and the status line reads `Nexus rate limit reached — try again later.` (partial progress preserved, nothing thrashed).
- [ ] **(e) `nexusLatestVersion` persists + survives a rescan.** After a Refresh that captured a latest version, confirm `metadata.json` carries `"nexusLatestVersion"` (camelCase) for the affected mods. Switch games and back (or Redetect) → EXPECT: the field round-trips intact and the UPDATE chip state is preserved (the value isn't lost on reload).

**Why these matter:** every layer below the dialogs is unit-tested, but the menu-action wiring, the fire-and-forget auto-check on game load (off the UI hot path), the setting toggle, the UPDATE chip render, and the real rate-limit behavior against a live Nexus account only exercise on a real Windows machine with a connected personal API key and a modded library.

---

## Nexus endorse — one-click endorse ⇄ abstain per row (2026-06-15)

> **STATUS — NEEDS LIVE SMOKE.** Core is fully unit-tested (POST-body client path, `EndorseRequest`/`EndorseAsync` + graceful refusals, `ModMeta.Endorsed` three-places + camelCase round-trip, bulk `GetUserEndorsementsAsync` + `MapUserEndorsements` + pure `ApplyEndorsements`, refresh-sweep integration that can't be sunk by an endorsements-call failure). The heart affordance, the `ToggleEndorseAsync` VM action, the optimistic-flip-only-on-success behavior, and the real endorse/abstain round-trip against a live Nexus account are App wiring the test project can't reach — verify against a real Nexus account with a personal API key on a modded library. See `docs/superpowers/specs/2026-06-15-nexus-endorse-design.md`.

**Shipped:** One-click endorse (and un-endorse) on each Nexus-identified row — the give-back half of the Nexus loop, never automatic. The GET-only Nexus client gained POST-body support (mirrors `CurseForgeClient`); `EndorseAsync` writes `POST /v1/games/{domain}/mods/{id}/{endorse|abstain}.json` with body `{"Version": installedVersion}` and surfaces 4xx precondition refusals as a friendly status line (the two known codes `NOT_DOWNLOADED_MOD` / `TOO_SOON_AFTER_DOWNLOAD` mapped to human text, any other code's own `message` passed through) — never a throw; 429 still raises the typed `NexusRateLimitException`. New persisted `ModMeta.Endorsed` (`bool?`, three-places, camelCase) records the user's intent and survives a rescan. The bulk `GET /v1/user/endorsements.json` list is fetched once per refresh sweep and applied via the pure `ApplyEndorsements`, so hearts stay accurate library-wide (including mods endorsed outside the launcher) without per-mod calls. The heart shows only on Nexus-identified rows when connected; the toggle flips the heart only on a successful, non-refused response.

**Smoke steps (Nexus connected with a personal API key, on a modded library — Windrose or Elden Ring with Backfilled or URL-identified mods):**

- [ ] **(a) Heart visibility.** On a connected Nexus account, a row identified via Nexus (has `nexusModId`) shows a heart affordance in the chip / icon-button area. A row with no Nexus id shows NO heart. Disconnect Nexus → the heart disappears on the next reload. (Visible only when `NexusModId` is set AND Nexus is connected.)
- [ ] **(b) Endorse fills the heart.** Click an outline heart on a mod you've downloaded → the heart fills (accent) and the status line confirms `Endorsed "{name}" on Nexus.`. Confirm on the Nexus website that the mod now reads as endorsed by your account.
- [ ] **(c) Abstain empties the heart.** Click the now-filled heart again → the heart returns to outline and the status line reads `Retracted endorsement for "{name}".`. Confirm the Nexus website reflects the retraction.
- [ ] **(d) Friendly refusal, no flip, no crash.** On a mod that's NOT been downloaded (or one downloaded too recently for Nexus's post-download wait window), click the heart → the status line shows the friendly refusal text ("You need to download this mod before you can endorse it." or the wait-window message), the heart does NOT flip, and the app does not crash. An unknown refusal code surfaces Nexus's own human `message` (still no flip, no throw).
- [ ] **(e) Bulk sync fills hearts for outside-the-launcher endorsements.** Endorse a mod directly on the Nexus website (one the launcher already lists), then run the game-options menu → "Refresh Nexus stats…" (or trigger the auto-check). EXPECT: that row's heart fills without ever clicking it in the launcher — the one `GET /v1/user/endorsements.json` call applied the real state. A failure of that single endorsements call does NOT abort the stats sweep (counts still refresh).
- [ ] **(f) `endorsed` persists + survives a rescan.** After endorsing in the launcher, confirm `metadata.json` carries `"endorsed": true` (camelCase) for the affected mod. Switch games and back (or Redetect) → EXPECT: the heart stays filled (the field round-trips intact, persisted user intent isn't lost on reload).

**Why these matter:** every layer below the button is unit-tested, but the heart render + visibility gating, the `ToggleEndorseAsync` wiring, the no-optimistic-flip-on-refusal behavior, the bulk-list application during the live refresh sweep, and the real endorse/abstain round-trip against a connected Nexus account only exercise on a real Windows machine with a personal API key and a modded library.

---

## Engine detection — 2-level Unreal probe (2026-06-15)

- [ ] **Marvel Rivals (2-level UE5) auto-detects.** Add Marvel Rivals from Steam/Epic (or point at its install). Expect: engine detected as `ue-pak`; mod path resolves to `MarvelGame/Marvel/Content/Paks/~mods`. Drop a `.pak` into `~mods` → it shows as a mod row and toggles on/off (moves to holding, not deleted).
- [ ] **Single-wrapper games still work (no regression).** A previously-working single-wrapper UE game (e.g. Palworld `Pal/...`, Hogwarts `Phoenix/...`) still detects and lists mods exactly as before.
- [ ] **Engine sibling is not mis-detected.** A UE install with an `Engine/Content/Paks` beside the project resolves to the project folder, never `Engine` (no engine paks listed as mods, mods never routed into `Engine`).
- [ ] **Big install stays fast.** Adding a game with a large/deep folder tree does not hang the add (the probe is budget-bounded).

---

## Ban-risk enable gate — profile-apply path prompts once (2026-06-15)

> **STATUS — NEEDS LIVE SMOKE.** The gate decision (`BanRiskRules.ShouldGateEnable`), the live `ByAppId` risk resolve, and the per-game ack persistence are unit-tested in Core; the dialog wiring + the profile-apply route through `MainViewModel.LoadProfileAsync` are App wiring the test project can't reach. See `docs/superpowers/specs/2026-06-15-ban-risk-safety-design.md`.

- [ ] **Profile-apply gates once (no per-row bypass).** On an un-acked high-ban-risk game, save a profile that has mods enabled, turn those mods off, then open Profiles → Load that profile. EXPECT: the ban-risk warning prompts **once** (not per mod) before anything is enabled; confirming applies the profile and enables the mods; cancelling applies nothing (no mod is enabled, the status line reads "Load cancelled.") — the profile-apply path no longer bypasses the gate.

---

## Ban-risk safety (2026-06-15)

- [ ] **Gate fires on a high-risk game.** Flag a local game `banRisk: "high"` (manual registry/manifest edit). Enabling a mod prompts the ban-risk acknowledgment naming the game. Cancel -> nothing enables, the row reverts. Enable anyway with "Don't warn me again for this game" -> enables, and the next enable does NOT re-prompt.
- [ ] **Banner persists.** The ban-risk banner shows on that game and stays visible after the ack; its copy is ban-specific, not the co-op-desync wording.
- [ ] **Medium = banner only.** A `banRisk: "medium"` game shows the banner but never prompts; a null/None game shows neither.
- [ ] **Bulk gated once.** "Enable all" / applying a profile that enables mods on the un-acked high game prompts once (no per-row bypass).
- [ ] **Disable is never gated.** Disabling a mod on a high-risk game is always immediate (reversibility — getting safer needs no friction).

---

## Plugin slice B1 — Nexus as a plugin (2026-06-15)

> **STATUS — NEEDS LIVE SMOKE.** B1 (plugin + App rewiring) is built + whole-branch-reviewed (purity + correctness both approve). The committed branch is **fail-closed** (empty `PluginSigningKey` — no plugin loads) until sub-project 5 mints the real key; these smokes were set up with a **local dev-signed** plugin (dev SPKI pinned locally + reverted; the dev-signed `ModManager.Plugin.Nexus.dll` + `.sig` deployed to `%LOCALAPPDATA%\ModManagerBuilder\plugins\`). Re-run the dev-sign if the plugin is rebuilt. Core's `Scanner`/identify still uses its own `NexusClient` (that's B2).

- [ ] **FULL loads the dev-signed Nexus plugin** and the endorse heart, "Refresh Nexus stats", and the UPDATE chip all work *through the plugin* (parity with the old in-core App-facing Nexus). The plugin assembly contains no API key (read per-call from the on-machine store).
- [ ] **Stats refresh never wipes a heart** — endorse a mod, run a stats refresh; the filled heart survives (the per-mod fetch returns `Endorsed: null`, so `SourceMetadataMapper` preserves it).
- [ ] **Endorse refusal degrades** — endorse a not-yet-downloaded mod → friendly status line, no crash, heart doesn't flip (the plugin's `SetEndorsedAsync` returns `Refused`).
- [ ] **Scan-time identify still works (B2 not done)** — Core's `Scanner` still enriches mods via its own `NexusClient` on add/rescan; md5-identify, manual-match, Vortex-identify unchanged.
- [ ] **STORE flavor is sealed** — build/run `-p:Configuration=Store` → no plugin loads (host compiled out), no user-facing Nexus surface, core fully functional; STORE dll has no `LoadFromStream`/`PluginHost`/`AssemblyLoadContext`.

---

## Plugin slice B2a — scan-time identify routes through the plugin (2026-06-18)

> **STATUS — NEEDS LIVE SMOKE.** B2a grew the `IModSource` contract (identity/credit fields + `SourceIdentifyResult`) and rewired Scanner's three identify methods (`Md5IdentifyAsync`, `Md5IdentifyArchivesAsync`, `IdentifyVortexNexusAsync`) plus `Ue4ssLuaInstaller.IdentifyMetadataAsync` from the in-Core `INexusClient` to the Abstractions `IModSource?` (null source → no-op `IdentifyResult(0)`, the zero-plugins / STORE path). Core stays NOT-yet-Nexus-free — `NexusClient`/`INexusClient` remain for the bulk endorse-state + `NexusRefresh` paths that B2b migrates. Full Core suite green (1350 passed, incl. `CorePurity` + the rewired `Md5Identify`/`VortexNexusIdentify`/`Ue4ssLuaMetadata` tests); plugin + FULL + STORE builds clean; STORE dll still carries no loader symbols. Identify is read-only — no file-op/reversibility surface. Set up the same way as B1 (local dev-signed plugin in `%LOCALAPPDATA%\ModManagerBuilder\plugins\`). See `docs/superpowers/plans/2026-06-18-plugin-nexus-B2a.md`.

- [ ] **FULL: scan-time identify flows through the dev-signed plugin.** On a FULL build with the dev-signed Nexus plugin loaded and Nexus connected, add/rescan a game with identifiable mods — md5-identify (loose + archived), manual/Vortex-recorded identify, and UE4SS Lua-mod identify all enrich rows (title/author/image/url/category/endorsements/downloads/latest-version) *through the plugin's `IModSource`*, with parity to the old in-Core `NexusClient` path. The plugin assembly still carries no API key (read per-call from the on-machine store).
- [ ] **STORE: identify no-ops cleanly.** On a STORE build (no plugin host, registry empty → `IModSource` is null), add/rescan the same game — identify is a clean no-op (`IdentifyResult(0)`): rows list and toggle normally, no Nexus enrichment, no crash, no error toast. (This is the zero-plugins path the null-source guard covers.)
- [ ] **Identify never wipes a heart.** On a row already endorsed (heart filled), a rescan that re-runs identify must not clear the heart — the grown `SourceModMetadata.Endorsed` stays null on the identify path and `SourceMetadataMapper.Apply` null-coalesces (`?? meta.Endorsed`), so the persisted intent survives.
- [ ] **Endorse (per-mod write) still works through the plugin** — the one-click heart endorse/abstain (B1) is unaffected.
- [x] ~~⚠️ **KNOWN REGRESSION (B1-introduced, caught by the B2a adversarial review — B2b fixes it).** "Refresh Nexus stats" and the 24h auto-poll were moved to a per-mod `FetchMetadataAsync` loop in B1, which silently dropped two bulk features: (1) the **library-wide endorse-heart sync**; and (2) the **rate-limit-aware windowed poll**. `NexusRefresh.RefreshAllAsync`/`SelectCandidates`/`ApplyEndorsements` were orphaned. The heart was never *wiped* (the `Endorsed: null` guard holds) — it was the *sync* and *backoff* that were gone.~~ **RESTORED in B2b-1 (2026-06-18).** The bulk endorse-state + updated-window reads now live on the `IModSource` contract (`GetUserEndorsementsAsync` / `GetRecentlyUpdatedAsync` + `SourceRateLimitException`); `NexusRefresh` was reworked onto them and both call sites rewired to the bulk path — `RefreshNexusStatsAsync` → `NexusRefresh.RefreshAllAsync` (library-wide heart sync back), `NexusUpdatePoll.MaybePollAsync` → windowed `GetRecentlyUpdatedAsync` → `SelectCandidates` → `RefreshAllAsync` with the stamp written **only on a non-rate-limited sweep** (a 429 leaves the stamp untouched so the poll retries next launch). `NexusRefresh.Overlay` keeps its *selective* refresh (stats + `NexusLatestVersion` only; identity / installed `Version` / `NexusFileId` / `Endorsed` / `IsManual` preserved) — distinct from `SourceMetadataMapper.Apply`. See the B2b-1 live-smoke checks below.

### B2b-1 live-smoke — the restored regression (verify behavior, not just compile)
- [ ] **Library-wide heart sync restored.** On a connected Nexus account, endorse a mod **on the Nexus website** (one the launcher lists, never endorsed in the launcher). Run game-options → "Refresh Nexus stats…". EXPECT: that row's heart fills — the one `GET /v1/user/endorsements.json` in `RefreshAllAsync` applied the real state. A failure of that single endorsements call does NOT abort the stats sweep (counts still refresh).
- [ ] **Rate-limited poll leaves the stamp unwritten.** Trip a 429 (hammer the API, or point at a throttled key) on game load with the auto-check ON and >24h since last poll. EXPECT: no crash; the poll does NOT write `%LOCALAPPDATA%\ModManagerBuilder\last-nexus-poll-<gameId>.txt` (so the next launch retries) — confirm the stamp's mtime is unchanged. A clean (non-429) sweep DOES stamp.
- [ ] **Selective overlay never clobbers a manual match.** On a manually-URL-matched row (custom title), run "Refresh Nexus stats…". EXPECT: stats (endorsements/downloads) + UPDATE chip refresh, but the title / author / heart stay exactly as set — the selective `Overlay` doesn't touch identity or `Endorsed`.

## Plugin slice B2b-2 — Core is Nexus-client-free (2026-06-18)

> **STATUS — VERIFIED (code + gate).** B2b-2 deleted the orphaned Core Nexus client cluster — `NexusClient`, `NexusRequests`/`NexusOptions`, `INexusClient`, `NexusEndorse`, `NexusRateLimit`, and the client DTOs (`NexusMd5Match`, `NexusUser`, `NexusUpdateEntry`, `NexusEndorsement`, `EndorseOutcome`/`EndorseAction`) — and relocated the client-impl tests to two new plugin-side test projects (`tests/ModManager.Plugin.Nexus.Tests`, `tests/ModManager.App.NexusValidate.Tests`). `NexusService` (App) had its `Client` property + `NexusClient`/`NexusOptions` usage dropped; validation is now a minimal inline `GET /v1/users/validate.json`, with the credential store + connection state staying App-side. `NexusDomains` (manifest facade), `NexusRefresh`/`NexusPollStamp` (ModMeta helpers), `SourceMetadataMapper`, and the `ModMeta.Nexus*` fields STAY — those are our types, not client code. See `docs/superpowers/plans/2026-06-18-plugin-nexus-B2b.md` Tasks 7–9.

- [x] **The done-when grep is clean.** `grep -rn --include="*.cs" "Nexus" src/ModManager.Core/` returns ONLY `NexusDomains`/`NexusDomain` (manifest facade), `NexusRefresh`/`NexusRefreshResult`/`NexusPollStamp` (ModMeta helpers), `SourceMetadataMapper`, the `ModMeta.Nexus*` field names (`NexusModId`/`NexusFileId`/`NexusGameDomain`/`NexusLatestVersion`), the `INexusGate` connection/key abstraction, and the `IdentifyVortexNexusAsync` Scanner method — **no `NexusClient`/`NexusRequests`/`INexusClient`/`NexusOptions`** in any `.cs` source.
- [x] **The restored regression still holds.** `RefreshNexusStatsAsync` and `NexusUpdatePoll.MaybePollAsync` still compile and route through `NexusRefresh.RefreshAllAsync` over the loaded `IModSource` (`NexusSource`) — the cluster deletion didn't disturb the B2b-1 bulk-sync wiring.
- [x] **The gate is green.** Core suite (1280 passed, 0 failed) + the two relocated plugin test projects (`ModManager.Plugin.Nexus.Tests` 48/48, `ModManager.App.NexusValidate.Tests` 8/8) + plugin build + App FULL + App STORE all 0 errors. STORE output carries no `ModManager.Plugin.Nexus.dll` (plugin-impl-dll-free) and the entire `PluginHost` loader (`AssemblyLoadContext` + load-from-stream) compiles out under `#if FULL` (loader-free).
- [x] ~~⚠️ **Known parity gap — Nexus category labels.**~~ **RESTORED (2026-06-18, Este chose restore over accept).** `NexusModSource` now fetches the per-domain category dictionary once per game (`GET /v1/games/{domain}.json`, cached for the session) and resolves `category_id` → name on identify + fetch, so `ModMeta.Category` fills again in FULL — full parity with the pre-extraction `NexusClient`. Best-effort: a failed/offline game-info fetch leaves `Category` null without throwing (covered by `NexusCategoryTests`).
- [ ] **Live smoke — full Nexus surface still works through the plugin (FULL).** On a FULL build with the dev-signed Nexus plugin loaded and Nexus connected, the whole Nexus loop — scan-time identify, "Refresh Nexus stats" (with library-wide heart sync), the endorse heart, the UPDATE chip, manual-URL match, category labels, and the 24h auto-poll — works with parity to before the cluster deletion. Nothing regressed from removing Core's client.
- [ ] **Live smoke — STORE stays sealed.** STORE build/run: no plugin loads, no user-facing Nexus surface, core fully functional (toggling/intake unaffected). Validation/connection UI either hidden or cleanly no-ops with no Nexus client present.

---

## Plugin slice 5c-consumer — signed plugin feed fetch/install (2026-06-18)

> **STATUS — BUILT + FIXTURE-TESTED; live loop pending 5c-producer.** The consumer is fully implemented and unit-tested against a hand-signed fixture (a throwaway test keypair), proving the full trust chain without the real production key or a live GitHub release. The live loop (Nexus connect → fetch the real signed `plugins.json` from `626-mod-plugins` → verify against the pinned production key → download + verify the `ModManager.Plugin.Nexus.dll` → hot-load) CANNOT be live-smoked until 5c-producer publishes the feed. Until then, the feed URL 404s and fail-silent leaves the app exactly as it is today — no regression, no plugin removed.

**What was built:** `PluginIndex` + `PluginGate` + `PluginIntegrity` + `InstalledPluginsStore` (pure Core, camelCase, all unit-tested) + `PluginFeedInstaller` (headless orchestration over an injected download delegate — no `HttpClient` in Core) + `PluginHost.LoadOne` (hot-load seam, App-side FULL) + `PluginFeedSource` (HTTP delegate + 24h debounce + first-install bypass + connect-trigger + hot-load glue, App-side `#if FULL`) + `AppSettingsService.KeepPluginsUpdated` (default on, camelCase, round-trip tested) + Settings UI toggle + installed-plugin status line (FULL only).

**Gate (run after 5c-producer publishes):**

- [ ] **FULL: Nexus connect → plugin auto-installs.** On a FULL build, connect Nexus (Settings → enter personal API key → Connect). EXPECT: within seconds, `%LOCALAPPDATA%\ModManagerBuilder\plugins\nexus.dll` and `nexus.dll.sig` exist on disk; `installed-plugins.json` in the same folder records `{"versions":{"nexus":"X.Y.Z"}}`; the Nexus surface (endorse heart, Refresh Nexus stats, UPDATE chip) is live without a restart.
- [ ] **FULL: first-ever connect lights up the surfaces with NO rescan.** On a clean machine (no plugin installed yet), connect Nexus. EXPECT: the endorse hearts + "Refresh Nexus stats" appear the moment the plugin hot-loads — without manually rescanning or switching games. (`PluginFeedSource.PluginLoaded` → `MainViewModel.WirePluginFeed` re-notifies `NexusActionsAvailable` on the UI thread and reloads rows.)

> **NOTE — plugin UPDATES apply on next launch; fresh installs hot-load live.** A first-ever install hot-loads immediately (the registry was empty, so `ModSourceRegistry.Add` registers it live). But if a plugin was already loaded at startup, a feed UPDATE that installs a newer dll does NOT go live mid-session — `ModSourceRegistry.Add` no-ops when the id is already registered, so the new version is picked up on the next launch. A true mid-session hot-swap (ALC unload + reload of an already-registered source) is a future enhancement, intentionally out of scope here.
- [ ] **FULL: 24h debounce holds.** After a successful install, reconnect Nexus. EXPECT: the debounce fires (`last-plugin-check.txt` is recent) — no second download, no churn. After 24h (or manual delete of the stamp), the re-check runs and re-installs only if the feed carries a newer version.
- [ ] **FULL: "Keep plugins updated" toggle gates re-checks.** Turn "Keep plugins updated" OFF in Settings. Reconnect Nexus (with >24h elapsed). EXPECT: no re-check runs (the setting gates debounced updates; the first install when nothing is installed still fires regardless).
- [ ] **FULL: offline / bad index sig → fail-silent, no dll removed.** Disconnect the network (or point `FeedUrl` at a 404), then reconnect Nexus. EXPECT: no crash, no toast, no plugin removed, the installed plugin continues to load normally on the next cold launch.
- [ ] **STORE: no plugin surface.** Build/run `-p:Configuration=Store`. EXPECT: `PluginFeedSource` is absent (compiled out by `#if FULL`); no `MaybeFetchOnConnectAsync` call; no `last-plugin-check.txt`; Settings shows "Plugins are a desktop-only feature" (or the status row is hidden); the STORE dll contains no `PluginFeedSource` symbol. The STORE gate already verified this at commit time (0 errors, 0 warnings on the STORE build).

**Why the live gate is deferred:** the trust chain (index sig → sha verify → dll sig → atomic install → hot-load) is exercised end-to-end by `PluginFeedInstallerTests` against a hand-signed fixture — the path the code walks is the same. What only a live feed adds is confirmation that the production signing key `PluginSigningKey.PublicKeySpki` matches what 5c-producer actually signs with, and that the GitHub Releases download URL resolves. Those are producer-side facts, not consumer code paths.

---

## Plugin delivery UX — already-connected users, hot-load, manual button (v0.8.1)

> **STATUS — BUILT + GATE-PASSED; needs live re-smoke on a connected rig.** All three delivery gaps the 2026-06-19 live smoke of v0.8.0 exposed are fixed (Tasks 1–5 on `fix/plugin-0.8.1-delivery`). Gate passed: Core suite 1309/0, NexusValidate 10/10, FULL build 0 errors, STORE build 0 errors. STORE carries no plugin/loader symbols (confirmed). Do NOT tag v0.8.1 — the maintainer cuts it after this re-smoke.
>
> **Background:** v0.8.0 shipped: the connect-time fetch fired + downloaded + verified + installed `nexus.dll`, wrote `installed-plugins.json` — but (a) it only fired on a fresh `ConnectAsync`, so an already-connected user (key persisted) never triggered it; (b) the mid-session hot-load did not light the Nexus surfaces — full restart was needed; (c) the whole path was fail-silent, so the user couldn't tell what happened. A stale hand-dropped `ModManager.Plugin.Nexus.dll` from B1 dev-testing also sat in the plugins dir next to the feed-installed `nexus.dll`.
>
> **What shipped (all FULL-only, compile out of STORE):**
> - **Task 1 — `FetchAsync` returns an outcome** (`refactor(plugins): PluginFeedSource.FetchAsync returns an outcome`): the core fetch now returns `PluginFetchResult` (`NotApplicable`/`UpToDate`/`Installed`/`Failed`) instead of pure fire-and-forget. `MaybeFetchOnConnectAsync` delegates to it; the manual button awaits it and shows the result.
> - **Task 2 — Startup fetch for already-connected users** (`feat(plugins): fetch the Nexus plugin at startup when already connected`): `MainWindow.OnFirstActivated` now fire-and-forgets `FetchAsync(force: false)` after `LoadAsync` when Nexus is already connected — already-connected users get the plugin on first launch after updating without a reconnect.
> - **Task 3 — Hot-load re-identifies** (`fix(plugins): hot-load re-identifies so Nexus surfaces light up without a restart`): the `PluginLoaded` handler in `WirePluginFeed` now dispatches `RedetectActiveAsync()` (the game-load re-detect path: scan + Nexus identify + stats/endorse enrichment) instead of the lighter `ReloadModsAsync`. Hearts fill on hot-load — no restart needed.
> - **Task 4 — Manual button in Settings** (`feat(settings): manual 'install/refresh Nexus plugin' button with visible outcome`): "Install / refresh Nexus plugin" button beneath the "Keep plugins updated" checkbox. Awaits `FetchAsync(force: true)` and writes the outcome to `PluginStatusText`: `Installed` → version string; `UpToDate` → up-to-date + version; `NotApplicable` → "Connect Nexus first."; `Failed` → "Couldn't fetch the plugin: {reason}". Button disables while awaiting.
> - **Task 5 — Load only feed-recorded dlls** (`fix(plugins): load only feed-recorded plugin dlls, ignore stale leftovers`): `PluginHost.LoadAll` now loads only dlls whose base name matches a record in `installed-plugins.json`. A stale hand-dropped `ModManager.Plugin.Nexus.dll` beside the feed-installed `nexus.dll` is skipped (logged at debug) — the stale one can no longer shadow the canonical feed plugin.
>
> **Cleanup note:** if the rig has a stale `ModManager.Plugin.Nexus.dll` + `ModManager.Plugin.Nexus.dll.sig` in the plugins dir from B1 dev-testing, those files are now ignored by the loader. Safe to delete manually, but they won't cause harm.

**Smoke steps (FULL build, Nexus connected with a personal API key, on a modded library):**

- [ ] **(1) Already-connected startup fetch.** On a rig where the Nexus key is already persisted (no reconnect needed), delete `%LOCALAPPDATA%\ModManagerBuilder\plugins\nexus.dll` and `nexus.dll.sig` and `installed-plugins.json` so the plugins dir is clean. Launch the FULL build. EXPECT: within seconds of launch (without opening Settings or reconnecting), `nexus.dll` + `nexus.dll.sig` + `installed-plugins.json` appear in the plugins dir; the Nexus surface (endorse hearts, "Refresh Nexus stats", UPDATE chip) is live — no reconnect, no restart.
- [ ] **(2) Hot-load lights hearts without a restart.** With the FULL build running and a game loaded that has Nexus-identified mods (some with filled hearts from prior sessions), simulate or observe a mid-session plugin install: disconnect Nexus and reconnect (triggers `MaybeFetchOnConnectAsync` → `FetchAsync` → `PluginLoaded`). EXPECT: within a few seconds the rows update — hearts fill (endorsement state loaded), stats refresh — without a restart or manual redetect. If the plugin was already installed, you can also test this by manually calling "Install / refresh Nexus plugin" from Settings.
  - **Re-identify scope (honest limit):** the hot-load handler re-detects, then runs `IdentifyVortexNexusAsync` (Vortex-deployed mods carry the modId in their manifest — no archive needed) + the bulk endorsement sweep. So hearts fill for mods that already carry a Nexus id (identified in a prior session) AND for Vortex-deployed mods. A mod **raw-dropped before the plugin existed**, whose source archive is gone, cannot be md5-re-identified post-extract — for those the honest path is the manual "Fetch metadata" (CF name-search + Vortex/Nexus) or a re-drop. This is an inherent limit of post-extract identify, not a bug. Verify a Vortex-deployed Nexus mod lights up on hot-load; note any raw-dropped-pre-plugin mod that needs the manual backfill.
- [ ] **(3) Manual button — connected.** Settings → the "Install / refresh Nexus plugin" button exists beneath "Keep plugins updated". Click it while connected. EXPECT: button disables + `PluginStatusText` reads "Checking the plugin feed…" → resolves to either "Nexus plugin vX.Y.Z installed." (if a newer version was fetched) or "Nexus plugin is up to date (vX.Y.Z)." (current). Button re-enables after.
- [ ] **(4) Manual button — not connected.** Settings → click "Install / refresh Nexus plugin" with no Nexus key set. EXPECT: status reads "Connect Nexus first." — no crash, no network attempt.
- [ ] **(5) Stale dll is ignored.** If a stale `ModManager.Plugin.Nexus.dll` (from B1 dev-testing) exists alongside the feed-installed `nexus.dll`, launch the FULL build. EXPECT: only `nexus.dll` (the feed-recorded id-named file) loads — the stale one is silently skipped. Confirm by checking `AppDiagnostics` / app-errors.log for a debug-level skip entry (optional), or by verifying the Nexus surface works correctly with no duplicate-plugin symptoms.
- [ ] **(6) STORE stays sealed.** Build/run `-p:Configuration=Store`. EXPECT: no plugin loads; no startup fetch fires; the Settings row for "Install / refresh Nexus plugin" is absent or no-ops (compiled out); no `last-plugin-check.txt`; STORE dll has no `PluginFeedSource`/`PluginHost` symbols. Core fully functional (toggle/intake/save unaffected).

**Why these matter:** the delivery path (startup fetch, hot-load dispatcher, manual button wiring) is App-side FULL-only — the unit tests cover the fetch outcome shape and the plugin installer math, but the actual trigger timing (startup vs. connect-time), the `RedetectActiveAsync` visual round-trip (hearts filling mid-session), and the button's feedback loop only exercise on a real connected rig with a real feed and a real Nexus account.

---

## "Request this game" affordance in AddGameDialog (feat/request-a-game)

> **STATUS — NEEDS LIVE SMOKE.** `GameRequestUrl.Build` is fully unit-tested (Core, pure). The `HyperlinkButton` visibility toggle in `ApplyDetectedEngine` and the `OnRequestGame` handler are App wiring the test project can't reach — verify on the rig.

**Shipped:** When a user adds a game whose engine the launcher can't detect, a "Can't find the engine? Request this game" hyperlink appears below the engine picker. Clicking it builds a prefilled `https://github.com/estevanhernandez-stack-ed/626-game-manifest/issues/new` URL — game name (title + `name` field), Steam App ID (when set), and engine defaulting to "Not sure" (the required dropdown's fallback option) — and opens it via `Windows.System.Launcher.LaunchUriAsync`. The link is hidden when engine detection succeeds. No `#if FULL` gating — both STORE and FULL flavors surface the affordance.

**Smoke steps:**

- [ ] **Undetected engine → link appears.** Add Game → "Or add one manually" → type a game name and paste a folder for a game the launcher can't classify. EXPECT: the "Can't find the engine? Request this game" link is visible below the engine picker (engine stays on the placeholder). Click it → the browser opens `github.com/estevanhernandez-stack-ed/626-game-manifest/issues/new` with the game name pre-filled in the title + name field, the engine dropdown set to "Not sure", and the `game-request` label applied (from the template auto-label). If a Steam App ID was entered, it appears in the `steam-app-id` field.
- [ ] **Detected engine → link hidden.** Add Game → Browse to a folder whose engine the launcher CAN detect (e.g. an Unreal game or an Elden Ring install). EXPECT: the engine picker auto-selects and the "Request this game" link is NOT visible (detection succeeded; no request needed).
- [ ] **Steam Setup path → link appears.** Add Game → "Set up" on an engine-undetected Steam game in the "Set up" list. EXPECT: the manual form pre-fills (name + folder + app id), engine stays on the placeholder, and the "Request this game" link is visible. Clicking it opens the prefilled issue with the Steam App ID in the `steam-app-id` field.
- [ ] **Name required → link is a no-op without a name.** Clear the name field, then click the link. EXPECT: nothing opens (the handler returns early when name is blank).

**Why these matters:** the URL builder is unit-tested (field ids, engine-key map, escaping, `SafeUrl` guard), but the link's show/hide toggle against real engine detection, the `LaunchUriAsync` call, and the prefilled form's correctness in the browser only exercise on a real Windows machine with a real browser.

---

## feat/ban-safe-loaders Task 3 — detected loaders as launch buttons (FULL + STORE)

> **STATUS — BUILT + GATE-PASSED; needs live smoke.** Core suite 1319/0. FULL build 0 errors. STORE build 0 errors. STORE seal OK (no new forbidden symbols).

**What shipped:** `LoaderScan.Detect` (Task 2, already merged) probes the active game's play folder for known launcher exes. The ToolsPanel now renders a **LOADERS** section — collapsed when no loaders are detected, visible with one button per detected loader when they are. Each button is labeled "Launch via {DisplayName}" (e.g. "Launch via Mod Engine 2") and delegates to `MainViewModel.LaunchLoaderAsync`, which runs `Process.Start` against the detected exe and updates StatusText. Read-only launch — no file changes, no snapshot needed. No `#if FULL` anywhere: STORE and FULL both render the section (on STORE, safe loaders are the primary safe path since the EAC offline toggle is absent).

**Smoke steps:**

- [ ] **Loader present — Elden Ring with Mod Engine 2 installed** (i.e. `modengine2_launcher.exe` exists in the game's play folder): open the launcher on Elden Ring. EXPECT: a **LOADERS** section appears in the tools bar with a "Launch via Mod Engine 2" button.
- [ ] **Click the button.** EXPECT: status line reads "Launching Mod Engine 2…"; Mod Engine 2's launcher process starts (game launches via ME2 with its mod config). No crash, no error toast.
- [ ] **Loader present — Elden Ring with Seamless Co-op installed** (`launch_elden_ring_seamlesscoop.exe` or `ersc_launcher.exe` in the play folder): EXPECT: a "Launch via Seamless Co-op" button also appears in the LOADERS section alongside any ME2 button.
- [ ] **Neither loader present.** On any game without a known loader exe in the play folder: EXPECT: the LOADERS section is completely absent from the bar. No empty header visible.
- [ ] **Non-fromsoft game.** Switch to a non-fromsoft game (e.g. Windrose / R.E.P.O.): EXPECT: no LOADERS section (the catalog is scoped by engine — none currently registered for non-fromsoft engines).
- [ ] **STORE build smoke (if available).** Run the STORE build on an Elden Ring folder with ME2 installed: EXPECT identical behavior — LOADERS section present, "Launch via Mod Engine 2" button functional. Confirms no `#if FULL` gate accidentally strips the feature.

**Why these matter:** `LoaderScan.Detect` is pure-Core and unit-tested (Task 2). The XAML binding (`ViewModel.Loaders` → `ItemsRepeater`), the `HasLoaders` visibility gate (`StackPanel.Visibility="{x:Bind ViewModel.HasLoaders}"`), and the `Process.Start` launch flow only exercise on a real WinUI instance with a real game folder containing the launcher exe.

---

## feat/ban-safe-loaders — Task 4: ban-risk gate surfaces safe loaders (2026-06-26)

> **STATUS — BUILT + GATE-PASSED; needs live smoke.** Core suite 1319/0. FULL build 0 errors. STORE build 0 errors. STORE seal OK.

**What shipped:** When the ban-risk gate fires on a high-risk game (e.g. Elden Ring), `GateBanRiskEnableAsync` now resolves the game's ban-safe loaders via `LoaderScan.BanSafeFor` + `LoaderScan.Detect` and passes them to `ConfirmBanRiskEnableAsync`. The dialog now shows a "The safe way to mod this game:" section with one button per safe loader — installed loaders show "Launch {DisplayName}" (Process.Start), uninstalled loaders show "Get {DisplayName}" (opens the download URL in the browser). The "Enable anyway" / "Cancel" / "Don't warn me again" flow is **unchanged** — this only adds guidance. No `#if FULL` anywhere: on STORE, with no EAC offline toggle, the safe-loader list is the primary safe-path surface.

**Smoke steps:**

- [ ] **Ban-risk gate — loader installed.** With Elden Ring registered and `modengine2_launcher.exe` in its play folder: toggle a mod on. EXPECT: the ban-risk dialog appears (if not acked) with the warning text AND a "The safe way to mod this game:" section containing a "Launch Mod Engine 2" button.
- [ ] **Click "Launch Mod Engine 2" from inside the dialog.** EXPECT: Mod Engine 2 launches (game starts via ME2). The dialog stays open — closing it still requires "Enable anyway" or "Cancel".
- [ ] **Ban-risk gate — loader NOT installed.** Same Elden Ring setup but no ME2 exe in the play folder: EXPECT: the dialog shows "Get Mod Engine 2" and "Get Seamless Co-op" buttons (both catalog entries). Clicking either opens the respective download URL in the browser.
- [ ] **Both installed.** ME2 + Seamless Co-op both present: EXPECT two buttons in the loaders panel — "Launch Mod Engine 2" + "Launch Seamless Co-op".
- [ ] **Non-fromsoft game (no safe loaders in catalog).** Toggle a mod on a ban-risk non-fromsoft game: EXPECT: the dialog shows the warning text and the "Enable anyway" / "Cancel" / checkbox as before, with NO "The safe way to mod this game:" section (the section only renders when `safeLoaders.Count > 0`).
- [ ] **STORE build smoke.** Run the STORE build (no EAC toggle visible): trigger the ban-risk gate — EXPECT: safe-loader guidance renders identically. Confirms STORE users see the safe path (their primary option since EAC offline is absent).

**Why these matter:** `BanSafeLoaderOption` building + the `IReadOnlyList<BanSafeLoaderOption>` delegate signature change are in Core/VM — unit-tested indirectly through the existing ban-risk + loader tests. The dialog rendering (safe-loader section, button labels, Process.Start vs URL open) only exercises on a real WinUI instance with a real game context.

---

## feat/loose-root-mods — organize loose root mods (DS2/Decima)

> **STATUS — BUILT + GATE-PASSED; needs live smoke.** Tasks 1-3 (Core: detector, listing + reversible toggle, intake) are unit-tested; Task 4 wired the App surface (LooseRootBacked routing, category sections, loader-disable warning, vanilla step-aside). The row rendering, dialog, and real-root file moves only exercise on the rig against the actual Death Stranding 2 install.

**What shipped:** decima games are loose-root: mods list from the GAME ROOT via `LooseRootListing` (DirectInject catalog + by-nature ASI/addon/proxy detection), toggle through the proven `DirectInject.Disable/Enable` reversible move with `<dataDir>/loose-disabled` as the holding root, group category-then-name (PLUGINS / SHADERS / LOADERS sections), warn before disabling the ASI loader (warn-and-proceed, never a hard block), and participate in Play-vanilla step-aside/restore. No `#if FULL` anywhere.

**Setup:** re-add DS2 (or edit its `games.json` entry to `"engine": "decima"`) — pre-existing registrations keep their old engine/location config, so a stale entry will NOT pick up the loose-root form.

**Smoke steps:**

- [ ] **Categorized listing.** Open DS2. EXPECT: ReShade under SHADERS (catalog hit, kind "graphics"); Zipliner_v1.1 / DollmanMute / DeathStranding2Fix under PLUGINS with their same-stem `.ini` configs grouped into the row (not separate rows); ShaderToggler + DeathStranding2UI addons under SHADERS; dinput8 under LOADERS. Rows name-sorted within each section.
- [ ] **Game files invisible.** EXPECT NOT listed: `OptiScaler.ini`, `Chiral Clarity.ini`, `NaturalDS2.ini`, `SDR+.ini`, `DS2.exe`, `DeathStranding2Core.dll` — standalone INIs and generic DLLs are never claimed.
- [ ] **Toggle off = reversible move.** Toggle a plugin off. EXPECT: its files leave the game root into `<dataDir>\loose-disabled\<slug>\` (with a `__626mod.json` sidecar) and the game stops loading the mod. Nothing deleted.
- [ ] **Toggle on = byte-identical restore.** Toggle it back on. EXPECT: files return to the game root byte-identical (hash a file before/after if in doubt); holding folder cleared.
- [ ] **Loader warning.** Toggle dinput8 (LOADERS) off. EXPECT: "This mod is a loader" dialog — "…disabling it disables every ASI plugin." with Disable anyway / Cancel. Cancel leaves the file in place and the switch returns to on. Disable anyway moves it to holding. Never a hard block.
- [ ] **Drop install.** Drop a new `.asi` (or a zip containing one) onto the window. EXPECT: it installs to the game root through the recognition gate and lists under PLUGINS. A random readme/text drop is refused with "not a recognized loose mod" — nothing placed among game files.
- [ ] **Vanilla step-aside.** Launch dropdown → "Play vanilla (no mods)". EXPECT: every enabled loose mod (loader included) steps aside to `loose-disabled`, the game launches clean, and "Play modded (restore mods)" restores exactly the stepped-aside set afterward.

**Why these matter:** the Core detector/toggle/intake are unit-tested, but the App routing (a decima toggle used to fall through to the scanner world and silently no-op), the section headers, the loader dialog, and the vanilla stash round-trip against a real root only prove out on the rig.

---

## nexus-loose-identify — review-first Nexus identify for loose rows (App)

> **STATUS — BUILT + GATE-PASSED; needs live smoke.** Core suite green (incl. the MergeMeta apply-path pin). FULL build 0 errors. STORE build 0 errors. STORE seal OK. No `#if FULL` — the `IModTextSearch` capability check + `NexusActionsVisibility` gate IS the flavor gate.

**What shipped:** "Identify loose mods on Nexus…" in the game More menu, visible only when Nexus is connected AND the loaded Nexus plugin implements `IModTextSearch` AND the active game has loose-root rows. The command runs `LooseIdentify.Candidates` → `ProposeAsync` (search delegate self-timeouts at ~10s per call so a hung Nexus request can't stall the batch) → a review dialog: one row per proposal ("query → Title · Author · N endorsements" + trimmed summary, checkbox checked by default; unmatched rows greyed "no confident match", no checkbox). "Apply N matches" (live count, disabled at zero) is the ONLY write path — each approved hit merges over the existing metadata entry via `Scanner.MergeMeta` (existing enrichment survives; manual matches lock) and lands in one atomic `WriteManyMeta`, then rows reload with "Identified N of M loose mods."

**Smoke steps:**

- [ ] **Action visible on DS2.** Nexus connected + updated Nexus plugin (with text search) + DS2 active (loose-root rows present): EXPECT "Identify loose mods on Nexus…" in the More menu next to the other Nexus items.
- [ ] **Run it.** EXPECT: proposals for the plugin/shader stems (Zipliner, DollmanMute, ShaderToggler, …) — note a stem like "Zipliner 1" is expected (CleanModName keeps the trailing digit); NO rows for dxgi / version (loader proxies are never proposed).
- [ ] **Approve a subset.** Uncheck one matched row, hit Apply. EXPECT: button text tracked the count; approved rows gain title / author / endorsement hearts after reload; the unchecked row stays unidentified; status reads "Identified N of M loose mods."
- [ ] **Unrelated fields survive.** A row that had prior enrichment (e.g. detected description / installed date in metadata.json) keeps those fields after an approved name match lands — only identity fields change.
- [ ] **Manual match survives a re-run.** "Match to a mod…" one loose row to a URL, run identify again. EXPECT: that row is not proposed (IsManual excluded), and its entry is untouched after any Apply.
- [ ] **Re-run after identifying.** Run the action again after applying. EXPECT: previously identified rows are gone from the proposal list (NexusModId / sourceConfidence set); "No loose mods need identifying" when everything is matched.
- [ ] **Without the updated plugin.** With an older Nexus plugin (no `IModTextSearch`): EXPECT the menu item absent; every other Nexus action still works.
- [ ] **No Nexus domain.** On a loose-root game with no resolvable Nexus domain: EXPECT a clear "This game has no Nexus domain configured…" dialog, no search, nothing written.
- [ ] **Cancel writes nothing.** Open the dialog, then Cancel. EXPECT: metadata.json unchanged (checksum/timestamp if in doubt).

**Why these matter:** the Core pass (candidates / propose / ToMeta / merge) is unit-tested; the capability-gated visibility, the dialog checkbox flow, the self-timeout under a real slow Nexus call, and the merged write against a real DS2 metadata.json only prove out on the rig.

---

## feat/game-library-home Task 4 — own-launch log + launch-time stamping (2026-07-01)

> **STATUS — BUILT + GATE-PASSED; needs live smoke.** Core suite 1341/0. FULL build 0 errors. STORE build 0 errors. STORE seal OK.

**What shipped:** After a successful launch (both the default-target path in `Launch()` and the explicit-target path in `LaunchTargetExplicit()`), the launcher now stamps `GameEntry.LastLaunchedUtc` on the registry and appends a `LaunchLogEntry(GameId, StartedUtc, EndedUtc: null)` to an append-only `%LOCALAPPDATA%\ModManagerBuilder\launch-log.json` (camelCase, via `AtomicJson`). `LauncherService.StampLaunch(gameId)` owns the write; `MainViewModel.StampLaunch()` calls it in its own try/catch so a stamping failure never blocks or surfaces on top of a launch that already happened. `OwnLaunchLastPlayedSource : ILastPlayedSource` reads the stamp + sums logged session durations (`EndedUtc - StartedUtc` where both present) for the future Library home's recency ladder — no UI surface yet, this task is plumbing only. The launch mechanism itself (`LauncherService.Launch`) is untouched.

**Smoke steps:**

- [ ] **Launch stamps the registry.** Note a game's current `games.json` `lastLaunchedUtc` (or its absence), then click Launch (primary button, default target). EXPECT: `games.json` now shows `lastLaunchedUtc` as a recent UTC timestamp for that game.
- [ ] **Launch appends the log.** After the launch above, open `%LOCALAPPDATA%\ModManagerBuilder\launch-log.json`. EXPECT: a new entry `{ "gameId": "<id>", "startedUtc": "<recent UTC>", "endedUtc": null }` is appended (prior entries, if any, are preserved — not overwritten).
- [ ] **Explicit-target launch also stamps.** Use the launch dropdown to run a specific target (e.g. a required launcher or Seamless) rather than the primary button. EXPECT: same stamping behavior — registry + log both updated.
- [ ] **A launch that fails to resolve a target does not stamp.** On a game with no launch target configured (if reproducible) so `Launch()` returns false and "No launch target configured for this game." shows: EXPECT no new `lastLaunchedUtc` and no new log entry (the stamp only fires on a truthy launch).
- [ ] **Stamping never blocks or corrupts on failure.** (Best-effort — hard to force live.) If `launch-log.json` is momentarily locked/unwritable, the launch itself still succeeds and no exception surfaces in `StatusText`; the try/catch in `MainViewModel.StampLaunch()` swallows it.
- [ ] **No visible UI change.** This task ships no UI — confirm the app looks and behaves identically before/after (Library home consumes this data in a later task).

**Why these matter:** `LaunchLogEntry`'s camelCase round-trip is unit-tested in Core; `LaunchLog`, `OwnLaunchLastPlayedSource`, and the two call-site stamps are App-side IO + WinUI VM wiring the test project can't reach — only a real launch on a real Windows machine confirms the registry write, the append-not-overwrite log behavior, and the non-fatal failure path.

---

## feat/game-library-home Task 7 — Library home view + landing navigation (2026-07-01)

> **STATUS — BUILT + GATE-PASSED; needs live smoke.** FULL build 0 errors. STORE build 0 errors. STORE seal OK. FULL build launched clean (no startup crash, overlay mounts).

**What shipped:** A new `LibraryView` (UserControl) is the app's landing surface, mounted as an overlay (`LibraryHost`, rowspan over the content area) in `MainWindow`. It renders a recent cover strip ("JUMP BACK IN", top-6 by recency), a searchable all-games list (mod-state rows with cover/placeholder + source badge + recency + "N mods · M on" + tier / ban-risk / detected-loader chips + a single Play button + Manage), and a collapsed discovery `Expander` ("Installed games not added yet") with one-click + Add. Navigation: the app lands on the Library; Open (recent card or Manage) sets the active game and collapses the overlay onto the existing mod view; a Home button in the title bar returns (reloading the home so recency + counts refresh). The title-bar ComboBox switcher stays as a quick in-context switch inside a game. The home's Play launches the game's **current on-disk state** (modded if mods are on, vanilla if they aren't) — there is no Play-vanilla on the home; the persistent vanilla/modded step-aside toggle lives in the game view, coupled to the active context. Play reuses the exact existing launch path (`LibraryViewModel.Play` → `LauncherService.Launch` + `StampLaunch`); Add reuses `SteamGameImport.Plan` + `MainViewModel.AddGameAsync` (auto-detectable engines) or falls back to the existing + Game dialog. Cover placeholder is a themed initial when no cover art (mirrors `GameOption.Cover` null-degrade). **Active-profile display is deferred (row shows mods count only) — Phase 2:** profiles are named on-demand snapshots with no persisted "active" marker, so there's no read-only lookup that could name a game's active profile without inventing new state.

**Smoke steps:**

- [ ] **Lands on Library home.** Open 626. EXPECT: the app opens on the Library landing view (not straight into a game's mod list), even if a game is active.
- [ ] **Recent strip shows cover cards.** With ≥1 previously-played game. EXPECT: the "JUMP BACK IN" strip shows big cover cards, most-recently-played first (top 6). Cards with no cover art show a themed-initial placeholder.
- [ ] **Row content.** Each all-games row shows: cover/placeholder, name, source badge (Steam) + recency, "N mods · M on", and tier (Curated / Nexus / Unknown) + ban-risk + detected-loader chips as applicable.
- [ ] **Unknown recency never fakes a time.** A game 626 has never seen launched shows "Unknown" in its recency line, not a fabricated timestamp.
- [ ] **Play launches current state + updates recency.** Click Play on a row. EXPECT: the game launches in its current on-disk state (modded if mods are on); there is no "Play vanilla" on the home — the vanilla/modded toggle lives in the game view. Return to Home and reload — that game's recency updates and it moves toward the top of the recent strip.
- [ ] **Manage / recent card opens the game view.** Click Manage (or a recent card). EXPECT: the overlay collapses to that game's mod view, the title-bar switcher selection syncs to it, and the mod list is that game's.
- [ ] **Home returns.** Click the Home button in the title bar from inside a game. EXPECT: the Library overlay reappears with fresh rows.
- [ ] **Search filters.** Type in the "Search games…" box. EXPECT: the all-games list narrows by name (case-insensitive); the recent strip is unaffected (it's "jump back in," not a filtered view).
- [ ] **Discovery lane lists + adds.** Expand "Installed games not added yet". EXPECT: installed-but-unregistered games are listed; clicking + Add registers one (auto-detectable engine) and it leaves the lane / appears in the all-games list on reload. Undetectable-engine games open the full + Game dialog instead.
- [ ] **Empty state.** With no games registered. EXPECT: "Your library is empty" message instead of the strip/list.
- [ ] **STORE build renders identically.** Run the STORE build. EXPECT: the Library home, navigation, and all chips render identically (no FULL-only surface leaks into this view).

**Why these matter:** WinUI views aren't unit-testable (`CorePurityTests` guards Core; the view + navigation live entirely in the App layer). The recency ladder, row builder, and command wiring are covered by Core/VM tests (T2–T6), but the overlay mount, the land-on-Library behavior, the Home ↔ game-view swap, the single-Play launch routing, the discovery + Add flow, and the themed-placeholder rendering only exercise on a real WinUI instance with real game contexts.

**Smoke results (2026-07-01, real rig):** CONFIRMED live — lands on Library home; recent strip renders cover cards recency-first; row content (source badge + recency + `N mods · M on` + Curated/Nexus + BAN RISK + loader chips) correct; **Play launches + stamps** (verified `games.json.lastLaunchedUtc` + `launch-log.json` append, camelCase, append-not-overwrite, two launches recorded); **Home reload surfaces the own-launch recency floor** (played game jumps to the front of the strip, its 626-launch time overriding Steam's). Note the strip refreshes on Home navigation (the reload point) — a game played mid-session surfaces on return, by design.

Still to confirm (low risk): Manage/recent-card opens the game view + switcher sync; search filters; discovery lane lists + adds; empty state; STORE build renders identically.

**Cover-art finding + fix (2026-07-01):** Live smoke exposed that Steam only caches a **32×32 icon** locally for most installed games (only long-installed titles like Elden Ring have `library_600x900.jpg`), and the old `SteamArt.PickCover` fell back to "any jpg" → it upscaled the 32px icon into the 150×200 card = blur. Fixed: `SteamArt` is now **shape-aware** (portrait cards prefer `library_600x900.jpg`; the landscape switcher prefers `header.jpg`) and **never dresses a hashed icon as a cover** (→ themed placeholder instead). Added a `CoverCache` service that fetches the portrait from Steam's **public CDN** (`SteamCdn.PortraitCoverUrl`) once and caches it under `%LOCALAPPDATA%\ModManagerBuilder\covers\{appId}.jpg`, resolved async (placeholder → cover swap on the UI thread). Result on the rig: Elden Ring (local) + Cyberpunk/Windrose/Witchfire (CDN-fetched) show real covers; Death Stranding 2 (CDN 404, brand-new) shows a clean placeholder. Smoke this: covers are sharp portrait art, no upscaled-icon blur; a game whose art the CDN lacks shows a placeholder, never a blur; second launch loads covers from the local cache (no re-fetch).

---

## Nexus OAuth migration — Task 11 capstone (host-owned send, connect UI, consent gate, dark window)

> **STATUS — CODE-VERIFIED, NOT YET LIVE-SMOKED.** FULL + STORE build green, STORE seal green, full Core suite (1420 passed / 0 failed / 2 skipped) incl. `PluginConsent` (3/3), CorePurity 3/3. Everything below needs a real WinUI instance; the OAuth end-to-end path additionally needs a real `client_id` delivered through the signed manifest rail (the app ships in the dark window until Nexus registers us).

**Shipped:** The launcher moved off pasted Nexus API keys to loopback PKCE OAuth. `HostServices` is now the only place a bearer touches an outbound plugin request (`IAuthorizedSend.SendAuthorizedAsync`); `GetCredential` returns null. The Settings "Connect Nexus account" button replaces the key box and hands off to the shell so the browser + first-install consent never nest under the Settings ContentDialog. User-scoped features (endorse, md5 backfill, refresh-stats, loose-identify apply) gate on `NexusUserFeaturesAvailable` (client_id configured **and** connected); the unauthenticated GraphQL search stays open. First-ever plugin install is consent-gated; already-installed updates never re-prompt.

**Smoke steps:**
- [ ] **OAuth connect end-to-end (needs a real client_id).** With a delivered client_id: Settings → Connect Nexus account → the system browser opens the Nexus authorize page → sign in → the app shows "Connected as {name}" and the Nexus surfaces (hearts / Refresh Nexus stats / Identify loose mods) light up. The account line shows Premium/Free correctly (re-fetched from validate.json).
- [ ] **Dark window (client_id blank).** With no client_id delivered: the "Connect Nexus account" button is **disabled** with the sublabel "Secure sign-in is being finalized with Nexus." User-scoped actions are gated (a gated action's status line reads "Secure sign-in is being finalized with Nexus."). The **loose-identify search/propose still works** (unauthenticated GraphQL) — only the *apply* (write) is gated.
- [ ] **First-connect combined consent dialog.** On a machine with **no** Nexus plugin installed yet: completing the OAuth connect shows the "Connect Nexus and install the Nexus add-on?" dialog. Clicking **Connect and install** downloads + hot-loads the signed plugin; the hearts/surfaces light up without a restart.
- [ ] **Decline installs nothing.** At that consent dialog, click **Not now**. EXPECT: no plugin is downloaded or loaded, `installed-plugins.json` stays empty, and the Nexus surfaces stay absent. Re-connecting later re-offers the dialog.
- [ ] **Already-installed update — no re-prompt.** With the Nexus plugin already installed: connecting (or a startup update check) never shows the consent dialog; it silently debounce-checks for a newer plugin. Startup with a plugin already installed does the background update check; startup with **none** installed does **not** auto-fetch (no silent first install at launch).
- [ ] **Legacy-key-discarded notice on upgrade.** Upgrading from a pre-OAuth build that had a stored API key: on first launch the app shows a one-time "Reconnect your Nexus account" notice ("Nexus now uses secure sign-in. Your old API key was removed…"). The old `nexus.json` key file is deleted; the notice does not reappear on the next launch.
- [ ] **401 retry path (best-effort, hard to force).** If a bearer expires mid-session, an authorized plugin call that 401s re-resolves the bearer, clones the request, and retries once — the action succeeds without the user re-connecting. (Exercised indirectly by any endorse/refresh after a long idle.)

**Why these matter:** the OAuth flow, the browser round-trip, the loopback listener, the consent-dialog nesting avoidance (flag-then-hide out of Settings), and the dark-window disable all live in the WinUI App layer — Core/VM tests cover the pure predicate (`PluginConsent`) and the auth gate (`NexusAuthGate`), but the browser + dialog sequencing only exercises on a real instance. The end-to-end connect is additionally blocked on Nexus registering the app (client_id); until then the app is correctly dark.

---

## feat/home-titlebar-refresh-ux — home/title-bar/refresh UX pass (2026-08-02)

> **STATUS — BUILT + GATE-PASSED; needs live smoke.** FULL+STORE 0 errors, seal OK, Core 1429/0. Pure App-side UI over existing commands; no Core/plugin/flavor impact.

- [ ] **(a) Clickable home row.** On the Library home all-games list, click a game ROW (not a button) → opens that game's mod view. The **Manage button is gone**; **Play still launches** the game without opening it. Row shows a hover/pressed affordance.
- [ ] **(b) Title-bar switcher.** In a game's view, the title bar shows a **game dropdown** (not a static label). Open it → all games listed → pick another → switches straight to it (mods reload) with **no Home round-trip**. The **Home button still** returns to the full library. Switcher is hidden on the home screen.
- [ ] **(c) Consolidated refresh.** The toolbar button reads **"↻ Refresh"** (was "↻ Rescan"); one click rescans the mod list AND refreshes Nexus stats when connected (endorsements/downloads/update flags). The old **"Refresh Nexus stats…"** item is **gone** from the game-options More menu. On Store / when disconnected, Refresh just rescans (no misleading "Nexus unavailable" status).

---

## feat/nexus-catalog — in-app Nexus browse dialog (2026-08-02)

> **STATUS — BUILT + GATE-PASSED; needs live smoke.** FULL+STORE 0 errors, seal OK, Core suite green (incl. `ModCatalogContract` + the LegacyPluginAbi test proving the 0.11.0 plugin still loads on the 0.12.0 host). App-side dialog + menu entry over Task 3's `CatalogVisibility` / `SearchCatalogAsync`; no Core change, no new persisted shape, no `#if FULL` (capability-gated on `IModCatalog`).

- [ ] **(a) Browse opens for a domain-backed game.** With the nexus-v0.12.0 plugin loaded + Nexus connected + a game that resolves a Nexus domain: MODS → **Find mods → Browse Nexus (in app)** is present (first flyout item) and opens the dialog titled for the active game. Initial state reads "Search Nexus for {game} mods."
- [ ] **(b) Search returns adult-free results.** Type a query + Enter (or Search). EXPECT: "searching…" then a result list — each row shows name (bold), author, a ♥ endorsement count, and a trimmed summary. **No adult/mature listings appear** (excluded server-side; the dialog does zero client-side filtering). A query with no hits shows "No results for '{query}'."
- [ ] **(c) Get hands off to the browser.** Click **Get** on a row → the mod's Nexus page opens in the system browser (same open-URL path as the "Find mods on Nexus Mods" item). Downloading the file and dropping it into intake works unchanged (intake untouched by this feature).
- [ ] **(d) Item ABSENT when it should be.** Verify the "Browse Nexus (in app)" item is **absent** on: the **Store build**; a game with **no Nexus domain**; when **disconnected** from Nexus; and with the **older 0.11.0 plugin** loaded (no `IModCatalog`). The two browser-search items stay present in all those cases.
- [ ] **(e) Hot-load lights it up.** With no plugin, connect Nexus and let the nexus-v0.12.0 plugin hot-load → the "Browse Nexus (in app)" item appears **without a rescan or game-switch** (WirePluginFeed now re-raises `CatalogAvailable` / `CatalogVisibility`).

**Why these matter:** the dialog, the flyout gating, the browser handoff, and the hot-load notification all live in the WinUI App layer — Core/VM tests cover the search predicate + adult filter (`ModCatalogContract`) and the ABI (`LegacyPluginAbi`), but the ContentDialog wiring and the capability-gated menu visibility only exercise on a real WinUI instance with a loaded plugin.

---

## feat/catalog-phase1-storefront — the Nexus storefront that knows you (2026-08-02)

> **STATUS — BUILT + GATE-PASSED; needs live smoke.** FULL+STORE 0 errors, seal OK, Core suite 1438/0 (incl. `ModCatalogBrowseContract` + the legacy-plugin-ABI test proving the shipped 0.12.1 plugin still loads on the 0.13.0 host). App-side view + host over Task 5's `CatalogBrowseAvailable` / `BrowseCatalogAsync`; no Core change, no new persisted shape, no `#if FULL` (capability-gated on `IModCatalogBrowse`).
>
> **The badges are the unproven bit.** `viewerDownloaded` / `viewerEndorsed` / `viewerUpdateAvailable` were live-verified to return `null` (not an error) when the query is unauthenticated. That they populate **`true` under the OAuth bearer was NOT provable pre-release** — the host attaches the bearer via `IAuthorizedSend` and the endorse flow proves authorized writes work, but the `viewer*`-populate case has never been observed. Treat it as expected-but-unverified until this smoke says otherwise.

- [ ] **(a) Storefront opens populated.** With the nexus-v0.13.0 plugin loaded + Nexus connected + a game that resolves a Nexus domain: MODS → **Find mods → Browse Nexus (in app)** opens a **full-size** storefront (not a dialog), headed "Browse Nexus — {game}", already showing a grid of cards, **most endorsed first**. Cards show thumbnail art, bold name, author, `♥ endorsements` + `⬇ downloads`, and a category / version / updated-date line. The count reads `{loaded} of {total}`.
- [x] **(b) Badges populate under the bearer — VERIFIED on v0.13.0 (2026-08-03).** Confirmed on a signed-in rig: badges appear on the user's own mods, so `viewer*` does populate on the host-authorized request. The claim below stands as the re-test recipe if it ever regresses.
      *(Original wording — THE UNPROVEN CHECK:)* While **connected** to Nexus, find a mod you have already downloaded and/or endorsed on the site. EXPECT: its card carries **Installed** and/or **♥ Endorsed**, and a mod you have with a newer version published carries the standout **Update available** badge. **If no badge EVER appears on any card across several pages and sorts, suspect the `viewer*` fields are not populating on the authorized request** — capture the raw GraphQL response before filing it as a UI bug.
- [ ] **(c) Unknown never reads as "no".** Disconnect from Nexus (or load the older 0.12.x plugin) and browse again. EXPECT: **zero** badges on every card — never a "Not installed" / greyed badge. `null` is unknown, and unknown shows nothing.
- [ ] **(d) Category filter is real.** The category dropdown leads with **All categories** and then lists real MOD categories with counts (`Gameplay (1238)`, `Pals (359)`, `Visuals (239)`…), biggest bucket first. Pick one → the grid narrows, the total drops, and every visible card's category line matches. **Not** collection categories (Total Overhaul / Themed / Vanilla Plus / Essentials) — if you see those, the plugin is reading the wrong source.
- [ ] **(e) Sort views reorder.** Switch through **Most endorsed / Most downloaded / Recently updated / Recently added**. EXPECT: each visibly reorders the grid from the first page, and the count resets to the new total.
- [ ] **(f) Search narrows.** Type a query + Enter (or Search). EXPECT: relevant hits, with an exact-name match near the top rather than buried under popularity. No hits → `No results for '{query}'.` Clearing the box and searching again restores the listing.
- [ ] **(g) No adult listings, anywhere.** Across every sort, every category, and a few searches, **no adult/mature mods appear** and there is **no age gate / adult toggle** in the UI. Exclusion is server-side; the launcher does zero client-side filtering.
- [ ] **(h) Load more appends without duplicates.** Scroll to the bottom → **Load more** is present only while `loaded < total`. Click it → the next page **appends** below the existing cards (the grid does not reset), the count grows, and **no mod appears twice**. Keep clicking to the end → the button disappears when everything is loaded.
- [ ] **(i) Fast filter clicks can't scramble the grid.** Click through sort and category rapidly (5–6 changes in a couple of seconds). EXPECT: the grid always ends up matching the **last** selection, never a mix of two pages, and never an appended stale page. Nothing hangs.
- [ ] **(j) Broken thumbnails degrade, never blank.** A mod with no thumbnail (or a CDN URL that fails) shows a neutral placeholder tile with the mod's initial — the card still renders name / stats / badges / Get, and nothing throws.
- [ ] **(k) Get is still a browser handoff.** Click **Get** on a card → the mod's Nexus page opens in the system browser. **Nothing is downloaded in-app.** Downloading there and dropping the archive into intake works unchanged.
- [ ] **(l) Back / Home leave cleanly.** Click **Back** → the storefront closes onto the game's mod view with the mod list intact. Re-open → it loads fresh (filters reset, first page). Clicking **Home** while the storefront is open returns to the Library, and the storefront is gone. Switching games from the title-bar switcher while it is open also closes it (it is scoped to one game).
- [ ] **(m) Older plugin still works — the fallback.** With the shipped **0.12.x** plugin loaded (no `IModCatalogBrowse`): the "Browse Nexus (in app)" item is **still present**, and clicking it opens the **original simple-list dialog** — not the storefront, and not nothing. Search + Get in that dialog behave exactly as before.
- [ ] **(n) Gating ABSENT where it should be.** Verify **no** Nexus browse entry at all on: the **Store build**; a game with **no Nexus domain**; and with **no plugin** installed. The two browser-search items stay present in all those cases.
- [ ] **(o) Escape doesn't eat the dropdowns.** With the **Sort** or **Category** dropdown **open**, press Escape. EXPECT: the dropdown closes and you stay in the storefront — it must NOT exit to the game view. Then Escape with focus in the search box mid-typing: normal typing and Enter still work, and Escape leaves the storefront only when no popup is open. *(Coin-flip at review time: whether a ComboBox popup routes `PreviewKeyDown` through the UserControl depends on how WinUI parents the flyout — this is the check.)*
- [ ] **(p) Clearing the box mid-search can't mix result sets.** Search something narrow (e.g. `minimap`), then **clear the search box WITHOUT pressing Enter**, then click **Load more**. EXPECT: page 2 continues the **same search** — no unrelated mods graft onto the results, and the total doesn't jump to the unfiltered count. *(This was a real regression found in re-review; appends now reuse the query the visible rows were loaded with.)* Then press Enter on the empty box → the full listing returns from page 1.
- [ ] **(q) Recycled cards keep their own art.** Browse a game where at least one thumbnail fails, scroll well past it, then scroll back. EXPECT: no card with a good thumbnail ever renders as a placeholder, and the failed one stays a placeholder (it must not retry-flicker). *(GridView recycles containers; this is the check that per-card failure state doesn't leak across them.)*
- [ ] **(r) Memory stays sane across pages.** Click **Load more** ~5 times (100+ cards) and watch the app's working set in Task Manager. EXPECT: growth is modest and roughly linear in cards — not hundreds of MB. *(Confirms the thumbnail decode-size hint is actually being honored; it can't be measured headlessly.)*
- [ ] **(s) Badge legibility on a dark theme.** Switch to a dark theme (Obsidian is the tightest pair) and find a card with the **Update available** badge. EXPECT: the badge text is comfortably readable against the accent fill at a glance.

**Why these matter:** the card grid, the filter bar, the paging, the in-flight guard, the thumbnail failure path, the host swap, and the older-plugin fallback all live in the WinUI App layer — Core/VM tests cover the contract (`ModCatalogBrowseContract`) and the ABI (legacy-plugin), and the plugin repo covers the query shape + response mapping, but none of it renders headlessly. And (b) is the one thing the whole feature is for that **no test anywhere can prove** — only a signed-in rig can.

---

## feat/catalog-phase2-detail-actions — in-app mod detail with endorse + track (2026-08-03)

> **STATUS — BUILT + GATE-PASSED; needs live smoke.** FULL+STORE 0 errors, seal OK, Core suite 1480/0 (incl. `ModCatalogDetailContract` + the legacy-plugin-ABI test proving the shipped 0.13.x plugin still loads on the 0.14.0 host). App-side dialog over Task 5's `CatalogDetailAvailable` / `CatalogActionsAvailable` / `GetModDetailAsync` / `SetEndorsedAsync` / `SetTrackedAsync`; no Core change, no new persisted shape, no `#if FULL` (capability-gated on `IModCatalogDetail` / `IModCatalogActions`).
>
> **Endorse and Track write to your REAL Nexus account.** Nothing on this surface fires a mutation except a click on those two toggles — not opening the dialog, not loading, not retrying. (b) and (c) below are the only checks in this file that change state on nexusmods.com, and both must be confirmed **on the website**, not just in the launcher.

- [x] **(a) Detail opens with real content. — VERIFIED on v0.14.0 (2026-08-03).** With the nexus-v0.14.0 plugin loaded + Nexus connected: open the storefront and **click a card** (anywhere but the Get button). EXPECT: a dialog with large hero art, the mod name, `by {author}` (plus `uploaded by {uploader}` when they differ), a category / version / updated-date line, `♥ endorsements` + `⬇ downloads`, and the description. The **description is readable prose — no `[b]`, `[list]`, `[*]`, `<br />`, or `&amp;` anywhere in it.** If you see raw markup, the converter is being bypassed.
- [x] **(b) Endorse persists on the website. — VERIFIED on v0.14.0 (2026-08-03): an in-app endorsement landed on nexusmods.com.** On a mod you have NOT endorsed, click **♥ Endorse**. EXPECT: the button flips to **♥ Endorsed** immediately and stays flipped, with no error line under it. **Now open that mod on nexusmods.com in a browser and confirm it reads as endorsed there.** Click again to un-endorse and confirm the site drops it too. (Nexus requires you to have downloaded a mod before you can endorse it — a mod you have never downloaded is expected to fail, which is check (d).)
- [x] **(c) Track persists on the website. — VERIFIED on v0.14.0 (2026-08-03).** Click **Track**. EXPECT: it flips to **Tracked**. **Confirm the mod appears in your Nexus tracking centre on the website.** Click again to untrack and confirm it leaves the list.
- [x] **(d) A failed action reverts the button. — VERIFIED on v0.14.0 (2026-08-03): endorsing a never-downloaded mod flipped back as designed.** Force a failure — the easiest is (b) on a mod you have never downloaded, or pull the network before clicking. EXPECT: the button flips optimistically, then **flips back** to its previous state, and a short line appears underneath ("Couldn't endorse this on Nexus. Nothing changed."). The launcher does not hang, and re-clicking works once the cause is fixed.
- [ ] **(e) Double-click can't double-fire.** Click **Endorse** and immediately click it again (and again) while the call is in flight. EXPECT: the button is disabled for the duration — the second and third clicks do nothing, and exactly ONE state change lands on the website (no endorse-then-immediately-abstain).
- [ ] **(f) Unknown viewer state shows the un-acted button.** On a mod whose `viewerEndorsed` / `viewerTracked` come back null (older data, or an account edge case), the toggles read **♥ Endorse** / **Track** — never a wrong "already endorsed". Cross-check one mod you know you HAVE endorsed on the site: its dialog should open already reading **♥ Endorsed**.
- [ ] **(g) Requirements list, including an external one.** Find a mod with prerequisites (most script-extender-dependent mods have them). EXPECT: a **Requirements** section listing each one by name with the author's notes underneath. Click an internal one → **that mod's Nexus page opens in the browser**. Find one flagged **Off-site link** (external — live data has returned GitHub links) and click it → **that off-site URL opens**. A requirement with no link and no notes still renders its name and doesn't break the list.
- [ ] **(h) Download is still a browser handoff.** Click **Download on Nexus** → the mod's page opens in the system browser. **Nothing is fetched in-app.** Downloading there and dropping the archive into intake works unchanged.
- [ ] **(i) Broken / missing hero art degrades.** Open a mod with no picture (or one whose CDN URL fails). EXPECT: a neutral placeholder tile with the mod's initial — the rest of the dialog renders normally and nothing throws.
- [ ] **(j) Failed fetch still offers the browser.** Pull the network (or block api.nexusmods.com) and click a card. EXPECT: after the ~10s timeout, "Couldn't load this mod's details from Nexus…" plus an **Open on Nexus** button that still works. No crash, no empty dialog, no spinner forever.
- [ ] **(k) Long description scrolls; text is selectable.** Open a mod with a long description. EXPECT: the dialog body scrolls (it does not grow past the window), and the description text can be selected and copied.
- [ ] **(l) Actions ABSENT where they should be.** Verify the **Endorse / Track** toggles are **absent** (not disabled, not broken) when: **disconnected** from Nexus, and on the **Store** build. Detail itself is gone entirely on Store (no storefront there at all).
- [ ] **(m) Older plugin — no dead click.** With the shipped **0.13.x** plugin loaded (no `IModCatalogDetail`): clicking a card does **nothing at all** — no dialog, no hover/pressed "clickable" affordance on the cards — and the storefront (search, sort, category, paging, badges, Get) behaves exactly as it did in v0.13.0.
- [ ] **(n) Escape / Close leave cleanly.** Press **Escape** or click **Close** on the detail dialog → it closes onto the storefront with the grid, filters, and scroll position intact. Re-clicking the same card re-opens it and re-fetches. Rapid double-click on a card opens exactly **one** dialog.
- [ ] **(o) Theme legibility.** Switch to a dark theme (Obsidian) and re-open a detail. EXPECT: the name, requirement links (accent-colored), and the inline failure message are all comfortably readable; the hero placeholder monogram isn't invisible.

**Why these matter:** the dialog, the optimistic-toggle revert, the in-flight disable, the requirement link resolution, the hero-image failure path, and the card-click gating all live in the WinUI App layer — Core/VM tests cover the contract (`ModCatalogDetailContract`), the description converter (`ModDescriptionText`), and the ABI (legacy-plugin), and the plugin repo covers the query/mutation shapes against stub hosts, but none of it renders headlessly. And (b)/(c) are the payoff of the whole phase — **no test anywhere is allowed to prove them**, because proving them means writing to a real Nexus account. Only a signed-in rig, checked against the website, can.

---

## feat/updates-surface — per-game update badge + the cross-game Updates view (2026-08-03)

> **STATUS — BUILT + GATE-PASSED; needs live smoke.** FULL+STORE 0 errors, seal OK, launcher suite 1490/0. Pure aggregation of data earlier Nexus refreshes already persisted to each game's `metadata.json` (`ModUpdateSummary`) — **no network call, no disk scan, no new update mechanism.** Detection (`Mod.UpdateAvailable`, the per-row UPDATE chip, `RefreshNexusStatsAsync`) is untouched; this phase only gives it reach. Flavor-neutral, so the Store build gets it too.
>
> **The whole point is honesty about "unknown."** A game that has never been refreshed must never render as "0 updates" or as "up to date" — it renders as nothing at all on the Library, and as an explicit "never checked" line in the view. Checks (b), (e), and (f) are that rule.

- [ ] **(a) The badge matches what's inside the game.** Open a game with a Nexus domain, hit **Refresh**, and count the rows carrying an **UPDATE** chip. Go **Home**. EXPECT: that game's library row shows an accent chip reading `N UPDATES` (or `1 UPDATE`) where **N is exactly that count** — not the mod count, not the enabled count. Hover it: "N mods have updates available. Open the game to review them."
- [ ] **(b) A never-refreshed game shows NO badge — not "0".** Find (or add) a game that has never had a Nexus refresh. EXPECT: **no update chip at all** on its library row. An absent chip is the honest "nothing known"; a `0 UPDATES` chip would be a bug, and so would any wording implying it is up to date.
- [ ] **(c) A checked-and-clean game also shows no badge.** A game you just refreshed where every mod is current shows no chip either. That is intended — the Library only ever advertises work that exists. The two "no chip" cases are told apart inside the Updates view, not on the row.
- [ ] **(d) Refresh then return updates the badge.** With a game showing `2 UPDATES`, open it, update one mod (install the newer version through the normal flow), **Refresh**, then go **Home**. EXPECT: the badge now reads `1 UPDATE`. Bring the last one current and the badge disappears entirely on the next return home.
- [ ] **(e) The Updates entry point appears only when something is pending.** On the Library home, the **"N updates"** button sits in the **ALL GAMES** row, left of the search box. EXPECT: it is **present only when the cross-game total is > 0**, and its number equals the **sum of every game's badge**. With nothing pending anywhere (including a brand-new library where nothing has ever been refreshed), the button is **absent** — the home stays clean, and no zero is ever shown.
- [ ] **(f) Both empty states read correctly — this is the one that matters.** Two separate runs:
  - **Never checked anything:** with NO game ever refreshed the entry button is hidden by design, so reach the view on a rig where it is visible and then clear the state — the cleanest route is a scratch `%LOCALAPPDATA%` profile with games added but never refreshed, plus a temporary entry point (or a single refreshed-then-reverted game) to get in. EXPECT: **"No games have been checked yet."** plus a line saying the page reports what earlier refreshes found and that opening a game and hitting **Refresh** is what fills it in. It must **never** say or imply "up to date."
  - **Checked and clean:** refresh a game where everything is current, open the view. EXPECT: **"No updates found."** plus "Every game 626 has checked is on its latest known version." — and if any other game has never been checked, the same panel names how many, so their silence isn't mistaken for a pass.
- [ ] **(g) The view lists the same mods, grouped by game.** With updates pending across two or more games, click **N updates**. EXPECT: a full-size surface titled **Updates**, one block per game (most-pending game first), each block headed by the game name + its `N UPDATES` chip, and one line per mod reading `mod name` then `installed → latest`. **Cross-check one game's block against that game's UPDATE chips — same mods, same versions, no extras, none missing.** A mod with no recorded installed version reads `unknown → 1.4.2`, never a blank.
- [ ] **(h) Open game lands on the right game.** Click **Open game** on the *second* block. EXPECT: the Updates view closes and you land in **that** game's mod view (title bar shows its name), with its UPDATE chips visible on the matching rows. Do it from a third block and confirm it isn't just opening the first/active game.
- [ ] **(i) The unchecked footer tells the truth.** With some games pending and at least one never refreshed, scroll to the bottom of the list. EXPECT: a quiet line — "N games have never been checked, so they aren't listed here. Open one and hit Refresh to find out." With every game checked, that line is **absent**.
- [ ] **(j) It all works with Nexus DISCONNECTED — the proof there is no network dependency.** Disconnect the Nexus account (or pull the network entirely), restart the launcher, and go to the Library. EXPECT: **badges still render**, the **N updates** button still appears with the same total, and the Updates view opens and lists **exactly the same mods and versions** as when connected. Nothing spins, nothing times out, nothing errors — the surface is reading last-known state off disk, and disconnecting must change none of it. *(If any of this goes blank or hangs while offline, something in the surface is talking to the network and must not be.)*
- [ ] **(k) Back / Escape / Home leave cleanly.** **Back** returns to the Library home with its rows intact. **Escape** does the same. Opening a game from the view and then hitting **Home** shows the Library, not a stale Updates overlay. Re-opening the view rebuilds it from the current snapshot.
- [ ] **(l) Nothing here applies an update.** Confirm by inspection: the view has **no** update / install / download button anywhere — only **Open game**. Its job is to point at the game where the existing chips and Refresh already live; it must never grow a second update path.
- [ ] **(m) Theme legibility.** Switch to a dark theme (Obsidian is the tightest pair). EXPECT: the accent `N UPDATES` chips on both the library rows and the view's group headers are comfortably readable, and the `installed → latest` line reads clearly against the panel fill.
- [ ] **(n) Store build has it too.** On the **Store** flavor: the badges, the entry point, and the Updates view all render from whatever metadata that install has. No Nexus storefront, no plugin — but this surface is flavor-neutral and must not be missing or throw.

**Why these matter:** `ModUpdateSummaryTests` proves the reader's rules headlessly — including that "never checked" is `Checked = false` and not a zero — but the rendering of that distinction is the whole feature, and it only exists in the WinUI App layer. (a), (b) and (f) are the honesty rule made visible; (j) is the constraint that the surface is a report, not a request, and it can only be proven by unplugging.

---

## glow/wave-1 — theme-engine-owns-color (vibe-glow F-003/006/007/011/012/036)

**Shipped:** stateful WinUI controls (toggles, variant pills, checkboxes, text-field focus),
dialog primary buttons, hyperlinks, and default text ink now consume the theme accent/tokens
via app-level brush overrides + `DialogTheming` (per-dialog scoped shared brushes — popup
roots don't see app-level plain entries). `danger` re-tuned in 626-labs/obsidian/ember to
clear WCAG 4.5:1 (Core test `ThemesDangerContrastTests` locks it). `ThemeWarning`,
`ThemeInkMuted`, `ThemeInfo` now re-colored by `ThemeService.Apply`.

**Live-smoked 2026-08-03 under Matrix (worst-case palette):** game-view toggles/pills/links/text,
Settings checkboxes + Apply, character-edit Save edit + focus border — all theme-green,
per-pixel verified. Cleared at capture time.

**Remaining smoke (not yet exercised):**
1. Theme switch **while a dialog is open** (Settings → change theme via main window after opening
   another dialog) — dialog brushes should re-color live (same instances).
2. Hover/pressed states on dialog primary buttons + toggles under obsidian — PointerOver brushes
   are wired but only rest states were captured.
3. One code-built dialog (mod readme, chip glossary `?`, ban-risk confirm) under matrix — the
   `DialogTheming.Apply` wiring is scripted across 22 sites; spot-check two.
4. The amber "MAY NEED" loader chip under obsidian (ThemeWarning now re-colors; needs a game
   whose loader is conditional to render it).

---

## glow/wave-2 — hangar-skeleton (vibe-glow F-001/004/010/011/014)

**Shipped:** corner radius 0 everywhere (ControlCornerRadius/OverlayCornerRadius + 47 XAML
+ 10 code literals swept); StencilFontFamily (Bahnschrift SemiBold Condensed) on eyebrows +
view titles; MonoFontFamily (Cascadia Mono, Consolas) on all 27 mono sites; 9px row-action
labels raised to the 10px tag step; type-ramp x:Double resources declared; implicit TextBlock
style → ThemeInk (F-011 second attempt — the brush override was proven inert).

**Smoke needed:**
1. Bahnschrift renders condensed (not Segoe fallback) on eyebrows + UPDATES/BROWSE NEXUS
   titles — check on a machine without Bahnschrift too if possible (fallback path).
2. Implicit TextBlock style under matrix/obsidian: mod names + dialog labels now follow theme
   ink; verify no surface went unreadable (explicit-Foreground sites keep their color).
3. Squared corners inside dialogs + flyouts (ComboBox dropdown, MenuFlyout, ContentDialog
   shell) — OverlayCornerRadius path.
4. Cascadia Mono vs Consolas: chip/tag width shifts slightly — confirm no clipped chips in
   the mod rows and Updates view.
5. Nexus catalog title now "BROWSE NEXUS — <GAME>" caps — confirm no truncation on long names.

---

## glow/wave-3 — ink-completion (vibe-glow F-011/013/047/048; F-001 residue deferred)

**Shipped:** presenter-text system keys (Button/CheckBox/ComboBox/TextControl foreground
families incl. placeholder + header) wired app-level + Apply + DialogTheming; 102
opacity-dimmed TextBlocks banded onto ThemeInkSoft/Dim/Muted; 26 bare DataTemplate
TextBlocks explicitly inked; DesignLawTests locks all shipped laws. ToggleSwitch/CheckBox
template re-work deliberately deferred (own micro-wave).

**Smoke needed:**
1. Under matrix: toolbar button labels (Enable all / Refresh / Profiles), Settings checkbox
   labels, TextBox headers ("Theme name"), Search placeholder — all should now be theme ink.
2. Dimmed metadata (row meta lines, honesty footer) reads in token tints under all themes —
   verify hierarchy still reads (soft > dim > muted).
3. Button pressed-state legibility (pressed = text_secondary) on neutral buttons.
4. Dialog presenter text via DialogTheming (Apply/Close/Cancel labels + field headers in
   Settings/character edit) under obsidian.

---

## glow/wave-4 — felt-qol (vibe-glow F-015/016/017/018/019/024/030)

**Shipped:** mod-list filter box (Core ModSearch predicate, name+author, live); toggle busy
treatment (disabled + dimmed during file move, reentrancy guard); readme affordance only
when a real readme file exists; ErrorRemedy mapper routed through all 29 raw-exception
StatusText sites; Reset flow keeps its name; "Open on Nexus" everywhere; character-edit
em-dash guard.

**Smoke needed:**
1. Filter box: type in a 27-mod loadout — rows narrow live by name and author; clearing
   restores all; section headers behave sanely when their rows filter out.
2. Toggle a mod while watching the row: switch dims + disables during the move, re-enables
   after; hammering the switch mid-flight does nothing (guard).
3. Toggle a mod while the game is running: status line reads the remedy copy ("close the
   game, then try again"), not a raw IOException.
4. Readme buttons: description-only mods no longer show the affordance; real-readme mods
   still open their file.
5. Reset flow: Settings → Reset launcher… → dialog primary now reads "Reset launcher".

---

## glow/wave-5 — heard-not-just-seen (vibe-glow F-021/034/035/040/042/045)

**Shipped:** AutomationProperties.Name on all 9 icon-only buttons (3 destructive) + the
library game card + per-mod names on row toggle/actions ("Enable Faster Ships",
"Uninstall Faster Ships"); LiveSetting=Polite on the status line + 3 dialog status sinks;
MinHeight/MinWidth 24 on the MP badge + glossary "?"; HelpText mirroring tooltips on 16 chip
TextBlocks (Borders have no automation peer); palette swatches carry visible hex captions. New DesignLaw: icon-only buttons must
carry a Name (red→green TDD).

**Smoke needed (Narrator or Accessibility Insights):**
1. Tab through a mod row: toggle announces "Enable/Disable <mod>", uninstall announces
   "Uninstall <mod>" — not 27 identical controls.
2. Toggle a mod: the status-line result is announced without focus moving (LiveSetting).
3. Home/Settings/delete-profile/delete-snapshot buttons announce their names.
4. MP badge + "?" are comfortably clickable (24px targets); row density change acceptable.
5. Chip HelpText retrievable in Narrator scan mode (BAN RISK, MANAGED, UPDATE chips).
6. FIRST status write after app launch is announced (WireLiveRegion uses FromElement — a
   missing peer at first write is the known risk).

---

## glow/wave-6 — reveal-prep (vibe-glow F-028/029/031/032/033/038/039/041)

**Shipped:** tool ContextFlyout (keyboard-reachable Configure…) + tooltip naming the path +
Configure buttons on Settings tool rows (SettingsToolRow carries the owning game dir);
drops refused on the library home ("Open a game first to install mods") and the game-view
drop caption names the target game; reversibility notes before the write in INI editor +
Saves snapshots; "no source loaded" ×5 → Settings-path instruction; "Restore one type";
"Mark as rechecked"; theme-neutral transparency tooltip.

**Smoke needed:**
1. Right-click (and Shift+F10 with keyboard focus) a tool chip → Configure… opens the dialog;
   Settings → Installed tools → Configure… opens for a NON-active game's tool and writes back.
2. Drag a zip over the library home → "Open a game first" caption, drop does nothing; over a
   game view → caption names the game, install proceeds.
3. INI editor + Saves show their snapshot-first notes before any write.

---

## glow/wave-7 — loose-ends (vibe-glow F-001/013/020/027/037/046)

**Shipped:** squared ToggleSwitch (stock WinUI template, 3 radii zeroed — Styles/SquaredControls.xaml);
CheckBox squaring reaches dialogs via ControlCornerRadius in DialogTheming.SharedKeys; 8 code-behind
opacity sites → token brushes + .cs guard arm; emoji/variant-presentation glyphs stripped from
strings (📄🗑⚙⚠▶⬇); empty states carry instructions; safe-clear primary is filled danger;
Themes.ContrastReport (Core) + import readability advisory.

**Smoke needed:**
1. Toggle drag interaction on the squared switch (template swap preserved states — verify drag,
   not just click). Toggle in a DIALOG (safe-clear keep-Nexus switch) is square too.
2. Checkbox in Settings: box renders square now (popup radius scope).
3. Import a deliberately low-contrast theme JSON → warning names the pair + ratio, import still
   succeeds, dialog stays open to read it.
4. Safe-clear: primary reads filled danger red, Enter still triggers Cancel.

---

## glow/wave-8 — conformance-heavies (vibe-glow F-002/005/008/009)

**Shipped:** Bloom service (composition DropShadow, no toolkit dep) consuming the theme's
accent_bloom on the two shell-sanctioned surfaces — Play modded (accent) + ban-risk banner
(danger), restyled live by ThemeService.Apply; row anatomy re-ordered toggle → art → name →
chips → actions → uninstall ("toggle first, art second"); dialog shell ×17 — 3px accent rail +
mono-caps stencil eyebrow via ContentDialog.Title content, title stretch hooked on the Title
content's Loaded in DialogTheming; fill discipline — LOADER/UPDATE/VARIANT/count chips and
secondary CTAs (Browse Nexus / Apply order / Launch options / UpdatesEntry) demoted to 1px
accent outline; Play keeps its accent fill with ThemeBg ink and the code-built anti-cheat
toggle's ink went Black → ThemeBg. The active Loadout segment keeps its pre-existing accent
fill (out of this wave's scope — recorded). Dialog shells carry AutomationProperties.Name
(non-string Title loses the derived UIA name) with rail + eyebrow in the Raw accessibility view.

**Smoke needed:**
1. Bloom: on 626 Labs (or any bloom-bearing theme) Play modded shows a soft accent halo; open a
   ban-risk game → banner glows danger. Switch to a flat theme (bloom alpha 0, e.g. a custom
   import) → no halo anywhere. Switch back → halo returns re-colored, no restart.
2. Ban-risk banner appearing AFTER load (toggle a mod on an anti-cheat game) fades its glow in
   (~160ms) rather than popping.
3. Row: toggle is the first thing in every row; drag the toggle (not just click); name column
   still stretches/ellipsizes on a narrow window; uninstall stays rightmost.
4. Dialogs: open Settings, Saves, Add game, INI editor, safe-clear — each shows full-width
   accent rail + eyebrow + title. Open the SAME dialog twice (rail must stay full-width on
   reopen — the stretch hook re-fires on Loaded).
5. Chips: LOADER/UPDATE/VARIANT chips read as outlines; variant chips on a multi-option mod
   (Faster Ships) still show selected vs unselected distinctly.

---

## feat/forge-reveal — flagship theme + default flip (vibe-glow reveal)

**Shipped:** Forge (gunmetal + amber, bloom 6/0.45) as the 8th builtin and the
new default; App.xaml initial hexes moved to Forge; theme menu lists Forge
first. Theme choice is still not persisted (pre-existing) — every launch
lands on Forge.

**Smoke needed:**
1. Cold start lands on Forge — no navy/cyan flash frame before first paint.
2. THEME dropdown lists Forge first and re-selecting other builtins still
   works, including back to Forge.
3. Amber accent reads right across the shell: toggles, chips, rail, Play
   bloom, Loadout active segment (black-on-amber), warned surfaces (warning
   == accent in Forge — confirm "UPDATE"-class hints still read as hints).
4. Per capture-checklist note: future capture rounds swap `default` for
   Forge as the flagship label.

---

## road-to-zero B2 — theme persistence (F-080)

**Shipped:** themeId persisted to app-settings.json on every pick, restored at
launch; Default (Forge) covers first-run / cleared setting / deleted theme.

**Smoke needed:**
1. Pick a USER-imported theme, restart — it restores. Delete that theme's
   JSON from %APPDATA%\ModManagerBuilder\themes, restart — falls back to
   Forge without error.
2. Derived-from-avatar theme applied via Settings Apply persists too (any
   SelectedTheme change saves).

---

## road-to-zero B3 — filter trio (F-059/060/061)

**Smoke needed:**
1. Type a no-hit query — "No mods match 'x'." centers where the list was;
   clearing restores rows.
2. Type a FileTag key (2RingSlots) — the row matches.
3. Filter on game A, switch to game B — full unfiltered list renders and the
   filter box is empty.

---

## road-to-zero B4 — danger/hover (F-037/072/078)

**Smoke needed:**
1. Settings -> Reset launcher: hover and press the "Reset launcher" primary —
   the danger fill HOLDS through both states (was reverting on hover).
2. Loadout segments: active segment ink reads as the theme bg color on the
   accent fill in every builtin (was hardcoded black); switch themes live.

---

## road-to-zero B5 — theme keys + contrast (F-049/050/052/076)

**Smoke needed:**
1. Trigger a failed reset (or any ResultBar error) — the InfoBar renders
   panel-bg with a danger icon badge, not OS-accent red.
2. Busy ProgressRing spins in the theme accent on every builtin.
3. Apply a stored low-contrast user theme from the THEME menu — status line
   names the failing pair; startup restore stays quiet.

---

## road-to-zero B6 — glow completion (F-077/079)

**Smoke needed:**
1. Toggle a mod ON — the switch gains the accent halo with the 160ms fade;
   OFF removes it. Scroll a long list (recycled rows keep honest glow state).
2. Switch Loadout segments — the glow follows the active segment.
3. Open several code-built confirms (remove game, restore point, glossary) —
   each carries the full-width rail + title; Narrator still announces the
   dialog by name.
4. Flat theme (bloom alpha 0) — no toggle/nav/dialog glow anywhere.

---

## road-to-zero B7 — keyboard + names (F-025/064/065)

**Smoke needed:**
1. Ctrl+F in a game view focuses the filter box; Ctrl+R refreshes; Esc goes
   home ONLY from a game view with no dialog open (dialogs keep their Esc).
2. Arrow-key into the mod list, press Space on a row — it toggles through the
   normal path (busy latch, ban-risk gate on risky games).
3. Narrator: FIRST status message after a cold launch is announced (F-064
   peer-creation fix); Saves "Clone Slot 3 to another type", "Load profile
   X"/"Delete profile X", "Edit UE4SS settings" all read per-item.

---

## road-to-zero B9 — add-game reorder (F-026)

**Smoke needed:**
1. + Game: Quick add from Steam leads with the filter box; AI/batch sit below.
2. Check two games, filter to hide one, Add — BOTH register (status line
   named both while filtered).
3. Filter, uncheck a visible game, clear filter — only the still-checked
   game remains selected.

---

## road-to-zero B10 — motion (F-023)

**Smoke needed:**
1. Windows Settings -> Accessibility -> Animation effects OFF: toggling a mod
   shows the glow instantly (no fade); ON restores the 160ms fade — no
   restart needed.
2. Hovering a mod row shifts its background to the theme's glass color on
   every builtin.

---

## road-to-zero B11 — type-size sweep (F-010)

**Smoke needed:**
1. Read a long session across views — body copy sits at 13 now (was mostly
   12), meta at 11.5; nothing clips or wraps oddly in dialogs (fixed
   widths + bigger body is the risk).
2. Dialog titles read at ViewTitle 21 across the fleet (was 20).

---

## road-to-zero review residue (B5-B8 pass)

**Smoke needed:**
1. Open Browse Nexus overlay: Ctrl+F / Ctrl+R do nothing (no hidden focus
   steal, no invisible rescan); Esc still closes the overlay.
2. Type a filter, press Esc — filter clears, still in the game view; second
   Esc goes home.
3. Close Settings after changing only the avatar — NO "readability heads-up"
   appears (was firing on every Settings close with a custom theme).
4. Enter load-order mode with a toggled-on row — no stray glow where the
   hidden toggle was.
5. Loadout hover: the active segment's glow stays lit while the hover state
   momentarily greys the fill (known cosmetic divergence — stock hover
   repaint; accepted).

---

## road-to-zero B12 — spacing snap (F-022)

**Smoke needed:**
1. Mod rows sit at 7x12 padding — denser vertically, indented 12; a full
   loadout still fits one screen; toggles/chips don't clip.
2. Dialog root rhythm reads at the 12 step (Settings, Saves, safe-clear).

---

## polish — hover flash + glow fit (Este's live catches, post-zero)

**Shipped:** button hover is the glass shift everywhere (stock grey trio read
as a bright flash on gunmetal home rows); pressed steps to the border tone;
button borders stay themed through the transition. The toggle bloom host is
sized to the switch track (40x14, left-aligned) — a tight halo hugging the
switch instead of a box behind the whole cell.

**Smoke needed:**
1. Hover game rows on the home — one soft glass step, no bright flash, no
   third color.
2. ON toggles show a tight amber aura around the track only.
3. Regular buttons across dialogs hover glass (Close/Cancel etc.) — nothing
   flashes light grey anymore.

---

## feat/discovery-sweep — find what's already there

> **STATUS — NEEDS LIVE SMOKE.** Core is fully unit-tested (1589 passing tests: sweep
> boundaries + depth cap, three-tier classification, `ModNameIndex` merge/match/camelCase
> round-trip, `AdoptionProposal.FromMd5/FromIndex/Unidentified`, `Scanner.ArchiveModKeysFor`,
> already-identified exclusion). The VM orchestration (`MainViewModel.DiscoverExistingModsAsync`),
> the seed/grow wiring on game load, and the review dialog are App wiring the test project can't
> reach — verify on a real Windows machine. Nine review rounds on this plan caught three separate
> bugs where the feature *looked* like it worked (ran, showed a status line, closed clean) but
> wrote metadata nowhere — wrong file extensions swept (0 hits), archive candidates keyed by their
> own download filename instead of their contents (dead write key), and the name index having zero
> callers (tier 2 permanently dead). The items below are written to catch that failure class again,
> not just to confirm the happy path animates.

**Shipped:** Read-only sweep of the active game's folder (depth-capped, skips the launcher's own
holding folders + anything Vortex-taken-over) classifying candidates into three kinds — signature
files, engine-shaped files (matched via the game manifest's real `fileExtensions`, not a preset),
and archives. Three evidence tiers, best first: an archive's Nexus md5 (exact, capped at **25**
archive candidates per run so a Downloads-folder-sized game root can't blow the 2500/day Nexus
budget) beats a per-game Nexus name-index hit, which beats "found, unidentified" — still listed
and adoptable, because visible-but-unnamed beats invisible. Mods the launcher already identified
(manual match, a Nexus id, or any prior source confidence) are excluded from proposals, both at
the pre-filter (candidate's best-guess key) and again at write time (the archive's real
content-derived keys, resolved only after approval) — a stale leftover archive can't overwrite a
correctly-identified row's version. Review-before-adopt dialog: one row per proposal, pre-checked
when identified, primary button reads a live count ("Adopt 3 mods") and disables at zero checked.
Adoption writes **metadata only** through the existing `Scanner.WriteManyMeta` batch path — no
file is moved, renamed, or deleted; the first file move is still the user's first toggle.

The per-game Nexus name index (tier 2, the load-bearing tier for extracted/no-archive mods) now
**seeds automatically**: on every game load, debounced ~24h per game (same stamp mechanism as the
Nexus update poll), and gated on the **same "Check for mod updates automatically" setting**
(Settings) the update poll uses — turn that off and the seed makes zero catalog calls, silently.
It also **grows for free** from every catalog page browsed and every Nexus search run during
normal use (no extra network calls). A fresh install / fresh game therefore identifies nothing by
tier 2 until a seed has actually run — that's expected, not a bug; see item 1 below for how to
tell the difference between "index legitimately empty" and "matching broken."

Sweep trigger: single "Add game" auto-runs the sweep once, silently (says nothing when it finds
nothing). **Batch add-game (multi-select from Steam) does NOT auto-sweep** — N games would
otherwise mean N sequential recursive sweeps + N modal review dialogs stacked under one busy
state with no cancel. The game's More menu → "Find existing mods…" is the sweep entry point for
those, and for any manual re-run; it always reports back, even on nothing-found.

**Smoke needed:**

1. **Index-empty vs matching-broken, disambiguated.** Add a game fresh (or one that's never had
   Nexus connected) and immediately run "Find existing mods" before any seed has had a chance to
   run — or with "Check for mod updates automatically" (Settings) turned OFF. EXPECT: candidates
   still appear (found, not silently dropped), every one reads "not identified," and they're still
   checkable/adoptable. Confirm `<gameDataDir>\nexus-name-index.json` is absent or empty — that's
   what "legitimately empty" looks like. Now turn the setting ON, reconnect Nexus, and switch away
   from and back to the game (or wait past the 24h stamp / delete
   `%LOCALAPPDATA%\ModManagerBuilder\last-nameindex-seed-<gameId>.txt` to force it) — re-run the
   sweep and confirm previously-"not identified" candidates now resolve to real names. If they
   still don't after a confirmed seed (file has entries), that's a real matching bug, not an empty
   index.
2. **Windrose (richest real case — years of hand-installed history): run "Find existing mods."**
   Candidates appear, named where the index (or an md5 hit) knows them. Confirm **no game file**
   (e.g. `eldenring.exe`, or Windrose's own executable) is ever listed as a candidate — the
   classifier must never claim a game file. Confirm the review dialog's primary button reads
   "Adopt N mods" matching the checked count, and toggling a row's checkbox updates that count live
   and flips the button's enabled state at zero.
3. **Adopt everything, then verify the write actually landed — the silent-no-op check.** After
   Apply, confirm on disk that **not one file moved** (same folder listing, same file timestamps,
   as before the sweep — the first toggle is still the first file move). Then confirm the adopted
   mods **actually show up in the mod list** with their new names/metadata after the reload that
   follows adoption (not just a status-line claim) — this is the exact failure class the review
   rounds caught (feature ran, closed clean, wrote metadata nowhere). Also confirm
   `<gameDataDir>\metadata.json` on disk actually changed (new entries / updated fields) for the
   adopted rows.
4. **Cancel the dialog** — nothing is adopted (status line, if any, says "Nothing adopted."),
   `metadata.json` is byte-identical to before, mod list unchanged.
5. **Md5 tier beats name-index tier.** Drop a known mod's ORIGINAL, unmodified Nexus archive into
   the game folder (Nexus-connected) and re-run the sweep — that candidate's row should show
   "Matched exactly by file hash," not a name-index match, even if the index also happens to know
   the name. If you have 25+ archive candidates in one sweep, confirm the run doesn't hang or make
   an excessive burst of calls — everything past the 25th archive candidate should fall through to
   tier 2/3, not block the sweep.
6. **Sign out of Nexus (or use the sealed build) and re-run.** The sweep still finds candidates and
   lists them as "not identified," still checkable/adoptable — the feature must never silently do
   nothing just because Nexus isn't available.
7. **Already-identified mods are protected from downgrade.** Pick a mod that's already correctly
   identified (has a Nexus id or `IsManual`/source confidence in `metadata.json`), then run "Find
   existing mods" again. EXPECT: that mod's file(s) do NOT reappear as a new proposal — the sweep
   excludes anything already identified rather than offering a redundant (and potentially weaker)
   re-match. If you can arrange a stale duplicate archive (an old version of an already-identified
   mod's download sitting loose in the folder) — confirm adopting the sweep's other proposals does
   NOT touch that mod's existing `version`/metadata field.
8. **Single "Add game" auto-sweeps; batch add does not.** Add one new game from Steam → confirm the
   sweep runs automatically once and stays silent if it finds nothing (no dialog, no status-line
   noise beyond "Added \<name\>."). Then add 2+ games at once via Steam multi-select → confirm
   NO sweep runs and NO review dialog appears for any of them automatically; use More → "Find
   existing mods…" on one of the batch-added games afterward to confirm the manual path still
   works identically to the single-add path.

9. **A stale registration sweeps what the scanner shows (A5 — the only crossing of the
   `MainViewModel` → `DiscoverySweep` boundary).** The sweep took its engine extensions from the RAW
   registration while the scanner took them from the manifest-corrected one, so a stale entry made
   the launcher list a game's mods and "Identify my mods" swear none existed. **Setup is deliberate
   — a repaired registration will not reproduce it.** Close the launcher, back up
   `%APPDATA%\ModManagerBuilder\games.json`, then in the `cyberpunk-2077` entry set
   `"fileExtensions": ["pak"]` (the `custom` preset's frozen default; the correct value is
   `["archive"]`). Check the same entry has no `"userSet"` array containing `"fileExtensions"` — if
   it does, drop that one string, or the launcher correctly refuses the manifest and nothing
   reproduces.

   **You also need a probe file, because the obvious assertion cannot fire on this install.** The
   sweep drops every engine-shaped candidate that already has a row (`ExcludeKnownKeys`), and on the
   194-mod install named above those 194 rows ARE the exclusion list — so "the `.archive` files
   appear" would report nothing even with the fix in. The discriminator is a subfolder: the scanner
   lists top-level files only (`Directory.GetFiles`, no recursion), while the sweep walks the tree
   and calls anything under a mod path engine-shaped. So create
   `<gameRoot>\archive\pc\mod\626smoke\A5SweepProbe.archive` — one subfolder, one file, any bytes,
   a name no existing mod shares. It is swept but never a row, so it survives the exclusion.

   Reopen and run More → **Identify my mods…** (older builds: *Find existing mods…*). EXPECT:
   `A5SweepProbe.archive` appears in the review dialog — "not identified" is the expected tier and
   is fine, its PRESENCE is the whole assertion. Before the fix it is absent (the sweep is comparing
   against `["pak"]`, so nothing under that folder is engine-shaped at all) while the mod list
   shows all ~194 mods; that contradiction is the signature. Do not rely on the status line to tell
   you which happened — `IdentifyMyModsAsync` runs five more passes and overwrites it with a
   terminal message, so neither "no unmanaged mods" nor "already in your list" survives to be read.
   Then repeat with `"fileExtensions": [".archive"]` — a leading dot, the way a hand-repair
   plausibly types it — and confirm the probe still appears.

   **Clean up:** delete the `626smoke` folder and restore `"fileExtensions": ["archive"]` (and the
   `userSet` entry if you removed one). If you adopted the probe, remove its row from
   `<gameDataDir>\metadata.json`.

   **Why it matters:** no automated test crosses this boundary. The Core tests prove the resolved
   list is correct, and prove `DiscoverySweep.Classify` classifies correctly when handed it; only
   this step proves the view-model actually hands it over. This is the one site of the three A5
   touched that was broken in the field — the other two were latent.

   **2026-10-02, agent on Nebuchadnezzar: FAIL on the mod-path half; the extension half holds.** Run
   on a throwaway registration, not Cyberpunk: name `Dragon's Dogma: Dark Arisen`, engine `custom`, no
   Steam id, so it joins the `dragon-s-dogma-dark-arisen` manifest entry by id and stays stale as
   added (`fileExtensions: ["pak"]`, mod path `mods`; the manifest says `["arc"]` and `nativePC`).
   Nexus was not connected, so no network calls. Two stale-text corrections first: the custom
   scanner lists a SUBFOLDER of the mod path as a folder row (`626smoke` showed as a mod), so "swept
   but never a row" is not the discriminator it was written as - the sweep keys the probe by its
   filename, so the probe still survives the exclusion; and the review dialog only opens after a
   downloads-folder prompt (`Skip`).
   - `nativePC\626smoke\A5SweepProbe.arc` (under the path the SCANNER uses): **absent** from the
     review; status "Nexus isn't connected...", no dialog.
   - `mods\626smoke\RawPathProbe.arc` (under the RAW stored path): **present**, "not identified".
     So the sweep now takes the corrected extensions (`.arc` is engine-shaped) but still takes its
     mod paths from the raw `ctx.Game.ModLocations` (`MainViewModel.BuildDiscoveryProposalsAsync`,
     the `modPaths` loop), while the scanner reads the manifest-refreshed locations. Same bug class as
     A5, other field: a stale registration still sitting on the preset mod path sweeps a folder the
     launcher never lists from.
   - Leading-dot variant: extensions saved as `.arc` through Check setup (pins them) - RawPathProbe
     still appears.
   Cyberpunk itself would not show this (its stored path is already `archive/pc/mod`), which is why
   the original recipe could not catch it.

   **Fixed 2026-10-02 (B2), not yet re-run live.** The sweep's mod folders now come from
   `DiscoverySweep.ModPathsFor(ctx)` in Core, which reads `ctx.Locations` - the same resolved list the
   scanner lists from - instead of the raw `ctx.Game.ModLocations`. Folders-form locations (one folder
   per mod, like the appended UE4SS folder) are skipped, since no loose file there ever becomes a row.
   `BuildDiscoveryProposalsAsync` calls it, so folders and extensions both come from the resolved
   context. The stale raw folder is deliberately not swept as well: engine-shaped promises a row after
   adoption, and the scanner never reads that folder. Covered by `DiscoverySweepModPathsTests` (the
   A5 fixture shape: a probe under `nativePC` is offered, one under the stale `mods` is not). EXPECT
   on a re-run: `A5SweepProbe.arc` present, `RawPathProbe.arc` absent.

**Why these matter:** every layer below the App wiring is unit-tested, but three separate
review-round bugs on this exact feature were "ran fine, showed a status line, wrote nothing" —
wrong extensions swept, archive candidates keyed to a dead write target, and a name index with no
caller. Items 1, 3, and 7 target that failure class directly; the rest confirm the reversibility
law (no file ever moves on adopt) and the two gates added late (md5 cap, batch-add opt-out) don't
regress under a real Windows session with a real Nexus account.

---

## feat/identify-consolidation — one action instead of six

**Shipped:** The More menu's six identify/metadata actions collapse to `Identify my mods…` plus an
Advanced submenu (`Match against my downloads folder…`, `Refresh details from Nexus`,
`Check CurseForge`). `Re-scan mods & launchers` is now `Re-detect launchers & frameworks`. One run
does sweep -> md5 -> fill-blanks -> name search, behind one review dialog with two sections.

**Smoke needed:**

1. **The menu item is actually there.** Open More on a game with Nexus connected AND on one with
   Nexus signed out. EXPECT: `Identify my mods…` visible in BOTH; every Advanced item visible in
   both. This surface has already shipped a computed-visibility item that built fine and rendered
   permanently collapsed — absence is the regression to look for.
2. **The launcher-redetect rename didn't just change a label.** Open More and confirm the item
   reads `Re-detect launchers & frameworks` (not the old `Re-scan mods & launchers`). Click it.
   EXPECT: it still re-detects launch options and reports what it found — `Re-scan done — N launch
   option(s) found` (plus `, Mod Engine 2 config linked.` when applicable), or `Re-scan done — no
   mod launchers found.` when there's nothing new. Same handler behind a cosmetic rename, but it's
   on the shipped list and nothing above has exercised it yet.
3. **Guards explain rather than hide.** Signed out, click each Advanced item. EXPECT: a status line
   naming the fix ("Connect Nexus first (toolbar -> Nexus).") — and for
   `Match against my downloads folder…`, EXPECT that message with NO file picker appearing first.
   An item that vanishes when signed out teaches the user nothing; "guard, don't hide" means every
   item stays clickable and self-explains.
4. **Both sections render, and the count is the sum.** On Cyberpunk (194 mods, ~98 identified), run
   `Identify my mods…` and choose a downloads folder. EXPECT both `NEW TO YOUR LIST` and
   `NOW IDENTIFIED` populated; the primary button reads `Apply N changes` where N equals the total
   checked across BOTH sections; unchecking in either section decrements it; it disables at zero.
5. **The downloads-folder cap doesn't go silent.** Point the downloads-folder picker at a folder
   holding MORE than 100 archives (a real Downloads folder if it's that cluttered, or a temp folder
   seeded with 100+ archive copies — either is fine, the count is what matters). Run
   `Identify my mods…` with that folder. EXPECT the run completes rather than hanging or stalling;
   EXPECT the status line explicitly names how many of how many it checked (the
   "Matching your downloads folder — N of M…" progress line, and the note that follows it); EXPECT
   that N never exceeds 100 (`DownloadsMd5Cap`). A truncated run that reports nothing reads as a
   complete one — that silent-truncation failure is exactly what this item is hunting for.
6. **A hash match wins at write time — the dialog itself will show the mod twice, and that's
   correct.** Set up a mod that is BOTH installed loose in the game folder AND has its original
   Nexus archive sitting in the downloads folder you point the picker at. Run
   `Identify my mods…` on Cyberpunk with that downloads folder. EXPECT the review dialog to show
   that mod as TWO pre-checked rows — one under `NEW TO YOUR LIST` (the md5 hit) and one under
   `NOW IDENTIFIED` (the independent name-search guess). That double listing is NOT a bug: the two
   passes propose independently on purpose, because filtering the archive out at propose time would
   cost the md5 tier its shot at an exact identification. The real pass bar is what happens after
   Apply — check that mod's entry in `metadata.json`: EXPECT exactly ONE entry, and EXPECT
   `sourceConfidence` reads `md5`, never `nameSearch`. That's the one correctness property the whole
   branch exists to protect (`ApplyDiscoveriesAsync` returns the keys it wrote so
   `LooseIdentify.ExcludeKeys` can filter the weaker pass at write time) — a silent regression here
   means a name guess quietly overwrites an exact file-hash match, and the `sourceConfidence` value
   is the tell, not the row count in the dialog. No unit test can reach this because it's an
   App-layer ordering property that only shows up against
   a live Nexus account.
7. **The busy ring stays honest for the whole run — watch it, because nothing else will.** `IsBusy`
   is `[ObservableProperty]` state on the view model; it is unit-untestable, and it has regressed
   TWICE during this branch's fix rounds, caught only by code review, never by a test. During the
   same full run as item 4, watch the ring continuously from the moment `Identify my mods…` starts
   until the review dialog opens — it must never drop, including across the fill-in-details pass
   (which internally reloads the mod list) and across the whole Nexus name search. After Apply,
   EXPECT the ring goes DOWN and stays down — a ring stuck on is the other failure mode. A human
   watching the ring for the full run is the only guard this behavior has.
8. **An empty section disappears.** Run it again immediately. EXPECT the second run has little or
   nothing to propose, and any section with zero rows hides its header too (no orphan
   `NOW IDENTIFIED` heading over empty space).
9. **Fill-blanks does NOT appear in the dialog.** EXPECT no row anywhere reading like "added a
   description". Descriptions and cover art should simply BE there on the rows afterwards, with the
   count reported only in the status line.
10. **Stop works mid-run and keeps what finished.** Start a run on Cyberpunk, hit Stop during the
    `Searching Nexus — N of M…` phase. EXPECT the run ends, the review dialog still opens with what
    completed (or a status line saying nothing finished), and the mod list is unchanged until Apply.
11. **The status line never lies about what a stopped run did.** Two defects caught in review: a
    stopped run claiming nothing happened when it had already written something, and a stopped run
    claiming everything is already identified when the search that would have found more is the
    thing that just got stopped. Run three separate stops on Cyberpunk — hit Stop during the folder
    sweep, hit Stop during the fill-in-details pass, and hit Stop during the Nexus name search — and
    for each, check the final status line against what actually happened (the mod list /
    `metadata.json`, not just the words). EXPECT it never claims nothing happened when something was
    written, and never claims everything is identified when a still-running search was the thing you
    just cut off.
12. **Nothing moved.** After applying, confirm the game folder listing and file timestamps are
    unchanged. Metadata-only is the law; the first file move is still the user's first toggle.
13. **The Advanced passes still work individually — each with its own concrete tell.**
    - `Match against my downloads folder…`: pick a folder of archives. EXPECT
      `Backfilled N mod(s) from M Nexus archive(s).` when at least one matches; with a folder whose
      archives match nothing installed, EXPECT
      `Scanned M archive(s) — no Nexus matches (must be the ORIGINAL Nexus archives for this
      game).` — never silence, never a crash.
    - `Refresh details from Nexus`: run it on a game where every identified mod already has a
      description + cover art. EXPECT the status line reads
      `Every identified mod already has its details.` and nothing changes. Run it where at least
      one identified mod is missing details — EXPECT those rows gain a description/cover art (no
      dialog, per item 9) and the count is on the status line.
    - `Check CurseForge`: run it. EXPECT `Matched N of M on CurseForge` (plus
      `, +K from Vortex/Nexus.` when Vortex-deployed mods resolved too) on a recognized game, or
      `Couldn't resolve this game on CurseForge.` on one CurseForge doesn't know — either way, a
      status line that says something true, never a silent no-op.

**Why these matter:** every layer below the dialog is unit-tested, but the busy-ring lifecycle,
the guard messaging over a WinUI menu-item visibility binding, the downloads-folder cap's
truncation reporting, the md5-beats-name-search apply ordering, and the honesty of the final status
line under a mid-run Stop are all App-VM behavior the test project can't reach. Item 6 in
particular is the single correctness property this whole branch exists to protect — it is
Nexus-dependent and App-layer, so it can only be proven live. Items 5, 7, and 11 target failure
classes that review has already caught on this exact branch — nothing says a live pass won't be
the one that lets the next one slip through.


## fix/one-long-op-slot — one owner for the busy ring and Stop

**Shipped:** The busy ring, the Stop button, and the cancellation source are a single slot with a
single owner. The DECISION — held, by whom, and what to say when a second operation asks — lives in
`ModManager.Core.LongOperationSlot` and is unit-tested there (claim, refuse-while-held, release,
re-claim, releasing what nobody holds, and the refusal naming the RUNNING operation rather than the
attempted one). What is left to smoke is wiring.

**Smoke needed — wiring only:**

1. **The refusal reaches the screen, and names the right run.** With a long operation in flight,
   trigger the other one. EXPECT a status line naming the operation that is RUNNING — "Identify is
   already running — let it finish, or press Stop." — with the first run undisturbed, its ring still
   up and its Stop button still present.
2. **Identify refuses before it asks anything.** With a long operation in flight, click
   `Identify my mods…`. EXPECT the refusal and NO downloads-folder prompt: the pre-check runs ahead
   of the dialog, so the user is never asked a question that was already going to be ignored.
3. **The slot is released on every exit.** After a run finishes normally, after one is stopped, and
   after one errors, EXPECT the next long operation to start normally. A stranded slot silently
   disables both actions until restart.

**Getting a window to collide with.** Both operations can finish too fast to interrupt.
`Refresh details from Nexus` returns immediately when every identified mod already has its details
("Every identified mod already has its details."), and `Identify my mods…` ends in a modal review
dialog that blocks the menu. On a fully-enriched library there is NO window and both runs correctly
succeed — that is the guard having nothing to refuse, not the guard failing, and it is how this
reads as broken when it is merely idle. Use a game with rows still lacking a description or cover
art, or collide against an identify run with real searching to do (its status line counts
"Searching Nexus — N of M").

---

## PR (feat/registration-repair-ui) — registration repair surfaces (2026-08-09)

**Shipped:** `Check setup…` in the More menu and a conditional banner, both opening one
`GAME // SETUP` dialog that renders `GameShape` read-only with eight editable fields behind an
expander; a move-or-pin confirm for the data dir; `RegistrationRepairService` owning the save order.

**Core tests cover** the banner predicate (and that its cheap overload agrees with the dialog's
shape), the two change lists, the preset-default rule, the declared-versus-derived location split,
the progress callback and its denominator, and every failure path in `DataDirMove.Execute` including
a source file held open. **What they can't cover:** the App layer is headless-untestable, and
`RegistrationRepairService` — which owns the ordering that makes a failed save recoverable — has no
unit test at all. Steps 12 and 13 are the only coverage its failure branches get.

**Smoke steps:**

1. **Elden Ring reads as healthy.** More → `Check setup…`. Expect: "11 mods", "Loaded by Elden Mod
   Loader", "Living in mods", "Set to look in mod (this folder doesn't exist)", and a verdict saying
   the mods load normally and this is drift, not damage. No banner anywhere. *Why it matters:* the
   dialog must not imply a repair on a working install — that is the failure mode the whole
   diagnose-first shape exists to avoid.
2. **The banner appears only when it should.** Temporarily point a test game's mod folder at a
   non-existent path with no mods present; expect the banner. `Dismiss` collapses it for the session.
   Switch away and back; a rescan may re-show it, which is acceptable. *Why it matters:* the banner
   fires on a two-term predicate that now runs on every toggle and game switch; if it fired on drift
   instead, it would flag working games and train the user to dismiss the one case worth reading.
3. **Save is disabled when it should be.** Open the expander and change nothing — Save stays
   disabled. Blank the game folder — Save stays disabled and the blocker text appears in danger
   colour. Restore it — Save enables. *Why it matters:* a blank game folder makes the data-dir path
   resolve against the launcher's own install directory, so an unblocked save would plan a move of
   the user's only copy of their disabled mods into the wrong place.
4. **A rename shows a consequence.** Change only the game name. Expect "update the game name" under
   "Saving will:" and NO pin line. Save, and confirm the title bar and library row update. *Why it
   matters:* `FieldsChanged` excludes `gameName`, so a blank panel here would mean `OtherChanges` is
   not wired.
5. **A real data-dir move.** Change the game folder to an **existing** folder on another drive —
   `RegistrationChange.Plan` blocks a folder that is not there, so create it first (a copy of the game,
   or an empty folder if you are only exercising the move). Expect the move-or-pin confirm naming the
   real file count and source path. Choose "Move it" and watch the status line tick per file.
   Afterwards: the mods still list, and the data dir exists at the new location and not the old.
   *Why it matters:* this moves REAL user files — the only copy of that game's disabled mods, held
   framework proxies, archived takeovers and installed tools. It is the one step in this list where a
   defect costs mods rather than metadata.
6. **Pin moves nothing.** Same again, choosing "Leave it". Expect no progress ticks, the mods still
   listing, and `games.json` carrying an explicit `dataDir` pointing at the original location.
   *Why it matters:* pinning is the escape hatch for a user who does not want gigabytes copied, and
   that explicit `dataDir` is permanent — from then on the launcher stops deriving the path, so a
   LATER game-folder change plans no move at all. The confirm says so; check that it does.
7. **Cancel is inert.** Open the dialog, type into several fields, press Close. Expect no change to
   `games.json` and no change on disk. *Why it matters:* planning READS the filesystem (it sizes the
   move on every pause in typing) and must never write — someone who reads the consequences and backs
   out has to end up exactly where they started.
8. **A game with several mod folders, declared and derived.** Windrose on this machine declares
   `R5\Content\Paks\~mods` and `R5\Content\Paks\LogicMods` in `games.json`; the UE4SS mods folder is
   NOT declared — the scanner appends it because the launcher owns the UE4SS install. So "Set to look
   in" should list three entries with the UE4SS one marked `(added by the launcher, not declared)`,
   while the mod-folder label says it is editing the first of **two**. Read the mod-location count in
   `games.json` first and check the label against that number, not against the row above it. Change
   nothing else, save, and confirm both declared locations survive in `games.json` and all 30 mods
   still list. *Why it matters:* the editor rebuilds the location list from one text box, and an
   earlier revision silently dropped locations 2 and 3 — which would also have permanently pinned the
   mod path and opted the game out of future definition updates. The derived entry is the other half:
   it was rendered as the bare label `ue4ss-mods` in a path slot, attributing a launcher-owned folder
   to the user's registration where there is no field to fix it.
9. **A registration with no declared mod folder.** Confirm the diagnosis reads `None declared.`,
   then rename the game and save. *Why it matters:* the empty case has to save no mod location at
   all — inventing one would pin the field and write a location at the game root.
10. **An engine change that fills in preset defaults.** Change a game's engine and set its mod path
    and extensions to the new preset's own defaults. Confirm the consequences panel says "update the
    …" and NOT "lock in your …". *Why it matters:* a value equal to the preset's default is the preset
    speaking, not the user, and promising to lock it in would be the dialog stating the opposite of
    what happens.
11. **The status line after a save.** Confirm the outcome message is still readable after the list
    reloads. *Why it matters:* the reload writes the status line directly and an earlier revision let
    it overwrite the confirmation of the riskiest operation in the app.
12. **A move that fails.** THE MOST IMPORTANT STEP IN THIS LIST. `RegistrationRepairService` ships no
    unit test by design, so its riskiest branch has no coverage of any kind. Deterministic recipe:
    open a file inside the game's data dir in an editor that holds a lock — Notepad will not; a
    running game or an open archive tool will. (The data dir is the entry's explicit `dataDir` if it
    has one, else `<the folder above the game, or above steamapps>\_626mods\<id>` — see
    `Scanner.DataDirForGame`.) Then change the game folder and choose "Move it". Expect: a message
    saying a file is in use and nothing was moved, `games.json` byte-identical, and the data dir still
    whole at the OLD path. Note the setup dialog has already closed by then — the edits are gone and
    the change has to be retyped, which is expected today.
    *Why it matters:* a file held open is the likeliest real-world failure on this path — the game may
    well be running — and this is what proves the "the move runs first, so a failed move leaves
    nothing written anywhere" claim the whole ordering exists to deliver.
13. **A write that fails after the move succeeds.** NO COVERAGE OF ANY KIND — not a unit test, and not
    practically reproducible by hand either: it needs the registry write to throw in the window
    between a completed data-dir move and the reload, which no user action reaches. Stated here rather
    than left silent. If you can make `games.json` unwritable exactly between those two moments (a
    deny-write ACL applied while the copy is running is the only route anyone has thought of), expect
    the launcher data to be put BACK at the old path with progress ticking, and a message saying
    nothing was changed. If the old copy could not be deleted during the forward move, expect instead
    a message saying the data is still where the game expects it, naming the other copy as the one
    that was verified complete and asking you to compare the two before removing either — NOT an
    orphan warning, and NOT an invitation to delete one of them. The recursive delete removes children
    one at a time, so the surviving old folder may be partial while the target is whole.
14. **Cancel on the move confirm abandons the whole edit.** Change the game name AND the game folder,
    save, then press Cancel on the move-or-pin confirm. Expect no change to `games.json` at all —
    including the rename. The confirm says so; check that it does. *Why it matters:* under a "Move
    this game's launcher data?" title with "Leave it" already on screen, Cancel reads as backing out
    of the move decision alone, and someone who loses their retyped folder path to it will not know
    why.
15. **`Check setup…` refuses while anything else is running.** Start a long operation (an identify
    sweep, a discovery scan) and open the More menu — `Check setup…` should refuse with "Something
    else is still running." rather than open. *Why it matters:* this is deliberate and wider than the
    cancellable-long-op check, because a data-dir move cannot be stopped and leaves the window looking
    idle. Whoever hits it first during an unrelated operation will read it as a bug; it is not.

**Stale expectations, corrected 2026-10-02 against the code after PR #353 (A6):**

- Step 1: "Living in" now reads `mods, the game folder`, and "Set to look in" no longer reads
  `mod (this folder doesn't exist)` - see the step 1 bug below for what it reads instead.
- Step 2: the "banner" is now the game-state strip chip `StateChip.setup-drift` (SETUP, "No mods
  found, and the folder this game is set to look in doesn't exist.", action `Check setup`), dismissed
  with `StateChipDismiss`. Same two-term predicate. A disabled mod held in the data dir counts as a
  mod, so a game with anything turned off never shows it.
- Step 3: "Restore it - Save enables" is wrong. Restoring the stored value leaves nothing to save, so
  Save stays DISABLED; it enables only on a real change. A blank MOD folder now blocks too ("A mod
  folder can't be blank..."). The blocker renders below the fold of the dialog's scroll area, so on a
  normal window you scroll to read why Save is off.
- Step 8: there is no "first of two" label any more. A6 made every location editable: the label reads
  `Mod folder (relative to the game folder) - this game has 2; pick one to edit`, with a
  `SetupModLocationBox` picker listing each declared location. Windrose lists 30 mods.
- Step 12: the setup dialog does not stay open, and the data dir is the `_626mods\<id>` next to the
  game folder for a non-Steam path. A failed move now writes and clears a breadcrumb in
  `%APPDATA%\ModManagerBuilder\pending-moves` (A6).
- Step 14: the confirm states it: "Cancel abandons the whole edit, including the other fields you
  changed."
- Step 15: the long operation can be the data-dir move itself, which is the case the refusal exists
  for.

**Verified 2026-10-02, agent on Nebuchadnezzar** (v0.23.0 Debug build of 1f8bad1, driven by UIA; every
destructive step on throwaway test games under the session scratchpad and `G:\626-repair-smoke`, all
removed afterwards; real games opened read-only; games.json restored byte-identical):

1. FAIL (one line). 11 mods, Loaded by Elden Mod Loader, verdict "This is drift, not damage", no SETUP
   chip, Save disabled - all as promised. But "Set to look in" reads
   `...\ELDEN RING\mods (added by the launcher, not declared)  (this folder doesn't exist)` while
   games.json declares `mod`. **Bug:** `GameShape.DeclaredFor` matches stored paths against the
   MANIFEST-CORRECTED location (`mod` refreshed to `mods`), finds no match, and labels the
   registration's own declared location launcher-derived; the verdict repeats it ("the registration
   does not declare it"), `get_game_shape` reports `declared:false`, and because `Attention` counts
   declared entries only, the SETUP chip can never fire for a refreshed location. Reproduced on a
   second registration (custom engine joined to the `dragon-s-dogma-dark-arisen` manifest entry:
   stored `mods`, scanned `nativePC`, `declared:false`). Also a cosmetic double space before "(this
   folder doesn't exist)".
   **Fixed 2026-10-02 (B1), not yet re-run live.** `Scanner.GameContext` now tags each registration
   location with its stored path and its resolved path, and `GameShape` calls a location declared when
   it came from the registration's list, corrected or not; only a launcher-appended location (the
   UE4SS folder) is derived. The corrected path is what shows, with what the registration stored:
   EXPECT `mods (corrected from mod by the game's definition) (this folder doesn't exist)`, one space
   before each parenthesis. `DeclaredLocation.CorrectedFrom` carries the stored path; the
   missing-folder note adds "The game's definition corrected it from 'mod'." `get_game_shape` now
   reports `declared:true` and `path: "mods"` with no MCP change (it projects `GameShape`; it does not
   project `CorrectedFrom` yet). The SETUP chip does NOT fire for a missing corrected location: its
   path is the definition's, and a definition's folder that is not there means "not started" (Este,
   2026-08-18, ModFolderSeed); a missing path the registration itself chose still raises it. When the
   registration's own pre-correction folder still holds files, a note says "The registration's own
   '<stored>' folder holds N files the launcher no longer reads." `get_game_shape` also returns
   `correctedFrom`. Covered by `GameShapeCorrectedPathTests` and `GameShapeToolTests`; the
   `repair-elden-ring-reads-healthy` case asserts the line is either the stored path or names it as
   `(corrected from <stored> by the game's definition)`.
2. PASS. Test game with its folder present and 0 mods: no chip. Mod folder set to a missing path and
   saved: `StateChip.setup-drift` appears; Dismiss removes it; switching away and back re-shows it.
3. PASS (current behaviour, see above). Off with no change; off + "A game folder is required..." for
   a blank folder; off + "A mod folder can't be blank..." for a blank mod folder; off when restored;
   on for a grouping change. games.json unchanged.
4. PASS. Only "update the game name", no lock-in line; saved; game picker and library row show the
   new name; `userSet` stays empty.
5. PASS. Confirm named the real count (5 files) and source path; status ticked "Moving launcher data:
   2 of 5 files."; data dir (with a 3 GB ballast file) now only at `G:\626-repair-smoke\_626mods\<id>`,
   the old one gone, all 3 mods still listed, games.json `gameRoot` on G: with `userSet: gameRoot`.
6. PASS. "Leave it": no progress ticks, data dir untouched, games.json `dataDir` = the original path;
   a later folder change then previews only "update the game folder", no move.
7. PASS. Typed name, folder, extensions and Steam id (a move was planned), Close: games.json hash and
   every test file unchanged.
8. PASS (read-only, not saved per the safety rule). games.json declares 2 locations; the picker
   offers 2; "Set to look in" lists `~mods`, `LogicMods` and the UE4SS folder marked "(added by the
   launcher, not declared)"; Save disabled; hash unchanged after Close.
9. PASS. "None declared." Rename saved with `modLocations` still `[]`, no `userSet`.
10. PASS. frostbite to bepinex with `BepInEx/plugins` and `dll`: "update the file extensions / mod
    folder / engine", no "lock in", plus the engine note; saved `userSet` empty.
11. PASS. "Saved." still on the status line 3 s after the reload.
12. PASS. With a test-data-dir file held open (`FileShare.None`): "One of these files is in use, so
    nothing was moved. Close the game and any tool that has its folder open, then try again.";
    games.json byte-identical; the data dir whole at the old path; no staging left. Minor: an EMPTY
    `_626mods` folder is left on the target drive.
13. NOT EXERCISED. No practical route (the ACL trick was ruled out for this run).
14. PASS. Rename + folder change, Save, Cancel on the confirm: games.json byte-identical, rename
    included; no file touched.
15. PASS. During an 11 GB test move (no Stop), More > Check setup set the status to "Something else
    is still running. Give it a moment, then try again." and no dialog opened.

Harness: steps 1, 3, 7 and 8 are `repair-elden-ring-reads-healthy`, `repair-save-gating`,
`repair-cancel-is-inert` and `repair-windrose-location-count-readonly` in `scripts/smoke-run.ps1`
(run them alone with `-Only`; 3 and 7 register and remove their own fixture game). Step 1's case
now also asserts the "Set to look in" line (no "added by the launcher", no double space, and either
the stored path itself or "(corrected from <stored> by the game's definition)"), so B1 cannot come back
unnoticed. The two fixture cases now register their fixture inside the try, and whenever either is
selected the harness snapshots games.json at run start and writes it back byte-identical in a finally
at the end of the run, printing whether the restore matched.

Minor findings, also fixed 2026-10-02: a failed move now removes the parent folders it created
(the empty `_626mods` on the target drive in step 12), only while they are empty
(`DataDirMoveExecuteTests`); and the Save blocker is pinned below the scroll area, directly above the
buttons, with `AutomationId` `SetupBlockerText`, so a greyed Save always shows its reason (step 3).

---

## PR (fix/library-repaint-after-add) — the Library home repaints after an add (2026-08-16)

**Shipped:** Adding a game from the Library home used to look like nothing happened. The home grid is
`LibraryViewModel`'s; `MainViewModel.AddGameAsync` ends in `MainViewModel.LoadAsync`, which refreshes
the game switcher and the mod list and never touches the library rows. The only thing that repainted
the home was `ShowLibrary()`, and the `+ Game` button never called it. The `+ Game` handler body is
now an awaitable `AddGameViaDialogAsync`; it repaints the home (`LibraryViewModel.Load()`, not
`ShowLibrary()`) after either success exit, and the discovered-game fallback for an undetectable
engine now AWAITS it instead of firing the `async void` click handler and racing ahead.

**No test coverage of any kind.** This is `MainWindow` code-behind — not reachable from the suite, and
there is no seam here worth inventing for it. Nothing was added to Core to stand in for it either: a
green Core test proving something adjacent would close this item while the bug survived. These steps
are the only coverage this fix gets.

**Read this before smoking:** on the Library home the library host COVERS the shell's status bar, so
the `Added <name>.` confirmation is invisible there. Do not look at the status line for the verdict —
watch the game grid itself. That covered status bar is exactly why the original bug read as "no
success and no failure."

**Smoke steps:**

1. **`+ Game`, single game, from the home.** On the Library home, click `+ Game`, fill the single-game
   form for a game not yet registered, and confirm. EXPECT the new game to appear in the grid without
   any navigation, restart, or Home round-trip. *Why it matters:* this is the reported bug — three
   adds on a clean Store box showed nothing, and all three games were there after a restart. It is
   also the only one of the three paths that never had a repaint under any condition.
2. **`+ Game`, batch mode, from the home.** Same button, but approve two or more rows in the batch
   list. EXPECT every approved game in the grid immediately. *Why it matters:* the batch loop is a
   SECOND success exit out of that handler and returns before the single-game path is ever reached —
   fixing only the single-game lane would leave this one dead in exactly the same way.
3. **Installed-games lane, engine NOT detected.** From the "Installed games not added yet" strip on
   the home, add a game whose engine the launcher cannot detect (it hands off to the full `+ Game`
   dialog so you can pick the engine). EXPECT the dialog to open, and the game to appear in the grid
   after you confirm it — not before. *Why it matters:* this lane used to call the click handler
   fire-and-forget, so the caller's repaint ran while the dialog was still open, against a library
   nothing had been added to yet. Cancelling the dialog here should leave the grid untouched.
4. **Installed-games lane, engine detected (regression check).** Add a game from the same strip whose
   engine IS auto-detected — no dialog appears. EXPECT it to move out of the discovery lane and into
   the all-games list. *Why it matters:* this path already worked before the fix and now runs a
   second, redundant `Load()`. It must not double-add, flicker, or drop the discovery lane's other
   rows.
5. **`+ Game` from inside a game's mod view (regression check).** Navigate into a game, add another
   one from there. EXPECT the same behavior as before the fix — the switcher and mod list refresh, you
   stay where you are, and the home is NOT forced open behind you. *Why it matters:* the repaint is
   deliberately gated on the library host being visible, and `Load()` was chosen over `ShowLibrary()`
   precisely so this case cannot navigate the user somewhere they did not ask to go.
6. **Cancel adds nothing.** Click `+ Game` on the home and press Close. EXPECT no grid change and no
   new entry in `games.json`. *Why it matters:* the cancel path returns before the repaint, and a grid
   that repaints on cancel would suggest something was written.


---

## PR (fix/discovery-visible-on-first-run) — the discovery lane shows up on a fresh machine (2026-08-16)

**Shipped:** On a machine with no games registered, the Library home showed an empty state and nothing
else — the "Installed games not added yet" lane was built, its covers resolved, and then hidden. The
view has two mutually exclusive halves: the empty-state panel on `EmptyVisibility` and a content
`ScrollViewer` holding EVERY section on `ContentVisibility`, and both were computed from `IsEmpty`,
which means "no games REGISTERED." The discovery lane lives inside that scroller, so the one feature
whose entire job is sparing a new user from typing paths was collapsed at exactly the moment it was
useful. Both visibilities now gate on having anything to show at all (registered games OR discovered
ones). The empty-state copy used to promise "626 finds installed games below once you add one" — a
sentence that documented the bug — and now describes the only state it can actually appear in.

Two more things had to move or the fix would have been cosmetic. Neither the "JUMP BACK IN" strip nor
the "ALL GAMES" section collapsed when empty, so revealing the scroller alone would have put two live
headers and two empty lists above the thing the user wants; both now gate on having registered games.
And the discovery `Expander` had no `IsExpanded` at all, so it defaults CLOSED — a first-run user
would have had to find and click it. It now opens itself when it is the only section on the page.

**No test coverage of any kind.** `LibraryView` and `LibraryViewModel` are WinUI — not reachable from
the headless suite, and no seam was invented to fake it. Nothing was added to Core to stand in for it
either: a green Core test proving something adjacent would close this item while the bug survived.
These steps are the only coverage this fix gets.

**Smoke steps:**

1. **Games installed, none registered — the reported bug.** On a machine (or a wiped data dir) with an
   empty `games.json` and at least one Steam game installed, open the Library home. EXPECT the
   "Installed games not added yet" lane, already expanded, listing the installed games with covers and
   a working `+ Add` on each — and EXPECT no "JUMP BACK IN" header, no "ALL GAMES" header, no search
   box, and no empty-library message. *Why it matters:* this is the entire bug. It is also the state
   every brand-new install lands in, so it is the first screen most users will ever see.
2. **Add one game from that lane, still on the home.** Click `+ Add` on a discovered row. EXPECT the
   game to move out of the lane and into a now-visible all-games list, with the recent strip and
   search box appearing alongside it. *Why it matters:* this crosses the boundary the fix is built
   around — the page goes from "discoveries only" to "registered games" in one click, and every
   section's visibility has to flip in that single repaint or the home half-renders.
3. **Nothing installed and nothing registered — the true empty state.** On a machine where 626 finds
   no installed games (no Steam, or every installed game already registered and then all of them
   removed), open the home. EXPECT the centered "Your library is empty" panel with the new second
   line pointing at `+ Game`, and no content sections at all. *Why it matters:* this is the only
   state the empty panel can now appear in, and it is the state the old copy described incorrectly.
   Read the sentence and confirm it is true of what is on screen.
4. **Normal library with registered games (regression check).** Open the home on a machine with
   several games registered. EXPECT the recent strip, the all-games list, the search box, and a
   CLOSED discovery expander — exactly as before this change. *Why it matters:* the expander's
   open/closed state is now bound rather than fixed, and the established home must not start opening
   a lane the user has been collapsing past for releases.
5. **Search that matches nothing (regression check).** With games registered, type a term matching no
   game into the search box. EXPECT the box to stay on screen with an empty list under it. *Why it
   matters:* the all-games section is deliberately gated on the FULL row set, not the filtered one.
   Gating on the filtered rows would take the search box away the moment a search matched nothing,
   leaving no way to undo the search — a worse bug than the one being fixed.

## A22 — installing a mod asks the ban-risk question

Added 2026-08-18. **Not coverable by the suite**: the gate is an App-side dialog wired through a
delegate, and the App layer is headless-untestable. The Core half — `BanRiskRules.ShouldGateEnable`,
the high-only, ack-clears-it policy — already has tests; what needs a human is that intake now
consults it.

Background: every path that turned a mod ON consulted the gate; intake did not, while
`Scanner.ExecuteIntake` copies into the live mod folder. A dropped zip installed enabled on a
high-risk game with no warning.

**Setup.** A high ban-risk game that has NOT been acknowledged. If it has been, clear its ack:
delete `ban-risk-acks.json` from that game's data dir — `<gameRoot>/_626mods/<gameId>/`, not
`%LOCALAPPDATA%`.

**Smoke steps:**

1. **Drop a mod zip on a high-risk, un-acked game.** EXPECT the ban-risk warning before anything is
   installed, with its ban-safe loader list. Cancel it. EXPECT the status line to read "Nothing was
   installed." and the game folder to be untouched — no new files in the mod folder, no new row.
   *Why it matters:* this is the whole entry. Refusing has to happen above the first branch that
   touches disk, so a cancel leaves the folder exactly as it was.
2. **Drop again and press through the warning, WITHOUT ticking the checkbox.** EXPECT the mod to
   install normally — and EXPECT `ban-risk-acks.json` NOT to be written.
   *Why it matters:* proceeding is not acknowledging. The ack is recorded only when the user ticks
   "Don't warn me again for this game" AND proceeds (`proceed && dontWarn.IsChecked == true`). Until
   then every enable stays a fresh decision, which is what the rule means by an EXPLICIT
   acknowledgment. An earlier draft of this entry expected step 3 to be silent after step 2. That was
   wrong, and wrong in the dangerous direction: a gate that HAD granted itself a permanent opt-out
   would have read as a pass.
3. **Drop a third time, still without ticking.** EXPECT the warning AGAIN.
   *Why it matters:* the gate must keep asking until it is told not to.
4. **Drop a fourth time, tick "Don't warn me again for this game", and proceed.** EXPECT the install,
   and EXPECT `ban-risk-acks.json` to appear naming the game. Then drop once more and EXPECT silence.
   *Why it matters:* this is the only path that records the ack, and re-asking after it would train
   the user to click through — worse than not asking.
5. **Drop TEN files at once on a fresh un-acked high-risk game.** EXPECT exactly ONE warning, not
   ten. *Why it matters:* a ten-file drop is one decision. Per-file would be unusable and would
   make the ack meaningless.
6. **Install a framework or a tool on a fresh un-acked high-risk game** (drop a UE4SS / BepInEx
   archive, or install a tool from the Tools panel). EXPECT the same single warning. *Why it
   matters:* a loader going live is the thing anti-cheat actually sees, so it counts as much as a
   mod does. All of these route through the same intake entry point, which is why one gate covers
   them — confirm that holds on the surface, not just in the call graph.
7. **Drop a mod on a game with no ban risk (regression check).** EXPECT no warning at all and a
   normal install. *Why it matters:* the gate is high-risk-only. Any friction on an ordinary game
   is a bug — the flagship gesture must stay one motion.

## A14 part 3 — the adoption dialog offers to install a download

Added 2026-08-18. App-side dialog, so not coverable by the suite. The Core half (what adoption can
reach) has tests; what needs a human is the two-action dialog.

**Setup.** A game with mod archives sitting in its folder that are NOT installed — the Fluffy case:
Monster Hunter Wilds with downloads under `Games/MonsterHunterWilds/Mods/` and no `natives/` folder.

**Smoke steps:**

1. **Run Identify my mods (or add the game) so the review appears.** EXPECT the heading to read
   "Mods you've downloaded", not "Mods already installed", and each row to say *downloaded, not
   installed*. EXPECT "Adopt 0 mods" disabled and an enabled "Install 13 downloads".
   *Why it matters:* the old dialog said the mods were installed and offered to adopt thirteen of
   them, which would have written nothing.
2. **Press Install.** EXPECT the ban-risk warning first (Wilds is high-risk — clear its ack to see
   it), then the normal intake: replacement confirmation if any, then the mods appearing in the list.
   *Why it matters:* the dialog installs nothing itself — it hands the files to the same path a
   drag-and-drop uses, so every guard on that path applies.
3. **Run the identify sweep again.** EXPECT the same archives now offered as adoptable rather than as
   downloads. *Why it matters:* once they are installed there IS something for adoption to attach to,
   so the same sweep gives a different and correct answer.
4. **A mixed sweep (regression check).** On a game with both unnamed installed mods and loose
   downloads, EXPECT the downloads unticked and the installed mods ticked, "Adopt N" counting only the
   installed ones. *Why it matters:* pre-ticking is only safe in the all-downloads case; in a mixed
   sweep a tick means "adopt", and pre-ticking rows adoption cannot write for is the original bug.
5. **A sweep with no downloads at all (regression check).** EXPECT no Install button on the dialog.
   *Why it matters:* an Install button over nothing installable is the same overstatement in a new
   place.

## Duplicate and rename a Palworld world

Needs Palworld installed with at least one hosted world. **Close Palworld first** — the app refuses
both operations while it runs, which is itself worth checking.

1. Open Saves on Palworld. The world rows should lead with the world's REAL name (e.g. `ItjustEst
   Islands`), not `World 1` — read straight out of `LevelMeta.sav`, nothing typed.
2. **Rename** → the flyout states the byte budget before you type. Type past it: the counter turns
   danger and Save disables. Type an accented character: it costs two bytes, not one.
3. Rename to something shorter and Save. Status says Palworld shows it too. Launch Palworld — the new
   name is in the world list.
4. **Duplicate** → the suggested name is pre-trimmed to the budget. Confirm. A second world appears
   with the new name; the original is untouched.
5. Launch Palworld: both worlds listed, distinguishable, and the copy loads.
6. With Palworld RUNNING, try Rename or Duplicate — both refuse with a sentence naming the game.

A joined world (`LocalData.sav` only, no `LevelMeta.sav`) has no name to write: its rename flyout says
so and sets the launcher's own label instead.

**Drive this by AutomationId, never by button text.** `SaveUnitRename.<folder-id>`,
`SaveUnitDuplicate.<folder-id>`, `SaveUnitBackup.<folder-id>`, `SaveUnitRestore.<folder-id>`, plus
`WorldNameBox` / `WorldNameBudget` / `WorldNameSaveButton` and `DuplicateWorldNameBox` /
`DuplicateWorldBudget` / `DuplicateWorldConfirmButton` in the flyouts. The visible noun is *world*
because that is Palworld's word; a game that keeps a folder per save calls it a save, and the day this
panel serves both, a harness pinned to the label goes red for nothing. `SaveUnitRestore.*` is absent
until that unit has at least one snapshot — absence there is correct, not a miss.

## Save transport — bundles, sharing, and the character list

Covers `.626save` export/import, share-a-world, and the characters section. Needs Palworld (a curated
world game), Cyberpunk 2077 (a character game), and Elden Ring (an editable one). **Close each game
before touching its saves** — the app refuses while it runs, which is itself step 6.

**Drive by AutomationId, never by button text.** `SaveBundleExportButton`, `SaveBundleImportButton`,
`SaveBundleImportConfirmButton`, `SaveBundleMissingMods`, `MissingMod.<name>`, and per-unit
`SaveUnitShare.<folder-id>` / `SaveUnitRename.<folder-id>` / `SaveUnitDuplicate.<folder-id>` /
`SaveUnitBackup.<folder-id>` / `SaveUnitRestore.<folder-id>`, plus `CharacterEdit.<file>#<slot>`.

### 1. Export a portable bundle (Palworld)

Saves → **Move to another PC…** → pick a path. The status line should name the file count, the size,
**and the mods**. It must also disclose what the bundle carries about you:

> *"It also carries your Steam account id (steam_autocloud.vdf) … not a file to post publicly."*

Open the `.626save` as a zip: `bundle.json` at the root, everything else under `save/`, **nothing
outside those two**.

### 2. Import, and read before it acts

**Bring a save in…** → pick the bundle. A confirm appears *before anything is touched*, naming the file
count, the size, when it was packed, and that your current save is snapshotted first. Dismiss with Esc
— nothing should be written. Verify the save folder is unchanged.

### 3. The missing-mods report

Import a bundle whose mod list exceeds what is installed. Each missing mod with a recorded Nexus id is
a **link**; one without an id is **named and not linked**. Check a link's target is
`nexusmods.com/<domain>/mods/<id>` — **built by the launcher, never taken from the bundle**, because a
bundle is untrusted input.

### 4. Share a world without your character (Palworld)

A world row shows **Share…** only for a game whose seam is curated. Share one, then open the zip:

- `Level.sav`, `LevelMeta.sav`, `WorldOption.sav` present
- **no `Players/`, no `LocalData.sav`, no `steam_autocloud.vdf` — at any depth**
- `backup/world/<stamp>/Level.sav` present (the world's history is the place, not the person)
- `bundle.json` → `scope: "shareable"`, exclusions all reason `character`

**The depth check is the point.** A first attempt excluded 2 files and shipped 36 copies of the
character out of `backup/`. Grep the whole payload, not just the top level.

### 5. Share is absent where it cannot work

Open Saves on **Cyberpunk 2077** and on any uncurated game. There must be **no Share control at all**
— not a disabled one, not one that explains itself. A character game has no world to share and the
panel does not discuss it.

### 6. Everything that writes refuses while the game runs

With Palworld running: Rename, Duplicate and bundle Import each refuse with a sentence naming the
game, and **write nothing**. Export and Share still work — they only read.

### 7. Characters

**Cyberpunk** — one row per *playthrough*, not per save. 93 saves should read as 2 characters, each
showing life path, level, street cred, the save count, and `(N incomplete)` where saves have no
payload. `MADE WITH MODS` only where the game recorded it. **No Edit button.**

**Elden Ring** — one row per slot, across `.sl2` / `.co2` / `.err`, each with an Edit button. A
Seamless Co-op player's `.sl2` is legitimately empty; the characters live in `.co2`.

*The characters section sits below the fold. Realise the list (`FindAll` on `CharacterList`) before
concluding anything is missing — walking the tree and finding nothing is not evidence.*

## Profile archive — back up everything

Settings → **Back up everything**. Read-only: nothing on the machine is touched, which is the property
to check hardest, because the restore half does not exist yet.

1. **Leave "Include snapshot history" unchecked** and back up. The status line names the game count,
   the file count and the size, and says *"Snapshot history was left out."* On a 12-game profile expect
   a few thousand files and around 4 GB — a minutes-long operation, so watch the status line change per
   game rather than assuming it hung.
2. **Open the archive as a zip.** `profile.json` at the root, everything else under `games/<id>/`, and
   **nothing outside those two**. Each game with saves has `games/<id>/bundle.json` — that is a real
   save bundle, and `SaveBundle.ReadManifest(archive, "games/<id>/")` reads it with no knowledge of the
   archive.
3. **Check what was left out.** `profile.json` → `excluded` should name any sign-in file by path and
   reason `credential`. On a machine with Cyberpunk that is `user.gls`, a CDPR token valid to 2035.
   `notices` should list `steam_autocloud.vdf` per game, reason `steam-account-id` — carried, and
   disclosed in the status line.
4. **No snapshot history.** Nothing under `games/<id>/data/saves/`. Then repeat **with** the checkbox
   ticked and confirm it appears — on a real profile that was 446 MB of a 482 MB launcher-data total.
5. **Mods are files, not folders.** `games/<id>/mods/` holds the files the scanner identified, not the
   game's own content. A Palworld or Death Stranding archive running to tens of GB means a folder got
   copied instead of a file list — that is the 159 GB failure.
6. **Nothing changed.** Hash the save folders and mod folders before and after. This step is the whole
   point of shipping the writer before the restore.

*A game with no saves still contributes its mods and settings — the common case on a fresh machine
where a game is installed and modded but never played.*

---

## Putting a backup back (profile restore, step 3)

Settings → **Look inside a backup…** → tick parts → **Put chosen parts back…**. This is the half that
writes, so it is the half worth being suspicious of.

**Most of this is automated.** `scripts/smoke-profile-restore.ps1` drives the real app through the
whole path — back up, read back, tick, arm, confirm, verify — against a **throwaway game registration
pointing at temp folders**. That indirection is not squeamishness: a restore writes into save and mod
folders, and pointing a smoke test at a real one would put junk in somebody's Palworld saves to prove
a checkbox works. Register the throwaway game first (two mod locations, a mod in each, one save file),
then run the script with `-Fixture` and `-ArchivePath`. 15 assertions; all must pass.

What the automation cannot judge, and a human should look at once:

1. **The parts offered match what the file holds.** A game whose backup carried no settings must show
   no Settings box. A ticked box for something the archive does not have reads as a promise, and the
   run would quietly do nothing.
2. **Games that are not set up here get no boxes at all** — they appear under *Waiting on the game*
   with no controls. There is nowhere to put a game's files until the game itself is registered.
3. **One press arms, the second acts.** The first press must change the button to *Confirm — overwrite
   files for N games* and write nothing. Settings is itself a ContentDialog, so a second dialog cannot
   open over it; the confirm is the button's own second press. Changing any tick disarms it — otherwise
   a confirm could act on a different set than the one it named.
4. **Mods go back to the folder they came from.** On a real profile Windrose spans three locations —
   `mods`, `mods2` and `ue4ss-mods` — and 42 of its 81 mod files are UE4SS Lua mods. If those land in
   the paks folder the game loads none of them and says nothing. Check `games/windrose/mods/` in the
   archive holds all three location folders, and that a restore puts each back under its own.
5. **A location this machine does not have.** Files keep their location name as a folder under the main
   one, and the summary says how many moved. They are neither lost nor landed on a same-named mod.
6. **The snapshot happened.** A `*before-restore*.zip` under the game's `_626mods/<id>/saves/`. Without
   it the restore is a one-way door, which is the one thing this app does not build.
7. **Nothing else moved.** Untick every other game and confirm the file count in the summary matches
   only what you ticked.

*Known and out of scope: two mods with the SAME filename in two different locations of one game are
collapsed by the scanner into a single entry before the archive ever sees them, so only one survives.
That is a scanner limitation, not the archive format's — the launcher cannot tell them apart for
toggling either.*

---

## Holding a game until the game comes back (profile restore, step 4)

The case the whole archive exists for: the backup holds twelve games and the machine has none of them
yet. `scripts/smoke-held-backup.ps1` drives it through the real app in three stages, because the middle
of it is a game leaving the library and coming back somewhere else — which needs the app restarted and
the registry edited between runs.

    -Stage BackUp    back everything up, with a throwaway game registered at path A
    -Stage Hold      the game is GONE from the library; hold its contents out of the backup
    -Stage PutBack   the game is back AT PATH B; the chip offers it, take the offer

15 assertions across the three. Run them in order, editing the registry between stages as the script's
header describes.

**Delete the backup file before the third stage.** Holding copies rather than points, because the
premise is a machine being rebuilt and the archive is on a USB stick about to be unplugged. If the
third stage passes with the source gone, that property holds; if it only passes with the file present,
holding is quietly a pointer and will fail the first time it matters.

What a human should still look at once:

1. **The waiting section offers HOLD, not restore.** A game that is not set up here gets a *Hold for
   later* tick and no restore parts at all — there is nowhere to restore it to.
2. **The chip is INFO, and sits below anything actually wrong.** On the rig the throwaway game showed
   `FRAMEWORK` above `BACKUP`, which is the order Core asserts. Reinstalling a game is exactly when a
   framework goes missing, so the two turn up together often.
3. **It says what is waiting in counts, not size.** "2 mod files and 1 save file", never "1.9 KB" —
   what you get back, not what it costs.
4. **The confirm names what will happen** and the restore snapshots saves first.
5. **The held copy is only let go once something landed.** A refusal — the game was running — must
   leave it exactly where it was, or the press that failed is also the press that threw it away.
6. **The status line survives the reload.** A restore triggers a refresh, and the refresh writes its
   own line; the summary must be what is left on screen, not "2 of 2 enabled".

---

## Restoring into REAL game folders — RUN 2026-08-30, all three green

The run every other restore test deliberately would not do. Everything else points at throwaway
registrations in temp folders, because a restore writes into save and mod folders and proving a
checkbox works is not worth putting junk in somebody's saves. That left the highest-consequence path
in the feature never having touched a real game.

**The design that makes it safe on real folders:** back up NOW, restore THAT backup, and the machine
must come back byte-identical — the bytes being written are the bytes already there. A single file is
perturbed first, so a restore that quietly no-ops cannot pass. `scripts/smoke-real-restore.ps1` drives
it; `scratchpad/guard.py` keeps an independent copy and a sha256 manifest of every folder the tests
can reach — independent on purpose, because a bug in the thing under test must not also be the thing
that undoes it.

97 files protected across five folders. Results:

| Test | Target | Written | Outcome |
|---|---|---|---|
| Settings | `_626mods/witchfire` | 7 files | byte-identical |
| Saves | Witchfire `SaveGames` | 7 files | byte-identical, `auto-before-restore.zip` written first |
| Mods | Windrose × 3 locations | 81 files | byte-identical in all three |

The third is the one that mattered: one file perturbed in **each** of `mods`, `mods2` and
`ue4ss-mods`, and all three came back to their exact original hashes. Under the flat archive format
45 of those 81 files would have landed in the wrong folder, the UE4SS Lua mods among them.

**One hazard the run created, worth knowing for the next one.** The saves test left a legitimate
`auto-before-restore.zip` — the reversibility law doing its job — but it had snapshotted the file that
was deliberately corrupted a moment earlier. Left in place it would sit in the restore-point list and
hand back a broken save. It was removed. **Any run that perturbs a save must delete the snapshot it
causes**, or the safety net becomes the trap.

*Re-run when the restore path changes. The guard's `verify` exits non-zero on ANY delta, including a
legitimate addition, so read the named differences rather than the exit code.*

---

## A data PR reaching a real install — RUN 2026-09-03, three games

The property the whole manifest feed exists for: **a game on an engine the launcher already knows
needs no app release.** Verified end to end by adding three games.

Merged `overrides/{big-ambitions,crime-simulator,how-to-fish}.json`, let CI regenerate and re-sign,
cleared the 24h fetch debounce, and started the installed build. The cached feed went from **151 to
154 games** on its own, carrying each entry's engine and mod path. Nothing about the app changed.

| Game | Quick-picked | Mod folder resolves to |
|---|---|---|
| Crime Simulator | yes | `Crime Simulator/BepInEx/plugins` |
| Big Ambitions | yes | `Big Ambitions/BepInEx/plugins` |
| How to Fish | **no — manual Set up** | `How to Fish/How to Fish/BepInEx/plugins` |

All three were checked to land in a folder that actually holds the game executable *and* its `_Data`
directory, not merely to be non-empty strings.

### The one that did not quick-pick, and why it matters

**How to Fish nests its game root.** Steam installs it to `common/How to Fish/`, and `UnityPlayer.dll`
plus `How to Fish_Data` sit one level further down. `EngineScan.Probe` requires both at the *top*
level:

```csharp
var unity = RootFile("UnityPlayer.dll")
    && subs.Any(s => Path.GetFileName(s).EndsWith("_Data", …));
```

So detection finds nothing, the game falls to manual **Set up**, and the curated manifest entry is
never consulted — the mod path was right and unreachable. Unreal already tolerates exactly this shape:
`UeProjectScan` walks *root plus up to two wrapper levels* and reports a `WrapperDepth`. Unity has the
same problem and none of that tolerance.

The manifest entry follows the Palworld precedent — game root stays the Steam folder and the mod path
carries the wrapper (`Pal/Content/Paks/~mods`, `How to Fish/BepInEx/plugins`) — so it is already
correct for the day detection catches up.

**When re-running this case, use a nested-layout game as well as a flat one.** A flat game passes
whether or not the wrapper case works.

### Also worth knowing for the next entry

**Read a ComboBox selection with `SelectionPattern`, never its `Name`.** `EngineBox` reports its Name
as the literal string `Engine` — the field's label — while genuinely holding `BepInEx (Unity)`. A
harness that asserts on Name concludes the engine was never set and goes red for nothing.

**Big Ambitions is Mono, not IL2CPP**, despite the Nexus install article saying otherwise. No
`GameAssembly.dll`, no `il2cpp_data`, a `MonoBleedingEdge` folder, and a `Managed/` full of real .NET
assemblies. The engine key is `bepinex` either way, but the BepInEx build a user downloads differs.

---

## An override can curate a game without knowing its Steam id

Before phase 1, a curated override was refused unless it carried a Steam app id — `OverridesLoader`
would not load it and `OverridesMerge` would not merge it. Overrides can now key on their slug instead.

**What was run.** `overrides/ea-sports-college-football-27.json` was written with no `steamAppId` —
only an `id`, plus `banRisk: high` and `safeRoute: offline`. The miner resolved it **by slug** onto the
entry Ludusavi had already mined, and applied both fields to a game that had neither.

**The shipped file since gained its real Steam id** (`4032350`). Recording a fact known to be true beats
preserving a demonstration, and the entry now resolves by the stronger key rather than by a slug an
upstream rename could drift. So re-running this case against the shipped file exercises the SteamAppId
path, not the slug path — to exercise slug keying, remove the id from a local copy first.

**What this did NOT prove, and the checklist should not pretend otherwise.** EA SPORTS College Football
27 turns out to be sold on Steam (app id `4032350`), so the mined backbone already had a row for it.
It was chosen as a non-Steam example and it is not one — the owner installs it through the EA app,
which is a different thing from the game being absent from Steam.

**So a genuinely non-Steam game is still unproven.** The next run of this case should use a game with no
Steam listing at all — an Epic or GOG exclusive, or an EA title that never shipped on Steam — and check
that the entry lands with `stores.steamAppId` null rather than merging onto a mined row.

**Verifying the gate at the same time.** Running the miner against the real overrides directory should
FAIL while two files there both claim Steam app id `20920` (the two Witcher 2 overrides). That refusal
is the duplicate-key gate working, not a broken run. To verify an override merges, run against a copy of
the directory with one of those two removed.

---

## Picking a curated game actually gets you its curation

A registered game finds its curated engine, mod path, save layout and ban risk by **id**. That id used
to be `Slugify(whatever display name was in the box)`, and it matched the manifest only when the
curator happened to name the entry the same way. Measured against the real feed, **two of five sampled
entries missed** — including Minecraft, curated specifically to prove non-Steam games work.

1. **The case that used to fail.** Quick-add **The Witcher 2: Assassins of Kings Enhanced Edition** from
   the Steam list (app id `20920`). Its manifest id is `the-witcher-2-assassins-of-kings`, while its
   display name slugifies to `…-enhanced-edition` — so before this change it registered under an id
   matching nothing and arrived with no engine and no mod path. Check `games.json`: the registered id
   must be **`the-witcher-2-assassins-of-kings`**, with engine `custom` and mod path `CookedPC`.

   *Minecraft is the other known mismatch, but it cannot be used for this case yet: it is not in the
   published feed, and having no Steam app id it is reachable by neither the quick-add lane nor the
   popular list. Revisit when the feed carries it and the picker shows installed non-Steam games.*
2. **Typing still works the old way.** Add a game by typing a name with no pick. Its id is still
   derived from the name; nothing looks it up and nothing fails. This path is unchanged on purpose —
   there is nothing better than the name to derive an id from.
3. **A game the manifest has never heard of.** Quick-add any installed Steam game with no manifest
   entry. It registers with a name-derived id and no curation, exactly as before. A null lookup is a
   normal answer, not an error.
4. **A repeat add still switches rather than duplicating.** Add a game already in the library. It must
   switch to the existing one — `Registry.FindRegistered` handles this by game root and Steam app id,
   and it is what stopped `windrose-2` happening. Confirm no second row appears.
5. **A pick must not follow you onto a different game.** Pick a curated game from the popular list,
   then click **Set up** on an unrelated Steam row and add that. The second game must NOT register
   under the first one's id — check `games.json`. This was a real defect during implementation: the
   picked id survived the Set-up handler, so the second game joined the first one's manifest entry and
   `Scanner` fed it the wrong mod path on every scan afterwards. Setting up the *same* game's row after
   applying a profile is legitimate and must still keep that profile's fields.

   An explicit id can still be suffixed by `UniqueId` if a fossil row already holds it and
   `FindRegistered` misses it (different game root, no shared app id) — so the promise in step 1 assumes
   a clean library.

**The fossil to expect on an existing machine.** A game added before this change keeps its old id, so
`marvel-s-spider-man-2-2` on the rig still matches no manifest entry and stays uncurated. Nothing
migrates it — re-adding is the fix, and that is a deliberate non-goal here rather than an oversight.

---

## The picker offers curated games, with yours first

The Add Game quick-pick used to list only entries carrying a legacy `popular-games` tag — 18 of 156.
A newly curated game was invisible in the one surface built for finding curated games.

1. **Open + Game and look at the picker.** It should list every curated game the current manifest
   can represent — not just the ones the old `popular-games` tag carried — with the games installed
   on this machine at the top and the featured ones leading those. On a fresh install, before the
   first feed fetch, that's the embedded snapshot's 11 entries; once the feed lands it's however many
   the feed carries. The point is the cap is gone, not the count.
2. **Minecraft must be in it.** It is curated, has no Steam app id, and was previously impossible for
   this list to represent — the old projection forced a non-null Steam id. Pick it and confirm the
   engine fills in as `minecraft` and the mod path as `mods`. The folder still has to be browsed to
   `%APPDATA%\.minecraft`, because nothing tells the launcher where Minecraft installs.
   It is in the embedded manifest as well as the feed, so this works on a fresh install before the
   first feed fetch — which is the case that would otherwise be impossible to test.
3. **A picked game keeps its curation.** After picking, add it and check `games.json`: the registered
   id must be the manifest id (`minecraft`), not a slug of the display name.
4. **A game we cannot detect is lower, never missing.** Ranking is a hint, not a filter — scroll or
   type and every curated game is still there.

*Known and deliberate: a game sold outside Steam is never ranked as installed, because there is no
install signal to read. It sits with the uninstalled ones and is found by typing.*

**Automated: `scripts/smoke-picker.ps1`.** Run it against a running build; it cancels the dialog and
registers nothing. Run 2026-09-04 on the maintainer's machine, 7 of 7: 116 curated games offered
against the old 18, the list led by Elden Ring, Cyberpunk 2077 and Palworld (his installed three),
Elden Ring's pick filling the real install folder, Minecraft offered with a `mods` path and an empty
Steam id, and the folder cleared on the switch to it.

**Reconciling that count against the cached feed is what found the Skyrim duplicate.** The run said
117 and the merged manifest held 116 games: Skyrim Special Edition was in the picker twice, as the
snapshot's `skyrim-se` and the feed's `the-elder-scrolls-v-skyrim-special-edition`, both on Steam app
489830. Whichever a user clicked decided the id their install carried, and the stale alias never
receives another feed correction. Fixed in `EffectiveManifest.Merge`; re-verified at 116 with one
Skyrim SE row. **A count that nearly matches is worth chasing** — it was one off, and one off was a
whole class of silently-wrong registration.

The first cut of that harness read the picker by walking the rendered tree and **passed while proving
nothing**: virtualization realised 105 of 117 entries and handed back a window starting at list index
38, so "the first option" was the middle of the list. It reported the ranking broken when the ranking
was right. Ask a virtualized list through `ItemContainerPattern` — `Get-ItemsInOrder`, `Get-ItemCount`
and `Find-ItemByName` in `scripts/uia-lib.ps1` exist for this. Two traps sit behind it: an unrealised
container's `Name` is its bound object's `ToString()`, not the `DisplayMemberPath` text (hence
`Get-ItemLabel`), and `Select()` on an item of a CLOSED combo throws a bare "Unrecognized error" —
read the source shut, but open it before selecting.

---

## An update row offers the page to get it from

The updates screen used to make you go find the mod yourself. Each row now hands you the way there,
when there is one.

1. Open the updates screen with at least one pending update. Each row for a mod the launcher matched
   to a Nexus mod shows a **Get update** button in the third column; clicking it opens that mod's page
   on Nexus in your browser.
2. A row the launcher could not match to a Nexus mod shows **no button at all** — not a greyed one.
   This is the deliberate shape: `GetVisibility` collapses the button rather than disabling it, because
   a greyed button invites a hover looking for an explanation ("why can't I click this?") that does not
   exist here — there is no page to send you to, so there is no button.
3. The version text keeps its position in the second column whether or not the third column has a
   button. The button is an addition, not a replacement — check that a row with no Get-update button
   doesn't leave the version text shifted or the row looking lopsided.

---

## The mod folders a removed game left behind

Disabling a mod moves its files into a holding folder under `_626mods/<game-id>/`. Remove the game
from the launcher and that folder is still there, owned by nothing — Settings now surfaces it instead
of leaving it invisible on disk.

1. Settings shows a **Folders left behind** section between Restore points and Reset (its
   `AutomationProperties.AutomationId` is still `SettingsGroup.leftovers` — ids are stable keys and
   don't track copy, so a harness written from the old "Leftover mod folders" heading would miss it),
   listing exactly the folders under `_626mods` roots that no registered game owns. On the maintainer's
   machine as of 2026-09-04 that is seven: `demonologist`, `phasmophobia`, `ready-or-not`, `repo`,
   `captain-of-industry`, `schedule-i`, `marvel-s-spider-man-2-2`.
2. **No registered game ever appears.** Fifteen are registered; none of their folders are listed.
3. Each row names its file count, its size, and what is actually inside — a row must not read as
   "mods" when the folder also holds profiles and settings. Someone deciding whether to delete a
   folder deserves to know a profile lives in there before they click Remove.
4. **Show files** opens the folder and changes nothing.
5. **Save a copy…** writes the whole tree elsewhere and changes nothing on this machine. Verify
   byte-for-byte with an independent hash of both trees.
6. **Remove asks first, on an anchored Flyout, not a modal ContentDialog.** Settings is itself a
   ContentDialog, and WinUI 3 allows only one per XamlRoot, so the confirm can't be a second
   ContentDialog — it's a `Flyout` anchored to the row's Remove button. That changes how dismissal
   behaves: pressing Esc or clicking away both land on **keeping the folder**, the safe direction, not
   on cancelling a modal the way you'd expect from a dialog. Worth calling out during the smoke,
   because a tester expecting a modal will think something's wrong when the app doesn't dim behind it.
   The confirm names the folder and its file count, defaults to keeping it (**Keep it** is first in the
   row and holds focus), and only deletes on an explicit second click.
   **Exercise Remove on a throwaway folder you create for the test, never on one of the real seven** —
   those are the maintainer's own files and what to do with each is his decision, not this smoke
   case's.
7. Three things flagged as headless-untestable during implementation, and the reason this case matters
   most — none of them can be caught by a unit test, only by pointing at the real button:
   - The confirm's **Remove** button must stay danger-coloured through hover and press, not just at
     rest. This is the F-037 failure mode: a style that only wins at rest gets overwritten the moment
     the pointer arrives, because the stock Button template's PointerOver state re-resolves
     `ButtonBackgroundPointerOver` over it. It shipped that way once and review caught it, not tests —
     hover the Remove button in the open flyout and confirm it stays filled danger-red the whole time,
     not just on approach.
   - The row's own outlined **Remove** button — the one in the list, before the confirm even opens —
     must likewise hold its danger colour on hover. Same trap, outlined variant (border and text
     instead of fill). Check **Show a copy…**'s neighbor `ArchiveRestoreButton` (Settings → Restore
     points → Put chosen parts back…) in the same pass, since it now shares the same
     `KeepDangerOutlined` helper — one regression here is likely a regression there too.
   - **Keep it** must be visibly themed (not fall back to plain WinUI chrome — the Flyout pops its own
     tree outside SettingsDialog's merged resources, so this doesn't happen for free) and must hold
     focus when the flyout opens, so pressing Enter keeps the folder rather than removing it.
8. The section can only see folders under `_626mods` roots that your registered games point at — that
   is deliberate, not a gap. A library whose games have all been removed stays invisible here, because
   there's no registered game left to point at the root that would reveal it.

**The real seven are not fixtures.** They're live leftovers on the maintainer's machine from games he
actually removed — not synthetic test data, and not guaranteed to still number seven or carry those
names on the next run. Confirm the section lists whatever is really there; don't hardcode the count or
the names into an automated check, and don't remove any of them as part of running this smoke case.

## Ban risk follows the game, and a new change to a save asks first

Shipped: `BanRiskCatalog.Effective(game)` resolves risk from the Steam id, the manifest id and a compiled
floor for College Football 27 and Madden NFL 27. Save writes that put something new into a save on a
high-risk game ask first (spec `docs/superpowers/specs/2026-09-13-ban-risk-for-games-without-a-steam-id-design.md`).

1. **Steam games unchanged.** Open Monster Hunter Wilds and Elden Ring. `StateChip.ban-risk` is present
   on both, and enabling a mod still shows *Enable mods on {game}?* unless already acknowledged.
2. **A game with no Steam id.** The add dialog has no id field, so pick *Madden NFL 27* from the curated
   game list against an empty throwaway folder, and clear the Steam id box (or confirm it is already
   empty). Confirm the registered id is `madden-nfl-27` — for example through the MCP `list_games`.
   `StateChip.ban-risk` shows, and gates enable. Madden NFL 27 is only in the curated list once the remote game feed has been fetched, so run this online.
3. **The editor asks before the form opens.** Point the Saves dialog at a **copy** of an Elden Ring save
   in a throwaway folder, never the real save directory. Steps 3 to 5 all use this copy. Before you
   start, make sure `ban-risk-save-acks.json` in the data folder does not list `elden-ring`. Take the
   copy's file hash. Press Edit on a character: *Write to a save on ELDEN RING?* appears before the
   editor. Cancel: the status line says *Nothing was written.* and the hash is unchanged.
4. **Bringing a save in asks too.** Still on the copy, with nothing ticked yet, use *Bring a save in…* to
   import a bundle: *Write to a save on ELDEN RING?* appears before anything is replaced. Cancel: the
   status line says *Nothing was written.*, the hash is still the one from step 3, and the Saves dialog
   re-shows.
5. **Every time until ticked.** Press Edit again without ticking: it asks again. Tick *Don't ask again
   for this game's saves* and write: the next edit does not ask, and no other game is affected.
   `ban-risk-save-acks.json` holds `elden-ring` and `ban-risk-acks.json` is unchanged. Then point the
   Saves dialog back at the real save folder, because the choice is persisted, and remove `elden-ring`
   from `ban-risk-save-acks.json` if you want the prompt back.
6. **The drop asks once.** On the throwaway `madden-nfl-27` game from step 2, set its save folder to a
   second throwaway folder holding `user1/RocksDB/1.0/`. Drop two world zips (`<32-hex-guid>/data.json`
   each) at once. The enable prompt appears first (choose *Enable anyway* and leave its box unticked),
   then exactly one save prompt for both zips, not one per zip. Cancel the save prompt: the status line
   names both zips as *not installed, nothing was written*, no Worlds folder appears, and neither zip is
   imported as a regular mod. Drop them again, pass the enable prompt, and choose *Write the save*: both
   install. Drop a third and tick the save prompt's box, then drop a fourth: the fourth shows no save
   prompt (the enable prompt still shows, because its acknowledgment is separate). Remove the game and
   both throwaway folders afterwards.
7. **Fixes never ask.** Reset and Remove on a save mod, restoring a snapshot, restoring a profile
   archive, and Clone to another save type or Replace never show the save prompt on any game.

Why it matters: before this, a game registered under its manifest id with no Steam id read no ban risk
at all, and the character editor wrote changed saves on an anti-cheat game without saying so.

## College Football 27 and Madden NFL 27 from the EA app

Shipped: EA app installs are detected, curated ones are offered in the discovery lane, and adding one
registers it with its manifest id, the EA content id, a data folder under `%LOCALAPPDATA%\626mods`, and
Play set to the EA app's launch link (spec `docs/superpowers/specs/2026-09-14-ea-app-games-slice-one-design.md`).

Needs the `eaContentId` data PR merged in `626-game-manifest` and the feed refreshed first.

1. **Offered.** With both games installed through the EA app, the library home's discovery lane shows
   both. A game already added does not show again.
2. **Added right.** Add each. `list_games` shows ids `ea-sports-college-football-27` and `madden-nfl-27`.
   `get_game_shape` shows no mod locations. The row shows the BAN RISK chip and no SETUP warning.
3. **Nothing written under Program Files.** Compare a listing of `C:\Program Files\EA Games` before and
   after both adds: identical. `%LOCALAPPDATA%\626mods\madden-nfl-27` is where the game's data goes.
4. **The mod list says so.** Open either game: the list reads *The launcher doesn't turn mods on or off
   for this game yet.* Dropping a zip on the window changes nothing and says the same sentence.
5. **Play (owner).** Press Play once on each. The EA app should start the game. If it does not, note it
   here: the row action switches to Open the EA app.

**Verified 2026-09-14 on the dev build from master d8ddf85 (owner at the machine):**
- Steps 1 to 3 passed. Both games were offered at the bottom of the library home under *Installed games
  not added yet*, and added with manifest ids `ea-sports-college-football-27` / `madden-nfl-27`,
  `eaContentId` 16425899 / 16425895, no Steam id, the `origin2` link, zero mod locations, and data folders
  under `%LOCALAPPDATA%\626mods`. No `_626mods` folder appeared under `C:\Program Files\EA Games`.
- Step 5 passed. Play started College Football 27, then Madden NFL 27, through the EA app.
- Found while testing: the owner looked for the games under **+ Game** first. That dialog does not list EA
  games yet. It is first on the slice-two list.

Why it matters: the first registration of a game from a store other than Steam, and the first where the
launcher's default data folder would have been unwritable.

## B4 stage two: a Cyberpunk mod turns off and on across its trees

Shipped: turning a mod off moves its entries in the game's other declared mod trees along with its main
files, held at `<dataDir>/disabled-trees/<Mod>/<tree>/<entry>`; turning it on puts every one back (spec
`docs/superpowers/specs/2026-10-02-one-mod-many-trees-design.md`).

1. **Pick a mod** on Cyberpunk 2077 that has folders named after it in both `r6/scripts` and `r6/tweaks`.
   Note its row's second line: `Also has files in r6/scripts, r6/tweaks`.
2. **Turn it off.** The row now reads `Also turned off in r6/scripts, r6/tweaks`.
3. **Check the game folder.** The mod's folders are gone from `r6/scripts` and `r6/tweaks`. They are
   present under `<dataDir>/disabled-trees/<Mod>/r6/scripts/...` and `.../r6/tweaks/...`. Its archive is in
   `disabled/<Mod>` as before.
4. **Turn it on.** The row reads `Also has files in ...` again. The folders are back in the game, and
   both `disabled/<Mod>` and `disabled-trees/<Mod>` are gone.
5. **Compare.** The game's trees match what they held before step 2, file for file.

Why it matters: before this, turning a Cyberpunk mod off left its scripts and tweaks live, so the user
believed it was off while part of it still loaded.

**Verified 2026-10-02 by the agent on Nebuchadnezzar:** BlackChrome on Este's install. 31 files in three
trees moved off; turning it back on left 2,527 files across the six folders byte-identical. The row text
was checked by UIA in both states.

## B4 cross-volume: data dir on a different drive from the game

When the game and 626's data folder sit on different drives, a turn-off can't move an extra-tree entry by
rename. `SafeMove` falls back to copy then delete, and removes its own partial copy if that fails. Unit
tests cover the fallback; a real two-drive install does not yet.

1. **Put them on different drives.** Move 626's data folder to another drive (Settings), or use a machine
   where the game and the data folder already differ.
2. **Pick a mod** on Cyberpunk 2077 with folders named after it in at least two extra trees
   (`r6/scripts`, `r6/tweaks`). Record a hash of every file under those trees and `archive/pc/mod`.
3. **Turn it off.** The row reads `Also turned off in ...`. The entries are under
   `<dataDir>/disabled-trees/<Mod>/...` on the other drive, and gone from the game.
4. **Turn it on.** The entries are back in the game, and `disabled/<Mod>` and `disabled-trees/<Mod>` are
   gone.
5. **Compare.** Every hash from step 2 matches: a byte-identical round trip.

Why it matters: a copy-then-delete is the one move that can leave two copies or half of one, and it only
happens across volumes.

**Verified 2026-10-02 by the agent sweep (v0.23.0 build of 6925ad8), fixture only, no real data moved.**
`G:\626-smoke-fixtures\XVolGame` laid out like Cyberpunk: `archive/pc/mod` with `XVolModA.archive` and
`XVolModB.archive`, `r6/scripts/XVolModA` (with a nested `sub\helper.reds`), `r6/tweaks/XVolModA`, and an
unrelated `r6/scripts/OtherScript`. Registered by hand in `games.json` (under a backup) with `dataDir` on
C: and `manifestId: "cyberpunk-2077"`, which gives it the five extra trees without a Steam id, so it never
collides with the real Cyberpunk registration. XVolModA off through its row: the row read
`Also turned off in r6/scripts, r6/tweaks`, the game kept 3 files (XVolModB, the exe, OtherScript), and C:
held `disabled\XVolModA\XVolModA.archive` plus `disabled-trees\XVolModA\r6\scripts\...` and `...\r6\tweaks\...`.
On again: the row read `Also has files in r6/scripts, r6/tweaks`, all 7 files back with identical relative
paths and SHA-256, and both holding folders gone. The data folder was deleted afterwards; the G: fixture
could not be (a safety hook refuses deletes on G:\), so `G:\626-smoke-fixtures` is still on disk for Este
to remove by hand.

## B4U: uninstall confirm names held folders

Uninstall no longer refuses a mod whose extra-tree entries are held in `disabled-trees/<Mod>`. The confirm
dialog says what it will delete, held folders included, and the user can cancel.

1. **Pick a mod** on Cyberpunk 2077 with entries in extra trees (`r6/scripts`, `r6/tweaks`, the CET mods
   folder). Record a hash of every file under those trees and `archive/pc/mod`.
2. **Turn it off.** Its extra-tree entries move to `<dataDir>/disabled-trees/<Mod>/...`.
3. **Click Uninstall** on its row and read the dialog.
4. **Press Cancel.** Nothing moves: `disabled/<Mod>` and `disabled-trees/<Mod>` are as they were.
5. **Turn it back on**, and compare every hash from step 1.

Expected: the dialog lists `r6/scripts`, `r6/tweaks` and the CET mods folder; Cancel changes nothing; the
round trip is byte-identical.

Why it matters: uninstall is the one destructive mod operation, and the held folder sits outside the game,
where the user can't see it. The dialog is the only place they learn it goes too.

**Verified 2026-10-02 by the agent on Nebuchadnezzar.** Dialog text: `Permanently delete "Black Chrome UA"?
This removes the mod's files and can't be undone. 626 is also holding some of its files in r6/scripts,
r6/tweaks, bin/x64/plugins/cyber_engine_tweaks/mods, and will delete those too.`

## Agent sweep 2026-10-02: B6 one list, alias holding names

Harness cases, run with `smoke-run.ps1 -Only` on the v0.23.0 build of master `6925ad8`.

- **library-lists-unmanaged-games: PASS 2026-10-02.** 10 `UnmanagedGame.steam.*` rows and 17 `GameRow.*`
  rows under the same parent in ALL GAMES, interleaved by recency. A separate UIA walk found no
  `LibraryDiscoveryExpander` and no id containing `Discovery`.
- **unmanaged-row-offers-play-and-manage: PASS 2026-10-02.** Read only, nothing pressed.
  `UnmanagedGame.steam.300` (Day of Defeat: Source) reads `Not managed by 626`, with exactly one
  `Start managing Day of Defeat: Source`, one `Play Day of Defeat: Source`, and no `N mods` text.
- **alias-names-hold-apart: PASS 2026-10-02.** Held apart in `disabled\B4AliasProbe` and
  `disabled\~626~4234416c69617350726f626520`, both back byte-identical, both holding folders gone. Windrose
  `~mods` afterwards: 36 files, every hash as before.

## OLD LOADER chip (A17, #383)

Two harness cases, `old-loader-chip-round-trip` and `old-loader-ue4ss-needs-its-proxy`, both on throwaway
games registered through `register_game` and removed through the app's Remove this game.

1. **REFramework fixture.** A 4 MB exe dated now, a small exe dated two years ago, and `dinput8.dll` beside
   a `reframework\` folder, both dated a year ago. Open it and select `StateChip.stale-loader`.
   Expected: `StateChipDetail` names `dinput8.dll`'s date, the LARGE exe's date and the REFramework releases
   URL, and reads exactly what `get_game_shape` says. The sentence is selectable.
2. **Mark as checked** (`StateChipAction`). Expected: the chip goes; `games.json` gains
   `loaderCheckedExeUtc` on the fixture only; it stays gone after Refresh and after reopening the game;
   `get_game_shape` adds `The user marked loaders as checked against this build.`
3. **Move the exe's date forward** and Refresh. Expected: the chip is back.
4. **UE fixture** with `Binaries/Win64/ue4ss/UE4SS.dll` and no `dwmapi.dll`. Expected: no chip. Add
   `dwmapi.dll` and Refresh: the chip shows.

**Verified 2026-10-02 by the agent sweep (v0.23.0 build of 6925ad8): both PASS.** The REFramework chip read
`REFramework (dinput8.dll, 2025-10-02) is older than the game's executable (OldLoaderGame.exe, 2026-10-02).
... (https://github.com/praydog/REFramework/releases).` Selectable, checked by UIA: `StateChipDetail`
exposes TextPattern with `SupportedTextSelection=Single`, and `DocumentRange.Select()` then
`GetSelection()` returned the whole sentence; the control, `AppStatusText`, reports `None` and throws on
`Select`. Every other `games.json` entry was byte-identical across the click. With `dwmapi.dll` added the UE
chip read `UE4SS (UE4SS.dll, 2025-10-02) is older than the game's executable
(UeLoaderGame-Win64-Shipping.exe, 2026-10-02). ...`. Seen on the way, read only: real Elden Ring also
shows OLD LOADER (`Elden Mod Loader (dinput8.dll, 2026-05-27)` against `eldenring.exe, 2026-09-11`).

## Save mods: Reset and Remove from the Saves dialog (#380)

1. Back up and hash `%LOCALAPPDATA%\R5\Saved\SaveProfiles`. Windrose not running.
2. Install a throwaway `Worlds/00000000000000000000000000C0FFEE/level.db` zip (`install_save_mod`).
3. Saves, the save-mod row, **Reset**. Expected: a note naming `save-mods\worlds\<guid>` and how to undo
   (unzip the newest one into the world folder); exactly one snapshot there, under the game's SavesDir;
   nothing new in the Saves list.
4. **Remove save mod.** Expected: the world is deleted, and so is `<dataDir>\save-mods\<guid>`.
5. Delete the test snapshot folder. Expected: the SaveProfiles hash equals the pre-run hash.

**Run 2026-10-02 by the agent sweep (v0.23.0 build of 6925ad8): file outcomes PASS, note FAIL.** One
`before-savemod-reset` snapshot in `saves\save-mods\worlds\00000000000000000000000000C0FFEE`; the two
top-level zips unchanged and still the only Saves rows. Remove deleted the world and
`save-mods\00000000000000000000000000C0FFEE` (and took its own `before-savemod-remove` snapshot).
SaveProfiles afterwards: 779 files and the directory tree identical to the pre-run copy. The note did not
say how to undo. Exact App text: `Reset SmokeCoffeeWorld — previous state snapshotted first (in
c:/program files (x86)/steam\_626mods\windrose\saves\save-mods\worlds\00000000000000000000000000C0FFEE, not
in this list).` The `to undo, unzip the newest one into <world folder>` sentence exists only in the MCP's
`reset_save_mod` result. Repro: steps 1 to 3 above, read the dialog's `StatusText`. Also found: the row's
Reset and Remove buttons have no AutomationId and no per-row name, so two save mods would give two
identical `Reset` buttons, and the row's ListItem name is the `SaveModRow` record's `ToString()`.

**Verified 2026-10-02 by the agent sweep after `4d08078` (v0.23.0 build): PASS.** Now the harness case
`save-mod-reset-and-remove-from-saves-dialog`. It refuses to run while Windrose is open, copies and hashes
SaveProfiles first, removes only what it added, and fails without copying the backup over the real saves
if the tree differs. The row was found by `SaveModRow.00000000000000000000000000C0FFEE`; its label and its
ListItem both read `SmokeCoffeeWorld`. `Reset SmokeCoffeeWorld` made `StatusText` read: `Reset
SmokeCoffeeWorld. 626 snapshots this world first, into c:/program files
(x86)/steam\_626mods\windrose\saves\save-mods\worlds\00000000000000000000000000C0FFEE. Saves doesn't list
those: to undo, unzip the newest one into
C:\Users\estev\AppData\Local\R5\Saved\SaveProfiles\76561197969211145\RocksDB\0.10.0\Worlds\00000000000000000000000000C0FFEE.`
That left one snapshot there, the Saves list unchanged at 2 rows, and the top-level zips unchanged.
`Remove SmokeCoffeeWorld` deleted the world and `save-mods\<guid>`. SaveProfiles afterwards: 779 files and
the directory tree identical.

## Game files stay on: GAME FILE chip, Disable all, held game files (fix/bethesda-base-files-never-off)

1. Back up and hash `games.json`. Fixture only, never a real Skyrim or Fallout: a Bethesda game with `SkyrimSE.exe`,
   `Skyrim.ccc` naming `ccBGSSSE001-Fish.esm`, and `Data` holding `Skyrim.esm`, `Update.esm`, `Dawnguard.esm`,
   `Skyrim - Textures0.bsa`, `ccBGSSSE001-Fish.esm`/`.bsa`, `MyMod.esp`/`.bsa`, `OtherMod.esp`.
2. Open it. Expected: a GAME FILE chip on each game file, switches locked while on; My Mod and Other Mod ordinary.
3. Disable all, then Enable all. Expected: game files never leave `Data`; the three mod files go to holding and back;
   the fixture is hash-identical afterwards.
4. MCP `set_mod_enabled` off on a game file: refusal, nothing moves. `apply_loadout` with an all-off loadout touches
   only the ordinary mods.
5. With the app closed, move `Skyrim.esm` into `<dataDir>\disabled\Skyrim\` with a `meta.json`. Launch: the row lists
   with the chip and a working switch; switching on restores it byte-identical; it then refuses off.

**Run 2026-10-02 by the agent sweep (v0.23.0 build of eb3d791): PASS on all five.** Cases 1 and 2 are now the harness
case `game-files-stay-on-through-disable-all`. Rows: five `GameFileChip.<Mod.Name>` ids (`Skyrim`, `Update`,
`Dawnguard`, `Skyrim - Textures0`, `ccBGSSSE001-Fish`) surfaced in a UIA walk; each switch was named `<name> is part
of the game, so 626 won't turn it off` with IsEnabled false; `My Mod` and `Other Mod` read `Disable ...`. The `.ccc`
plugin and its `.bsa` were protected, `MyMod.bsa` was not. Disable all: the six game files stayed in `Data`, the three
mod files went to `disabled\MyMod` and `disabled\OtherMod`, no modal; Enable all: fixture tree hash-identical (files
and folders). MCP: `list_mods` carries `isBase`; `set_mod_enabled` off on Skyrim, Update, Skyrim - Textures0 and
ccBGSSSE001-Fish returned `{"ok":false,"refusal":"game_file","detail":"Skyrim.esm is part of the game, so 626 won't
turn it off."}` with a tree diff of 0; a control toggle of MyMod round-tripped. Loadout (via MCP, not the Profiles
dialog): an `AllOff` profile naming every row planned and applied only MyMod and OtherMod, game files untouched.
Held case: `list_mods` reported Skyrim `enabled=False isBase=True`; the app listed it with the chip and an enabled
`Enable Skyrim` switch; switching on put `Skyrim.esm` back with an identical SHA-256, emptied the holding folder, and
the switch then read locked (IsEnabled false); MCP off refused again. `games.json` restored byte-identical
(SHA-256 `FEDEBF9D...523C5E`), fixtures deleted. Not driven: the Profiles dialog and the loadout segments in the UI.
Harness note: the tree names rows by display name (`My Mod`, `Skyrim Textures 0`), not `Mod.Name`.


## fix/bethesda-load-order-no-renames: Reorder refuses on Bethesda, 626's prefixes undo

Reorder on a Bethesda game renamed plugins to `0010__X.esp`, which makes them missing plugins in `Plugins.txt`. Reorder now refuses there, and a LOAD ORDER chip offers Undo wherever 626's own `0010__`-style prefix is on disk.

1. Back up and hash `games.json`. Fixtures only: a Bethesda game (`SkyrimSE.exe`, `Data` with `Skyrim.esm`, `MyMod.esp`, `Other.esp`).
2. Press Reorder. Expected: the Plugins.txt sentence in the status line, no load-order mode, nothing renamed, no `loadorder.json`.
3. A Bethesda fixture whose `Data` already holds `0010__MyMod.esp` and `0020__Other.esp`. Expected: a LOAD ORDER chip; its Undo gives `MyMod.esp` and `Other.esp`, byte-identical, and the chip leaves.
4. A UE-pak fixture with three paks in `~mods`: Reorder, Apply order. Expected: prefixed names, `loadorder.json`, the chip. Undo: names and bytes as at the start, `loadorder.json` gone.
5. `0010__MyMod.esp` beside `MyMod.esp`. Expected: Undo touches neither and the status names the collision.

**Run 2026-10-02 by the agent (v0.23.0 build of f1ff2db): PASS on all five.** Cases 2 to 5 are the harness cases `load-order-bethesda-refuses-and-undoes` and `load-order-ue-round-trip`, run with `-OutDir` pointed at the session scratchpad. Reorder on the clean Bethesda fixture read `On Bethesda games the load order lives in Plugins.txt. 626 doesn't edit it yet, so it won't rename your plugins.`, `ApplyOrderButton` never appeared, the fixture tree was hash-identical and no `loadorder.json` existed. The prefixed fixture showed `StateChip.load-order-prefix` reading `2 plugins carry a load-order prefix from 626.` with `StateChipAction` = `Undo`; after Undo the status read `Removed 626's prefix from 2 files.`, Data held `MyMod.esp`, `Other.esp` and `Skyrim.esm` with the SHA-256s they had under the prefixed names, and the chip was gone. UE: Apply gave `0010__LoFixture1_P.pak`, `0020__LoFixture2_P.pak`, `0030__LoFixture3_P.pak` and `loadorder.json`; chip `3 mod files carry a load-order prefix from 626.`; Undo left the tree hash-identical (files and folders) and removed `loadorder.json`. Collision: both files untouched, status `Removed 626's prefix from 0 files. 0010__MyMod.esp was left as is: MyMod.esp already exists.` `games.json` restored byte-identical (SHA-256 `FEDEBF9D...523C5E`), fixtures deleted. Not driven: dragging a row or typing a position in load-order mode (Apply ran with the order unchanged); the prefixed files were written before the fixture was registered, not while the app was closed (the harness has the app open throughout).

## Agent sweep 2026-10-16: full harness on master before v0.24.0

Full `smoke-run.ps1` run (no `-Only`) on a clean Debug build of master `c1e68d0`, stamped `-p:Version=0.24.0`.
Core suite first: 3797 passed, 0 failed, 2 skipped (the 7z and rar extract tests, skipped by design).

- **Harness: 42 of 42 PASS.** 71 cases need a human and were not run; 2 are agentable but have no harness case yet
  (`multi-tree-toggle-round-trip`, `multi-tree-toggle-cross-volume`).
- **#385 to #387 on master: PASS.** `game-files-stay-on-through-disable-all` (five GAME FILE chips, Disable all moved
  only the three mod files, Enable all left the fixture hash-identical), `load-order-bethesda-refuses-and-undoes`
  and `load-order-ue-round-trip` all green on the merged code, not only on their branches.
- **Real installs untouched.** `mod-toggle-round-trip` ran on Elden Ring: `Simple ReShade Pack for Elden Ring`
  On -> Off -> On (restored). The holding folders on C: and G: were listed by path and size before and after: no mod
  file moved. `games.json` was byte-identical. Changes were only the feed refresh (`game-manifest.json`), the Windrose
  agent log (the save-mod case appends), and Windrose `metadata.json` from the Nexus stats refresh; no fixture key in it.

## Elden Ring's own regulation.bin is a game file unless 626 put a mod there (#397)

Shipped: a `regulation.bin` counts as a mod only with provenance, an install record naming it or a
replaced-store entry for it. Without that it is the game's file: GAME FILE chip, locked on, skipped by
Disable all, profiles, Return to vanilla and the agent tool. Return to vanilla says so in STILL IN PLACE.

1. **Fixture only.** A fromsoft fixture with `eldenring.exe`, `Game/regulation.bin` (no install record),
   and one ordinary direct-inject mod (`erss-fg.dll` with its folder). Never the real Elden Ring.
2. **Open it.** The regulation.bin row shows the GAME FILE chip and a locked switch; the mod is ordinary.
3. **Disable all, then Enable all.** regulation.bin never moves; the mod goes to holding and back,
   byte-identical. The status line names nothing as refused.
4. **Safe Clear, Return to vanilla.** The mod is held; regulation.bin stays byte-identical, and the sheet
   lists it under STILL IN PLACE with "Verify the game's files in Steam before playing online."
   Restore puts the tree back byte-identical.
5. **Install a regulation mod through 626** (drop a zip holding `regulation.bin`). The row is now an
   ordinary mod: it turns off and on, and the displaced original sits in the replaced store.

**For Este, on the real install:** his hand-installed "Modded regulation.bin" now reads as a game file.
Drop that mod's archive onto 626 once to give it provenance; the switch comes back.

## Cyberpunk standalone ArchiveXL .xl mods list as their own rows (#396)

Shipped: a plain `.xl`, or an `<X>.archive.xl` with no `<X>.archive`, is its own row in `archive\pc\mod`.
A plain `Foo.xl` beside `Foo.archive` rides with the `Foo` row. Paired `.archive.xl` files are unchanged.

1. **Read only, on the real install:** the list shows rows for the standalone `.xl` mods (25 on Este's
   install on 2026-10-16) and no paired `.archive.xl` as its own row.
2. **Fixture:** a custom-engine fixture with `archive\pc\mod` holding `A.archive` + `A.archive.xl`,
   `B.archive.xl` alone, and `C.xl` alone. Rows: `A` (two files), `B`, `C`.
3. **Turn `B` and `C` off, then on.** Each moves to holding and back byte-identical; `A` is untouched.
4. **Held copy:** turn `A` off, then copy `A.archive.xl` back into the folder by hand. The list shows one
   row `A`, off. Turning it on brings `A.archive` back beside the `.xl`; nothing collides.

## Fallout 4 / Starfield .ba2 archives move with their plugin (#398)

Shipped: `<stem> - Main.ba2` / `<stem> - Textures.ba2` ride on the `<stem>.esp/.esm/.esl` row and move with
it. The longest plugin stem wins, plugins in holding count, and each archive has exactly one owner. A
`.ba2` no plugin claims lists as one row named for its owner. Base archives (`Fallout4 - *.ba2`, DLC,
Creation Club, `SFBGS*`) are game files. Skyrim's `.bsa` rows are unchanged.

1. **Fixture only** (no Bethesda game on Neb). A Fallout 4 fixture: `Fallout4.exe`, `Data` with
   `Fallout4.esm`, `Fallout4 - Textures1.ba2`, `MyMod.esp`, `MyMod - Main.ba2`, `MyMod - Textures.ba2`,
   `MyMod - Plus.esp`, `MyMod - Plus - Main.ba2`.
2. **Open it.** Rows: Fallout4 (GAME FILE, with its archive), MyMod (three files), MyMod - Plus (two).
3. **Turn MyMod off, then on.** Its two archives go with it; `MyMod - Plus - Main.ba2` never moves.
   Byte-identical after.
4. **Disable all, then Enable all.** The base master and its archive never leave `Data`.
5. **Upgrade shape:** with the app closed, put only `MyMod - Plus.esp` in holding (with its meta) and leave
   its archive live. Open: MyMod does not claim the archive; turning MyMod - Plus on reunites the pair.
6. **Large load:** a fixture with 600 plugins and 1,200 archives opens and toggles without a visible stall
   (the scan measured about 15 ms).

## Patch Day: a game updates under a stale loader (read-and-warn)

Shipped: when a game's build moves past the one a loader was last known to work on, 626 shows a PATCH DAY
chip after BAN RISK, saves a capture-only restore point (kind `patchDay`), and offers Play vanilla for now,
Bring my mods back and Tell me when it's fixed. It reads and warns; it never moves a mod on its own.
Ban-risk games still gate as before. Restoring a Patch Day snapshot is refused for now, by design.
The Play gate dialog (Play vanilla / Play modded anyway at launch) arrives with the Play gate, not here.

1. **Monster Hunter Wilds** (REFramework, GitHub-watched). Close 626 and Steam's hold on the game first.
   Back up `steamapps/appmanifest_<appid>.acf`, then edit its `buildid` to a different number. Reload the
   game in 626.
2. **Expect the chip.** PATCH DAY sits after BAN RISK. No UPDATED and no OLD LOADER chip beside it.
3. **Expect the snapshot.** The restore-point list holds a Patch Day snapshot for this game only.
4. **Play vanilla for now,** then **Bring my mods back.** The mod tree is byte-identical to before
   (hash it first). Nothing was deleted along the way.
5. **Tell me when it's fixed** hides the chip. It stays hidden until the state or the build changes.
6. **Library row.** The game's row carries its Patch Day line ("Updated since your last modded launch",
   or "Playing vanilla since the patch" while vanilla).
7. **Restore the fixture.** Put the original `.acf` back, reload, and confirm the chip clears. Do this even
   if a step failed, so the next run does not start dirty.
8. **Elden Ring** (Elden Mod Loader, no release watch). Same `buildid` edit and reload. Detection and the
   vanilla path work; there is no "update available" offer, because nothing is watched for this loader.
   Restore the `.acf` afterward.

"Update available" (Get the update) needs a feed carrying `loaderReleases`. The feed CI does not publish
that list yet, so it cannot be smoked against the live feed; use a local feed fixture until it does.

## Save-type offer at Play (no characters in this mode)

Shipped: when the save a launch reads has no characters and another mode's save does, 626 asks before the game
starts. Copy and play snapshots the save folder first (when the target exists), copies, then launches; the source is
never written. Seamless into vanilla warns; Reforged or Alt Saves into vanilla needs the box ticked. Closing the
dialog launches nothing, and on a vanilla launch nothing has been stepped aside yet. Needs Este present: these steps
launch Elden Ring, an EAC title.

Baseline on Neb, 2026-11-07: `ER0000.sl2` 0 characters, `ER0000.co2` 3 (Este, level 187), `ER0000.err` 1
(Este, level 26), no `.mod`. Hash all three before starting.

1. **Play vanilla** (title-bar split). Expect the dialog **before** any mod moves: "No Vanilla characters yet",
   with Seamless Co-op (newest, checked) and Reforged as choices.
2. **Close it with Escape.** Status reads "Nothing launched." The game folder diff is empty, the mode is still
   modded, and no game process started.
3. Play vanilla again and **select Reforged.** The warning shows, and so does the acknowledgment box; Copy and play
   is disabled until the box is ticked. **Select Seamless:** the warning stays, the box goes, and Copy is enabled.
4. **Copy and play** with Seamless. The save-write prompt appears first if the ban-risk save-write ack isn't on
   file. Then mods step aside and Steam launches. The title screen shows Este, level 187. Quit.
5. **Saves dialog:** an `auto-before-clone` snapshot exists. `ER0000.co2` is byte-identical to its baseline.
6. **Restore** that snapshot. `ER0000.sl2` is byte-identical to its baseline (0 characters).
7. **Steam Cloud:** note whether Steam raised a cloud-conflict prompt at step 4. One is a finding, not a pass.
8. **Don't ask for this game:** Play vanilla, press it. The game launches vanilla with nothing copied; the next
   Play vanilla asks nothing. Clear `saveOfferDismissed` from `games.json` (or via the service) afterward.
9. **Bring my mods back** and confirm the game folder diff is empty, as in the PR #407 smoke.

## ACE COMBAT 8: modded launch skips EAC, vanilla steps UE4SS aside (PR #413)

Needs Este present and a build with #413 (Store or FULL; both carry the launch). AC8 is registered with UE4SS
installed through the launcher. Undo the manual `dwmapi.dll.626off` rename from 2026-11-08 first, so the
launcher's framework holding owns the loader again.

1. **Re-detect** AC8. `games.json` shows a default exe target `...\Game\Binaries\Win64\AceCombat8.exe` with
   `args: "-SaveToUserDir"`, `env: { "SteamAppId": "2288340", "SteamGameId": "2288340" }` and
   `skipsAntiCheat: true`, plus the non-default Steam target.
2. **Play modded** with Steam running. The game shows a "known graphics card issue" prompt; answer **No** and it
   boots to the title screen;
   `ue4ss\UE4SS.log` shows the mods loading (Parts Overdrive's applied-values line). No EAC splash. Quit.
3. **Play vanilla.** `dwmapi.dll` moves to the framework holding folder, Steam launches with EAC, and the
   game reaches the title screen with no "Untrusted system file" popup. Quit.
   While in vanilla mode: no FRAMEWORK chip for UE4SS (its loader is in holding, not missing), and the launch menu
   lists only "Launch via Steam" under the mode items, not "Launch offline, no anti-cheat".
4. **Bring my mods back.** `dwmapi.dll` returns beside the exe; still no FRAMEWORK chip.
5. **Labels:** in modded mode the Play button reads "Play modded (offline)", and the launch menu lists "Launch offline, no anti-cheat".
6. **Store build only:** the AC8 launch menu lists the offline target (the seal strips the EAC toggle, not this).

## Library home Play follows the game's mode (HomePlay)

Shipped: Play on the home launches the target the game view's Play would pick for the game's current mode, and
opens the game view to launch when that Play would ask or guard first (vanilla with no safe way in, a required
launcher, a save offer, or an exe target on a Steam game with Steam closed). Needs Este present: Elden Ring is an
EAC title. Elden Ring registered with Seamless Co-op installed (its launcher is the default target).

1. **Modded, Steam running:** home Play on Elden Ring. It launches from the home through Seamless, as before. Quit.
2. **Modded, Steam closed:** home Play. The game view opens, reads "Starting Steam…", then launches Seamless. Quit.
3. **Step the mods aside** (Play vanilla in the game view, then quit), go home, home Play. It launches through
   Steam **with EAC**, not `ersc_launcher.exe`. Before this change it started Seamless. Quit.
   In the game view while vanilla: the FRAMEWORK chip names only what was never installed (Mod Engine 2 here),
   there is no LAUNCH OPTION chip, and the launch menu has no "Launch via Seamless Co-op".
4. **Save offer:** with `ER0000.sl2` holding 0 characters and `.co2` holding some, home Play in vanilla mode opens
   the game view and shows the save-type offer. Escape: nothing launches.
5. **Bring my mods back.** The game folder diff is empty, as in the PR #407 smoke.

## Direct-inject: turning off a 626-replaced file puts the game's original back

Shipped: turning off a mod that 626 installed OVER one of the game's own files (Elden Ring's `regulation.bin`)
moves the game's original back in from `Game\_626\replaced\<batch>\`, and turning it on reverses the swap. Before,
"off" and Safe Clear's return to vanilla left no `regulation.bin` at all and the game would not start. Needs a
throwaway modded `regulation.bin` and Elden Ring; no anti-cheat involved until step 4.

1. Note the size and date of `Game\regulation.bin`. Drop a modded `regulation.bin` onto Elden Ring and choose
   Replace. The row "Modded regulation.bin" reads enabled; `Game\_626\replaced\<new batch>\regulation.bin` is the
   original.
2. **Turn it off.** `Game\regulation.bin` is the original again (same size and date as step 1); the batch folder
   no longer holds it; the mod is in `_626mods\elden-ring\direct-disabled\modded-regulation-bin\`. The list shows
   ONE "Modded regulation.bin" row, turned off.
3. **Turn it on.** The modded file is back in `Game\`; the original is back in its batch.
4. **Play vanilla** with it on: it steps aside the same way, the original is in place, and the game reaches the
   title screen through Steam with EasyAntiCheat. Bring my mods back: the modded file returns.

## Intake carries companion files (.ba2, .xl)

Shipped: a dropped zip, folder or loose file now brings the companions the scanner lists: a Fallout 4 / Starfield
plugin's `<Plugin> - Main.ba2` / `- Textures.ba2`, an orphan `.ba2`, a Cyberpunk `.xl` alone or beside its `.archive`.
Before, only declared extensions installed, so a Fallout 4 mod landed without its archives and an `.xl`-only zip
installed nothing ("not a mod file"). Cyberpunk is registered on Neb, so it is the live case.

1. Make a zip holding `SmokeTest.xl` (any text) and `README.md`. Drop it onto Cyberpunk 2077. The confirmation lists
   `SmokeTest.xl` only; after install it is in `archive\pc\mod\` and lists as its own row. README stays out.
2. Turn it off and on: it moves to holding and back. Uninstall it. Do not launch the game with it installed.
3. If a Fallout 4 or Starfield install is ever registered: drop a mod zip with `<Plugin>.esp` and its `.ba2` archives;
   all of them land in `Data\`, the list shows ONE row, and turning it off moves the archives with the plugin.

## Patch Day: mods that broke on the update, from their own logs

Shipped: when live DLL-loader mods (`Game\mods\<Mod>.dll`) logged "Could not find signature!" in their latest run, after
the game executable's last write and after their own DLL, the state strip shows BROKE ON UPDATE naming them, with "Set
these aside". Read-only until clicked; the action is the normal reversible toggle. On Neb the six TechieW mods are held
with Nov 8 failure logs against the Nov 4 exe, which is exactly the case.

1. Turn the six TechieW rows ON (Adjust The Fov, Increase Animation Distance, Remove Chromatic Aberration, Remove
   Vignette, Skip The Intro, Ultrawide Fix). The strip shows BROKE ON UPDATE: "6 mods failed to start after the game's
   Nov 4 update: ...".
2. Click **Set these aside**. All six turn off (moved to holding), the chip clears, the status line says so.
3. Do not launch the game with them on: they pop the error on every modded launch until their authors update them.

- [x] **PASSED 2026-12-05 on Neb, driven by UIA, game never launched.** With the six held: no chip. Enable all turned on
  exactly the six; BROKE ON UPDATE appeared with "6 mods failed to start after the game's Nov 4 update: Adjust The Fov,
  Increase Animation Distance, Remove Chromatic Aberration, Remove Vignette, Skip The Intro, Ultrawide Fix. They usually
  need a new release from their authors." Set these aside moved all six back to `direct-disabled\` (`Game\mods` empty
  again), the status read "Set 6 mods aside until they are updated. Turn them back on any time.", and the chip cleared.
  `StateChip.broke-on-update` and its `StateChipAction` walked live. No ban-risk prompt on Enable all, correctly: this
  install acknowledged Elden Ring's warning with "don't warn me again" (`ban-risk-acks.json`, Aug 17). Enable all's own
  "Before enable all" profile snapshot was moved out after the run.

## What broke, first slice: "since mods last loaded cleanly"

Shipped: after a modded launch where every loader verifiably ran (launch verification: module in the process, or its log
advanced), 626 writes `<dataDir>\known-good.json` with the mods that were on and the game exe's date. After a later launch
where a loader did NOT run, the status line adds "Since mods last loaded cleanly on <date>: the game updated; you turned on
...; turned off ...; removed ...". Read-only; nothing moves. Any UE4SS game works; ACE COMBAT 8 is the live one.

1. Play modded on AC8 (graphics prompt: No). About a minute in, `E:\SteamLibrary\_626mods\ace-combat-8-wings-of-theve\known-good.json`
   exists, lists the enabled mods, and carries the exe date. Quit.
2. Turn one mod on or off, then get a launch where the loader did NOT run (see "Getting a did-not-run launch" below).
   The status line names the mod you changed after "Since mods last loaded cleanly on ...".
3. Undo the mod change. The next clean launch re-stamps.

### Getting a did-not-run launch

**Renaming the proxy DLL does not work.** Tried 2026-12-03 on AC8: with `dwmapi.dll` renamed, UE4SS reads as not installed
(`FrameworkDeps` needs both components), and the verifier only asks about installed frameworks, so it says nothing and
nothing is armed. `LaunchVerification` answers DidNotRun only when the loader's files are PRESENT, its module is not mapped
in the game process, and its log is stale (or there is no log and the module list was read). A proxy that is on disk
always maps on a game without anti-cheat, so AC8 offline cannot produce one without placing foreign files.

The real-world case is anti-cheat refusing the proxy: Elden Ring in modded mode launched through the Steam target, where
EAC starts and blocks `dinput8.dll`. That is a ban-risk game with mod files present under EAC, so it runs only on Este's
explicit go-ahead, offline, and never as a routine step.

**The test switch (debug builds only).** Start a Debug build with `MODMANAGER_TEST_LOADER_VERDICT=didnotrun` in its
environment and every loader the verifier checks reads as not run, with "(forced by a debug test switch)" in the status
line. The loader still really runs; only the verdict is rewritten, so nothing about the game is touched. Store and Release
builds never compile the read, and `check-store-seal.ps1` fails if the variable name reaches the Store build. Close that
app instance when done: the switch lasts as long as the process.

```powershell
$env:MODMANAGER_TEST_LOADER_VERDICT = "didnotrun"
Start-Process src\ModManager.App\bin\x64\Debug\net10.0-windows10.0.19041.0\ModManager.App.exe
et10.0-windows10.0.19041.0\ModManager.App.exe
```

**Run 2026-12-03 on AC8 with the switch, both slices passing.** Line Trace off and Split Screen on, Play modded: status read
"UE4SS did not load (forced by a debug test switch). Since mods last loaded cleanly on Nov 29: you turned on SplitScreenMod;
turned off LineTraceMod." The strip showed `StateChip.last-good` with the same sentence and "Go back to the Nov 29 setup".
Clicked: "Back to your Nov 29 setup: 2 changes. ...", the chip cleared, `list_mods` showed Line Trace on and Split Screen off
(the pre-smoke state), and `known-good.json` kept its Nov 29 stamp. The names are on-disk names (`SplitScreenMod`), not
display titles; slice 1 always read them that way.

## What broke, second slice: the LAST GOOD chip

Shipped: after a modded launch where a loader did NOT run, and only for that game in that session, the strip shows LAST
GOOD (`StateChip.last-good`) when going back to the last known good setup would toggle something. Its button, "Go back to
the <date> setup", turns off what was turned on since and turns on what was turned off, through the loadout path's
reversible toggles (ban-risk ask first when it turns anything on). A removed mod is named as not coming back; a game update
is named as possibly not enough. Not shown while stepped aside. Session-only: closing 626 drops the offer.

1. With a fresh `known-good.json` from a clean modded launch (first slice, step 1), turn one mod on and another off.
2. Get a did-not-run launch (first slice, "Getting a did-not-run launch"; renaming the proxy does NOT work). The strip
   shows LAST GOOD naming both changes, and the button reads "Go back to the <date> setup".
3. Click it. The mod you turned on is off (in holding, not deleted), the one you turned off is on, the chip clears, the
   status line says how many changes and to launch to check.
4. The next clean modded launch re-stamps, and the chip does not return.

## regulation.bin edited in place: the EDITED chip puts the game's original back

Needs Elden Ring on Steam and a modded `regulation.bin` dropped through 626 by a build with this change. A drop from an
older build recorded no Steam build, so it stays locked on purpose. Back up `Game\regulation.bin` first: this edits it.

1. Drop a modded `regulation.bin` through 626. The row turns on (626's file, toggle works).
2. Change one byte of `Game\regulation.bin` in place (Smithbox, or a hex editor), then refocus 626. The row locks as part
   of the game, and the strip shows EDITED saying it may be an edited copy, with "Put the game's original back".
3. Click it. `Game\regulation.bin` is the game's original again (compare it with a verified copy, or its hash against the
   stash in `Game\_626\replaced\<batch>\`). The edited copy is in `direct-disabled\modded-regulation-bin\`, the held row's
   tooltip says it is your copy, the chip clears, and the status line says how to bring it back.
4. Turn the held row on. The edited copy is live again, the original is back in its batch, and EDITED returns.
5. Patch case, without patching: edit the `buildid` in `steamapps\appmanifest_1245620.acf` to another number and
   refocus. EDITED goes away and the row stays locked. Put the buildid back.

- [x] **PASSED 2026-12-03 on the real Elden Ring (build 25827938), all five steps, driven through the app by UIA.** A
  one-byte stand-in dropped through + Add mods recorded `placedBuildId`; a second byte edited in place locked the row and
  raised EDITED with the agreed copy; the action put the stock file back by hash, held the edited copy byte-exact with a
  `restored` record, and the held row's tooltip read "Your copy…"; turning it on reversed all of it; the buildid edit hid
  EDITED and locked the row. **One miss, fixed on `fix/edited-chip-status-after-reload`:** the success line never showed,
  because the reload's "Detected N mods" overwrote it. Not re-walked live after that fix. **Side effect to know before
  re-running step 5:** the buildid edit also arms Patch Day, which writes a `patchDay` record to `games.json` and takes a
  restore point. Back up `games.json` first and put it back after.

## A game file left missing by an old turn-off: the MISSING chip puts the original back

Shipped: builds before #418 (2026-11-18) turned a regulation.bin mod off by moving it to holding and leaving the slot
empty, so the game can't start. When a held mod owns a game file that is missing and 626 still has an original for the
installed build, the strip shows MISSING (amber, not dismissible, shown in vanilla mode too) with "Put the game's original
back". With only an older build's original, or none, it says to verify the game's files in Steam and has no button.
Back up `Game\regulation.bin` and `_626\replaced\` first.

1. Recreate the old state on a test copy: with a 626-placed regulation.bin turned off by the current build, move
   `Game\regulation.bin` into the batch folder that holds the original's record, and delete the `restored` block from
   `direct-disabled\<mod>\__626mod.json`. Refocus 626: MISSING appears, naming the file and the mod.
2. Click **Put the game's original back**. `Game\regulation.bin` matches the stash's hash, the batch slot is empty, the
   record has a `restored` line again, the mod stays off, the chip clears.
3. Turn the mod on: the mod's file is live, the original is back in its batch. Turn it off: the original swaps in.
4. Repeat step 1, then change the `buildid` in `steamapps\appmanifest_1245620.acf`: MISSING says to verify in Steam and
   has no button. Put the buildid back (note: this arms Patch Day; restore `games.json` from a backup afterwards).

**Passed 2026-12-05 on the real Elden Ring (build 25827938), all four steps.** A smoke regulation.bin (the stock file with
its last byte flipped) was installed through 626 and turned off by the current build, then the old state was recreated by
hand. MISSING showed second, after BAN RISK, with no dismiss. The click put the stock file back by hash, emptied the batch
slot and rewrote the `restored` line, and the mod stayed off. The status line, "Put the game's regulation.bin back.
\"Modded regulation.bin\" is still off.", survived the reload. Turning the mod on and off again swapped as a native
current turn-off does. With the buildid bumped, the chip showed the neutral older-build sentence with no button, beside
PATCH DAY. The rig was restored from backup; the Patch Day restore point and the smoke mod went to scratchpad leftovers.

## After a game update, turning a regulation.bin mod off is refused (#435)

Shipped: when the only original 626 kept for a placed game file is from an older Steam build than the one installed,
turning the mod off refuses, moving nothing, and the status line says to verify the game's files in Steam.

**Passed 2026-12-05 on the real Elden Ring, through the app.** A smoke regulation.bin installed through 626 (stash
recorded under build 25827938), then `buildid` bumped to 25827939 in `appmanifest_1245620.acf`. Toggling the row off
left the switch on and the status line read: "Couldn't turn "Modded regulation.bin" off: the game updated since 626 put
regulation.bin there, and the original 626 kept is from the older version, which won't start with this one. Nothing was
moved. To get the game's current file, verify the game's files in Steam." On disk the modded file stayed live, the stock
original stayed in its batch, and no hold was created. With the buildid put back, the same turn-off swapped the original
in. Rig restored from backup; the Patch Day restore point and the smoke mod went to scratchpad leftovers. The row's
switch is a toggle: drive it with `TogglePattern.Toggle()`, not Invoke.

## The agent tool in the installers

Shipped: Settings → Agent tool copies the packaged server (`mcp\ModManager.Mcp.exe`) into a stamped folder under
`%USERPROFILE%\.626modlauncher\mcp\`, writes `bin\626-mcp.cmd`, and shows the `claude mcp add` line and the Claude
Desktop JSON. The launcher passes the app's physical data folders, which on a Store-only install live in the package's
LocalCache.

1. **Fresh-identity packaged install (proves the data folder).** Loose-register the Store build's msix under a throwaway
   identity with the real `%APPDATA%\ModManagerBuilder` and `%LOCALAPPDATA%\ModManagerBuilder` renamed aside (ask first:
   that is the real registry) or on a clean Windows account. Add a test game, click Set up. The launcher's `--data-root`
   names `%LOCALAPPDATA%\Packages\<throwaway family>\LocalCache\Roaming\ModManagerBuilder`; through
   `cmd /c "<launcher>"`, `list_games` returns the test game and `get_server_info` reports that LocalCache `dataRoot`.
2. **Update under lock.** With a server started through the launcher still running, run a build with a higher version so
   the startup refresh fires. A new stamp folder appears and the launcher points at it; the old folder stays whole while
   the old server runs and goes on the next Set up.
3. **Velopack.** On the GitHub build, Set up writes `--data-root "%APPDATA%\ModManagerBuilder"` and `list_games` returns
   the real registry.
4. **A write through the gates.** Through the launcher, `set_mod_enabled` on a **High** ban-risk game without
   acknowledgment is refused, nothing moves (diff `list_mods` before and after), and the refusal is in `agent-log.jsonl`.
   Medium and Low games are never gated, by design, so an unacknowledged Medium game turning a mod on is correct.
   Send calls one at a time: the server runs pipelined requests concurrently, so a `list_mods` sent right behind a write
   reads the state from before it.

**Partly run 2026-12-06 on the Store build run unpackaged (not case 1):** Set up copied the server to
`mcp\v0.1.0.0-20261206182329` and wrote an ASCII launcher using `%~dp0`, `%APPDATA%` and `%LOCALAPPDATA%`; through
`cmd /c` and the launcher the server answered 22 tools, catalog 8, and listed the real registry; Remove deleted the
launcher and the copy and put the Set up button back.

**Case 2 passed 2026-12-06.** A server held open from `v0.1.0.0-20261206183103`; a Store rebuild at `0.1.0.1`, launched,
wrote `v0.1.0.1-20261206183741` and repointed the launcher while the held copy stayed whole; the new launcher answered
`coreVersion 0.1.0.1+f354d8a`; with the held server ended, the next start pruned the old folder.

**Case 3 passed 2026-12-06.** The GitHub flavor published with the Velopack script's flags carries an 82 MB
`mcp\ModManager.Mcp.exe`; started from that output, the startup refresh wrote `v0.1.0.2-20261206183943` with
`--data-root "%APPDATA%\ModManagerBuilder"`, and `list_games` returned all 18 registered games.

**Case 4: the write passed, the live refusal is still open (2026-12-06).** On ACE COMBAT 8 (feed risk Medium, not gated)
the packaged server turned SplitScreenMod on and back off: `mods.txt` and `mods.json` returned to `0` / `false`, and
both calls are in `agent-log.jsonl`. Every registered High game with mods is acknowledged, so the refusal itself was
not run live; it is covered by `AgentWriteTests` and this branch does not touch the gate. Run it on a High game with no
acknowledgment (a clean account) alongside case 1.

**Case 1 passed 2026-12-06, and with it the live refusal.** The real `%APPDATA%` and `%LOCALAPPDATA%` `ModManagerBuilder`
folders were moved aside, and a Store build from master `5564db4` was loose-registered as `626LabsLLC.626ModLauncher.Case1`
(versioned 0.29.99.0, beside the Store install).
- **First run:** the library lists every installed Steam game as "Not managed by 626". Nothing is written to the real
  folders; every write goes into the package's `LocalCache`.
- **Adding ELDEN RING** from the library raised the "Mods already installed" loader prompt, which was cancelled.
- **Set up** wrote `mcp\v0.1.0.0-20261207015031`. The launcher's `--data-root` and `--local-root` are
  `%LOCALAPPDATA%\Packages\626LabsLLC.626ModLauncher.Case1_wz1chhb2h2v4a\LocalCache\{Roaming,Local}\ModManagerBuilder`.
- **Through `cmd /d /c` and the launcher:** `get_server_info` reports those roots, `list_games` returns ELDEN RING alone,
  and nothing reached stdout ahead of the JSON-RPC.
- **Remove**, clicked in the packaged app, deleted the launcher and the copy and put Set up back.

**The refusal needs a game whose OWN data folder has no acknowledgment.** `ban-risk-acks.json` lives in the per-game
data folder (`<library>\_626mods\<id>`), which every Windows account and every package identity shares, not in the
data root. The real ELDEN RING carries an acknowledgment from 2026-08-17, so `set_mod_enabled` turned "Skip The Intro"
on, correctly. It was turned straight back off, and the six mods that were off are off again. A clean Windows account
would have hit the same thing.

The refusal ran on a stand-in instead: `elden-ring-2`, a scratchpad folder holding a dummy `eldenring.exe`,
`dinput8.dll` and `mods\FakeTestMod.dll`, with `manifestId: elden-ring`. Turning the mod off moved its file to the
holding folder. Turning it on came back `ban_risk_not_acknowledged`; the file stayed held, and the refusal is in that
game's `agent-log.jsonl`.

**`register_game` alone gives a second copy no ban risk.** It sets no `manifestId`, and the app keeps one only when the
game is picked from its list, since a typed name is a guess. An agent-registered second copy therefore reads as None,
the same as a hand-typed add in the app. That's consistent with the app, not a regression, so the stand-in's link was
set in the throwaway registry by hand. *Since then:* `register_game` takes `manifestId` (catalog version 9), so an agent
can name the entry a store-less copy is, as the picker does, and the copy keeps its ban risk.

The real folders were put back afterwards (959 and 57 files, 18 games, as before the move). The throwaway package was
removed (its `LocalCache` went with it), and
`.626modlauncher` was removed by the app's own Remove.

## Onboarding hints (teach in place)

Shipped: one dismissible hint slot in the Library (`LibraryHint`) and one in the main window under the strip (`MainHint`).
Each has "Learn more" (`<Slot>HintGuide`, opens the guide page on github.com) and "Got it" (`<Slot>HintDismiss`). The
hint showing is in the sentence's `AutomationProperties.ItemType` as `Hint.<id>`. Dismissals persist as `"hintsSeen"` in
`%APPDATA%\ModManagerBuilder\app-settings.json`. Settings > "Show tips again" (`SettingsShowTipsAgain`) brings them all
back. Also: "Help and guide" in the game options menu (`MenuHelpGuide`) and "Where do mods come from?" under an empty
mod list (`ModListEmptyGuide`). Back up `app-settings.json` before you start and put it back after.

Walked live 2026-12-07 on Neb (real library, no mod toggled): steps 3, 4, 5 and 7 below. Elden Ring and Palworld both
showed `Hint.ban-risk`; "Got it" wrote `["ban-risk"]` and cleared the slot on Palworld; "Show tips again" wrote `[]`
and brought it back; dismissing it on Elden Ring revealed `Hint.loader` ("Elden Mod Loader is the mod loader. ...").

1. **Not walked yet. Needs a data root with found games and none managed** (a clean Windows account, or the Store build
   in a fresh package, which starts with every Steam game "Not managed by 626"). The Library shows `Hint.library-found-games`
   above the list. "Got it" hides it and records it; add a game without dismissing and it goes away by itself.
2. "Learn more" on any hint opens the matching `docs/guide/` page in the browser, not a 404.
3. Open a ban-risk game: `MainHint` is `Hint.ban-risk`, and only one hint shows.
4. "Got it": the slot clears or moves to the next hint, never two at once; `hintsSeen` gains `ban-risk`.
5. On a game with a loader row, after ban risk is dismissed (or on a game without anti-cheat), `MainHint` is `Hint.loader`
   and names the loader row as the list shows it.
6. **Not walked yet. Needs a mod you can safely toggle.** Dismiss the hints above, then turn a mod on: `MainHint` is
   `Hint.first-enable` ("Turned on. ... nothing is deleted."). Open another game and it is gone.
7. Settings > "Show tips again", Close: every dismissed hint is back and `hintsSeen` is `[]`. `MenuHelpGuide` is in the
   game options menu and opens GETTING-STARTED.md.
8. **Not walked yet. Needs a registered game with no mods.** Under "No mods here yet..." sits "Where do mods come from?",
   opening `your-first-mod.md`. A search that matches nothing does NOT show it.

## Game Pass covers (feat/gamepass-covers)

A Game Pass / Microsoft Store game with no Steam id shows the Store's Poster as its library cover. The Store id comes from
the install's `MicrosoftGame.config`; the Poster from Microsoft's public product catalog; it caches as
`%LOCALAPPDATA%\ModManagerBuilder\covers\ms-<StoreId>.jpg`.

1. Register a Game Pass game that has no Steam id (or clear `steamAppId` on a Game Pass entry in a backed-up
   `games.json`). Open the library. Expected: the placeholder, then the Poster once the fetch lands; the `ms-` file in
   `covers\`.
2. Offline, a Game Pass game with no cached cover. Expected: the placeholder, no error.
3. A Steam game. Expected: unchanged, keyed by its app id.

**Partial run 2026-12-10 by the agent:** the Core path (config read, catalog request, Poster pick) fetched Skyrim SE's
720x1080 Poster live from `9P03JGQ4S1GC`. Then, with Skyrim's `steamAppId` cleared in a backed-up `games.json`, the
Release build cached `covers\ms-9P03JGQ4S1GC.jpg` (171,610 bytes) and Este saw the poster on the Skyrim row. `games.json`
restored from the backup. Steps 2 (offline) and 3 not run.

## Bethesda load order (Plugins.txt) — Game Pass Skyrim SE on Neb

Before: copy `%LOCALAPPDATA%\Skyrim Special Edition MS\Plugins.txt` aside. Restore it at the end and compare its hash.

1. Install a small real plugin mod through 626 and turn it on. `Plugins.txt` gains a `*` line for it. Launch to the
   main menu and quit. The `*` line is still there (the game kept it loaded). Today's build fails exactly this.
2. Turn it off: its line is gone. Turn it on: the line is back in the same place.
3. With two plugin mods on, open Reorder. "Masters" and "Plugins" headers show where they apply. Swap the two, apply,
   launch, quit. The order survived the game's rewrite. While dragging, scroll position and selection stay sensible
   (rows renumber in place after each move and the headers follow; the list is never rebuilt).
4. Drag a regular plugin above a master and apply. Refused with the sentence, nothing written, mode stays open.
5. Install a plugin whose master isn't installed. The MISSING MASTER chip shows before launch. Launch and quit: the
   game has removed the plugin's `*`, as predicted.
6. Create a restore point, change the order, restore. `Plugins.txt` matches the captured one byte for byte, with one
   known exception: a plugin the game switched off since the capture comes back with its `*`, because a restore keeps
   every plugin whose mod is on turned on (see step 5's chip gap below).
7. Play vanilla, then bring mods back. Every plugin is back on, each in its place.
8. With the game running, try to turn a plugin off. Refused with "Close Skyrim Special Edition first...".

Expected outcome: every step as written. Walk the new ids with a UIA walk (`StateChip.missing-master`,
`LoadOrderGroup.masters`, `LoadOrderGroup.plugins`).

**Run 2026-12-08 to 2026-12-10 by the agent on Neb (Game Pass Skyrim SE, test plugins `626Test_A/B/Lib/Patch/C` built
for the run).** Plugins.txt was backed up first (SHA-256 `f1a2f9ac...8da25`).

- **1: PASS after a fix.** The first run found the bug the step names: the plugin landed in `Data` with no line.
  Fixed in 77da0c17 (intake writes the `*` line). Re-run through the same `Scanner.PlanIntake` / `ExecuteIntake` the
  app and agent tool call: `*626Test_C.esp` appended; launched to the menu and closed; the game kept it.
- **2: PASS.** Off removed the line; on put it back in the same place.
- **3: PASS on order, after a fix.** Typing a position into a Reorder box crashed the app (coreclr access violation:
  `NumberBox.ValueChanged` fires for binding writes, which carry another row's number under container recycling).
  Fixed in 35d6a967: a jump happens on Enter or leaving the box, for that box's row only. Three jumps in a row
  landed exactly and the Masters / Plugins headers followed each move.
- **4: PASS.** "626Test_A is a regular plugin, so it loads after every master. 626 won't place it above 626Test_Lib."
  Plugins.txt hash unchanged, Reorder stayed open.
- **5: PARTIAL.** The game switched the patch off at launch, as predicted. Two gaps: the chip appears only after the
  game is reopened in 626 (the strip isn't recomputed after an outside write), and it disappears once the game has
  switched the patch off (missing masters are only checked for active plugins). Filed on the dashboard.
- **6: PASS with the caveat in the step.** Driven through `RestorePointOrchestrator` (game-only capture, then
  restore) by a throwaway harness, not the Safe Clear screen, which would reset every game on the machine. Capture
  read the Game Pass Plugins.txt byte for byte; restore put the order back exactly; the game-deactivated patch came
  back `*`.
- **7: PASS on the anchors, the rest not driven.** B off, A off, A on, B on gave `*Lib, *B, *A`. Play vanilla and
  Disable all were not driven: on this install they would also move `MarketplaceTextures.bsa`, `ShaderCache` and
  `Video` (Game Pass files 626 lists as mods), and Play vanilla would start the Steam target for a Game Pass game.
  Both filed. The batch order is covered by unit tests.
- **8: PASS.** Refused with the sentence while the game ran; nothing moved.
- **Ids:** `LoadOrderGroup.masters`, `LoadOrderGroup.plugins` and `StateChip.missing-master` (with `StateChipDetail`)
  walked live.
- **Store gate: PASS (2026-12-10).** The Store configuration build, registered from its layout under a test identity
  beside the installed Store 0.30.0, turned 626Test_A off and on: the real Plugins.txt changed and came back byte for
  byte, and no copy appeared under the package's `LocalCache`. No `unvirtualizedResources` needed.

## Library check (auto-repair)

**Run 2026-12-12 on Neb, all 8 steps pass** (Debug build of master f03ce221, throwaway `smoke-lc-*` games in a scratch folder, `games.json`
backed up first and restored byte-identical after; the smoke's own log entries removed from `library-check.json`):

- 1 PASS. Quiet fix line exact; Undo restored the Steam id, launch URL and store source and the line left; after a hand
  edit Undo answered "Someone changed Smoke LC Game Pass after 626 fixed it, so 626 left it alone." and changed nothing.
- 2 PASS. `launch-stale` row; Apply added the launch target and the row left. (Staging note: a folder of bare exes
  proposes nothing; a Steam id with no saved target is what re-detection picks up.)
- 3 PASS. Este moved Content Warning from the C: Steam library to E: through Steam. The `moved` row read "Point it at
  E:\SteamLibrary\steamapps\common\Content Warning. Its launcher data (3 files) moves with it."; Apply repointed the
  game root, moved the three files from `C:\Program Files (x86)\Steam\_626mods\content-warning` to
  `E:\SteamLibrary\_626mods\content-warning` with their dates kept and the old folder gone, and offered no Undo.
- 4 PASS. `missing` row offered Remove and no Apply; Remove asked in the row ("Remove Smoke LC Gone from 626? Your mod
  files stay on disk."), changed nothing until Confirm, then the game left the registry.
- 5 PASS. A skipped finding stayed hidden across a restart, and came back once its facts changed.
- 6 PASS. Apply all fixed both applyable rows and left the `missing` rows alone; with the game running, Apply answered
  "Smoke LC Stale A is running. Close it, then try again." and changed nothing.
- 7 PASS. After Este removed Marvel's Spider-Man 2 and Monster Hunter Wilds (both really gone from G:) through the
  check's own Remove from 626, Check my library showed `LibraryCheckClean` "Your library matches the disk." and the
  button was enabled. The check finished inside 250 ms, so the disabled-while-running state was not caught.
- 8 PASS, `LibraryCheckClean` included. Every other id surfaced on a control: finding ids on the label `Text`,
  Apply/Skip/Remove/RemoveConfirm on buttons, RemoveNote and Error on `Text`.


Run on a machine with a Game Pass game, a Steam game and a spare library folder. Back up `games.json` first.

1. **Quiet fix with Undo.** Give a Game Pass game a Steam id in `games.json` (a Steam launch URL too), then press Check my library. Expected: `LibraryCheckFixed` reads "626 corrected 1 game: <name> launches through the Xbox app." with `LibraryCheckUndo`. Undo puts the Steam id back and the line goes away; a hand edit made after the fix makes Undo answer in `LibraryCheckUndoMessage` and change nothing.
2. **Launch-stale offer.** Install a loader into a managed game's folder after it was added. Expected: `LibraryCheckNotice` ("626 found 1 thing to fix in your library."), Review opens the dialog with a `LibraryCheckFinding.<game>.launch-stale` row, Apply adds the launch option, the row leaves.
3. **Moved.** Move a Steam game to another Steam library through Steam. Expected: a `moved` row whose fix reads "Point it at <new folder>. Its launcher data (N files) moves with it." Apply moves the data, the library and game view reload to the new folder, and Undo is not offered for it.
4. **Deleted folder.** Delete a managed game's folder. Expected: a `missing` row with Remove from 626 and no Apply. Remove asks in the row first, then the game leaves the library and the mod files elsewhere stay put.
5. **Skip holds across a restart.** Skip a finding, restart 626, press Check my library. Expected: it is not offered again until the disk facts behind it change.
6. **Apply all and errors.** With two applyable findings, Apply all applies both. With the game running, Apply answers on the row ("<game> is running. Close it, then try again.") and changes nothing.
7. **Clean library.** With nothing wrong, Check my library shows `LibraryCheckClean` ("Your library matches the disk.") and the button re-enables.
8. **UIA walk of every new id.** `LibraryCheckNotice`, `LibraryCheckReview`, `LibraryCheckFixed`, `LibraryCheckUndo`, `LibraryCheckUndoMessage`, `LibraryCheckRun`, `LibraryCheckClean`, then in the dialog `LibraryCheckApplyAll`, `LibraryCheckClose` and each `LibraryCheckFinding|Apply|Skip|Remove|RemoveNote|RemoveConfirm|Error.<gameId>.<kind>`. Row ids sit on labels and buttons, never a panel.

**Results, 2026-12-10, Neb, PR #454 head built with `-p:Version=0.30.0`, real library (19 games), `games.json` backed up first and byte-identical after:**

- First launch: the startup run fired at ~8 s, offered 2 `missing` (Spider-Man 2, Monster Hunter Wilds; G: is connected, the folders really are gone), applied nothing quietly, wrote no backup. `library-check.json` written camelCase with `lastRunUtc`. PASS.
- Second launch inside 24 h: no notice (debounce). Check my library ran anyway and raised the notice. PASS (step 7's clean line not exercisable here; the library isn't clean).
- Review dialog: walked live, every id above on Text/Button elements: `LibraryCheckFinding.<id>.missing`, `LibraryCheckRemove.*`, `LibraryCheckSkip.*`, `LibraryCheckApplyAll` (disabled with nothing applyable), `LibraryCheckClose`, and after Remove from 626 `LibraryCheckRemoveNote.*` and `LibraryCheckRemoveConfirm.*`. Closed without confirming; nothing removed. PASS.
- **Found and fixed:** the dialog content was 520 wide, past a ContentDialog's ~500, clipping long paths and the Close button. Now 460, as `DiscoveryReviewDialog`; re-shot, both wrap and fit.
- Still open: steps 1, 2, 3, 5, 6 (need a staged Game Pass id, a new loader, a moved library, a restart after Skip, a running game). `LibraryCheckFixed` / `LibraryCheckUndo` / `LibraryCheckClean` not walked: no quiet fix and no clean state on this library.
- **Step 1, quiet fix with Undo, PASS (same night).** Staged Game Pass Skyrim with Steam id 489830 through `RegistryStore.Update`, pressed Check my library: `LibraryCheckFixed` read "626 corrected 1 game: The Elder Scrolls V: Skyrim Special Edition launches through the Xbox app.", the registry lost the Steam id, one `games.json.bak-library-check-<UTC>` was written. `LibraryCheckUndo` put 489830 back, the line left, and the log turned the fix into a skip; a second Check my library did NOT re-apply it. `games.json` restored byte-identical afterwards; the smoke's log and backup moved aside. The hand-edit-then-Undo refusal is still unwalked.

## EA app covers (Steam poster by content id)

An EA app game takes the same game's Steam poster: the manifest entry that names its EA content id also names its
Steam app id, and the Steam library capsule is the real 2:3 box art. No crop of the EA app's landscape key art.

- [x] Walked 2026-12-10 on Neb: Madden NFL 27 (content id 16425895 → Steam 3940610) and EA SPORTS College Football 27
  (16425899 → 4032350) fetched `covers\3940610.jpg` and `covers\4032350.jpg` on launch and render as their box posters
  in Jump back in.
- [ ] An EA game whose manifest entry has no Steam id keeps its placeholder.
- [ ] An unmanaged EA install in the discovery lane shows the poster once it has been fetched.

## Damaged state files are set aside, never saved over (#458)

Core tests cover every store (`DamagedFilesTests`). The live steps still to walk, on a throwaway game, never a real library:

- [ ] Replace the game's `metadata.json` with `{"broken` and open the game in 626. Expected: the status line reads
  "626 found a damaged metadata.json and set it aside as metadata.json.corrupt-<UTC>. It starts fresh; the old copy is
  kept.", the `.corrupt-` file holds `{"broken`, and `app-errors.log` has a `damaged-file` line with the full path.
- [ ] Hold `metadata.json` open with no sharing (PowerShell `[IO.File]::Open(..., 'Open', 'Read', 'None')`) and refresh.
  Expected: "626 couldn't read metadata.json, so it won't save over it until it can." Matching a mod to Nexus fails
  with that sentence and leaves the file unchanged. Close the handle, refresh, and saves work again.

## Game Pass Skyrim base files (fix/gamepass-skyrim-base-files)

Read-only on the real install; turns nothing off.

1. Open Game Pass Skyrim SE in 626 (or `list_mods` on a Release MCP rebuilt from this branch).
2. Expected: `MarketplaceTextures`, `Video` and `ShaderCache` read as the game's own (locked like `Skyrim.esm`), not as a
   mod or a library.
3. Turning any of the three off refuses with "… is part of the game, so 626 won't turn it off." Disable all and Play
   vanilla leave all three in place.

## Missing-master chip after the game switches the plugin off (fix/missing-master-after-game-turns-off)

Use a throwaway plugin on Game Pass Skyrim SE. Don't touch the real masters.

1. Drop a test plugin into Data that names a master that isn't there, and turn it on in 626.
2. Expected before launch: `StateChip.missing-master` reads "… The game will switch <plugin> off when it starts."
3. Launch the game to the main menu and quit. The game drops the `*` from the plugin's line in Plugins.txt.
4. Expected after: the chip is still there and reads "<plugin> needs <master>, which isn't turned on, so the game switched
   <plugin> off."
5. Remove the test plugin. The chip clears.

## A failed Safe Clear undo says so (fix/l2-pr5-saves)

Core tests cover the returned failure and the lock (`RestoreFailureTests`); the dialogs are App-only. Use a throwaway game, never a real library.

1. Safe Clear the game to vanilla, then tamper with the restore point: change one byte of a file under `restore-points\<timestamp>\games\<id>\vanilla-moved\` (same size).
2. Settings > restore points > Restore, confirm. Expected: a "Restore failed" dialog reading "626 couldn't finish restoring your setup: Restore checksum mismatch on ... Some of it may already be back. Nothing in the restore point was changed, so you can try restoring it again." The window does not just freeze and thaw.
3. Make a second throwaway clear, leave `safe-clear.lock` naming it (or kill 626 mid-reset), tamper the same way, and relaunch. Expected: the "A reset didn't finish" prompt, Restore, then the same "Restore failed" dialog, and after OK the library loads.
4. Repair the tampered file (or make a clean interrupted reset), relaunch, Restore. Expected: the restore succeeds and `safe-clear.lock` is gone. Relaunch again: no prompt.

## ICU on for the App, cultures pinned to en-US (feat/l3a-icu-on)

The App now runs with ICU and `Program.PinCultures` sets both cultures to `en-US` at startup. A Debug build started and
closed cleanly on Neb on 2026-12-14, and a scratch program proved the pin from a Thai culture. The packaged builds were
not run. Don't change the Windows region to test this.

1. Install the Velopack build. Expected: it starts, the library shows, and `%LOCALAPPDATA%\ModManagerBuilder\app-errors.log`
   gains no `language` entry.
2. Start the Store build. Expected: the same.
3. Open a game whose Saves dialog lists a snapshot or an installed save mod. Expected: the time reads in 12-hour form
   (`12/14/2026 5:05 PM`), not 24-hour (`12/14/2026 17:05`). This change is accepted.
4. On a throwaway game, interrupt a restore so the next start shows the interrupted-restore notice. Expected: its time is in the same 12-hour
   form.

## The language bootstrap (L3b)

1. The Velopack build and the Store build each start with no `language` key, with `"en-US"`, with `"de-DE"` and with `"xx-garbage"`. Expected: the App starts and reads English every time, and `app-errors.log` gains no `language` entry.
2. On the Store build, run once with `"de-DE"`, then remove the key and run again. Expected: English both times, and the App starts both times (L1 trap 3 is not hit: a packaged override is sticky, and the bootstrap overwrites it with a named tag on every launch).

## Settings in Loc (L3c)

Every English string in Settings now reads from the App's table. A Debug and a Release build walked equal to
`dist/l3c-walk/expected.txt` on Neb on 2026-12-14. The one accepted difference from the pre-L3c walk is the About credits:
single spaces between the names, and the `CreditsText` AutomationId. The packaged builds and the write flows were not run.

1. Install the Velopack build, start it and run `pwsh scripts/walk-settings-text.ps1 -Out <file>` with the library shown.
   Expected: the file equals `expected.txt` line for line. The restore-point and leftover rows depend on the machine, so
   compare those two groups by shape, not by name.
2. Start the Store build and run the same walk. Expected: the same result, and `app-errors.log` gains no `loc` entry.
3. The write flows below are pinned by the conversion ledger only. No test presses them, so a human reads the status text.
   Use a throwaway setup, never a real library. Expected for each: the same words as before L3c.
   - Archive: Back up everything, then Look inside a backup on the file just made.
   - Restore: Restore a throwaway restore point, then Delete another.
   - Hold: in Look inside a backup, the per-game hold box (`ArchiveHold.<gameId>`) and its Hold button, then the status line.
   - Leftover Remove: Remove on a throwaway leftover folder reads the confirm dialog, then its status line.
4. Counts. Settings holds plural families in the archive status (backed up, kept, confirm overwrite, left-out files, sign-in
   files left out) and the leftover rows (detail line, Remove confirm "Deletes N file(s) permanently"). Where a throwaway
   setup can reach them, read each at 0, 1, 2 and 21. Expected: "1 game" and "2 games", "1 file" and "2 files" (except the
   backed-up file count, below), never
   "1 games" and never a raw key such as `Settings_...`. `Settings_FileCount` reads "files" in both forms by design (it is a counted phrase,
   not a sentence).

## Nine small dialogs in Loc (L5, item 5)

None of these nine opens read-only, so the proof is the conversion ledger plus the English pins, and no walk was run. When you next
open each one, read it against the words below. Expected: the same words as before, never a raw key such as `CharacterEdit_...`.

- Character edit (save editor, Edit on a character): the intro line reads `Editing "<name>", currently Lv <n>.` (with `— <class>` after the
  name when a class is set), and the level line under the stats reads `→ Level <n> (recomputed from stats)` and follows the stat boxes.
- Discovery review (adopt what's already installed): the Adopt button counts live ("Adopt 1 mod", "Adopt 2 mods", "Adopt 1 loader");
  a download-only sweep reads "Mods you've downloaded" with its blurb and shows "Install N download(s)". Each row's checkbox name reads "Approve <headline>".
- Framework install: the headline reads `<framework> — install at game root?`, the byline `by <author>  ·  <url>`, and a replace warning reads
  `N existing file(s) will be replaced and backed up to ...`.
- Framework unrecognized nudge: title, both paragraphs and the three buttons (Continue as mod, Open feedback link, Cancel) read as before.
- Identify review: "Apply N change(s)" counts live; rows read `<query> → <name> · by <author>` or `<query> — no confident match`; a loaders-only
  run shows the loaders blurb, the same one Discovery review shows.
- INI editor: Save, then Restore previous, then Save on a throwaway INI. The status bar reads "Saved <file>. Previous version kept in INI history.",
  "Loaded previous version of <file> — hit Save to commit." and, with no history, "No previous version of <file> to restore."
- Library check: each finding row keeps its Apply, Skip and Remove from 626 buttons and their per-game names (`Apply <game>` and so on); the
  Remove confirmation reads "Remove <game> from 626? Your mod files stay on disk."; Apply all and Close keep their names.
- Manual match: the intro line reads `Pick a Nexus or CurseForge mod page for "<name>".`; the URL box shows its header and placeholder.
- New theme: Copy prompt reads "Prompt copied — paste it into any AI chat, then bring the JSON back here."; importing a low-contrast theme reads
  "Theme imported. Readability heads-up: ..." with " (+N more pair(s))" when more than one pair warns, and "pair" for exactly 1 more.

## Eleven more surfaces in Loc (L5, item 6)

Profiles and the Updates directory open read-only and were walked before and after (byte-identical). The other nine open only from a write
flow, an update or the network, so their proof is the conversion ledger plus the English pins, and no walk was run. When you next open each
one, read it against the words below. Expected: the same words as before, never a raw key such as `NexusCatalog_...`.

- Nexus catalog dialog: the status line reads "Search Nexus for <game> mods.", then "Loading <game> mods…" (or "searching…" with a query), then
  "No results for '<query>'." or "No Nexus mods found for <game>."; each row shows "♥ <n>" for endorsements.
- Nexus mod detail: by-line reads "by <author>  ·  uploaded by <uploader>" (or "Uploaded by <uploader>"), the meta line "v<version>  ·  Updated <date>",
  the counts "♥ <n>" and "↓ <n>", and the toggles "♥ Endorse"/"♥ Endorsed" and "Track"/"Tracked". A failed endorse or track reads "... Nothing changed."
- Patch Day dialog: the sentence and the three buttons come from the chip (Core), unchanged; "Not now" keeps its name.
- Profiles dialog: saving a profile reads "Saved '<name>'.", loading "Loaded '<name>'.", deleting "Deleted '<name>'.", an empty name "Enter a name first."
  (the empty and idle states were walked; the actions were not pressed).
- Safe Clear (never opened by a walk): the title, eyebrow, three controls and the two buttons read as before; after a clear the primary button reads "Done"
  and the danger fill still holds on hover and press.
- Save offer: title "No <mode> characters yet"; one source reads "Copy your <type> save over? <name>, level <n>, and <k> more comes with it ..." (a save with 2 or
  more characters says "come"); several sources show one radio each, "<type>: <who>, last played <date>"; the acknowledgment line names the type.
- Tool configure: the display name box, "Runnable" box, saves checkbox and "Open install folder" link read as before.
- Update mods: the header reads "Will also install N new file(s):" and hides with no new files.
- Vortex takeover: the body reads `"<mod>" lives in a folder Vortex used to deploy. Take it over so you can manage it here?`
- Hint bar: with a hint up, the dismiss button is named "Got it, hide this tip" and the guide link "Learn more in the guide" (UIA names).
- Tools panel (not walkable): the TOOLS, LOADERS and FRAMEWORKS labels; chip tooltips; "Configure…"; the empty hint "No tools yet. Drop a zip to install, or click +."; a loader chip reads "Launch via <name>" with its tooltip; the framework "How to use <name>" tip with "Docs: <url>"; the remove confirm "Remove <name>?" with "Remove it" and "Keep it"; the settings-file picker "Edit which settings file in <name>?" with "Open" and "Cancel". Read as before.
- Nexus catalog view (not walkable, opening it calls Nexus): the title reads "BROWSE NEXUS — <GAME>", the search box "Search mods…", the sort list (Most endorsed, Most downloaded, Recently updated, Recently added) and "All categories"; the count reads "20 of 1,234"; a card reads "by <author>", "♥ n", "↓ n", "<category>  ·  v1.2  ·  Updated Mon d, yyyy", and the chips "Update available", "Installed" and "♥ Endorsed" with their tooltips; "Get" and "Load more" (reads "Loading…" while fetching); the empty lines read "No results for '<query>'.", "No <category> mods found for <game>." and "No Nexus mods found for <game>.".
- Game setup dialog (not walkable, it edits a game's registration): the eyebrow "GAME // SETUP", title "Setup", the rows "Mods found" (reads "None.", "1 mod." or "N mods."), "Loaded by", "Living in", "Set to look in" ("None declared." or paths with "(added by the launcher, not declared)", "(corrected from X by the game's definition)" and "(this folder doesn't exist)"); "Edit setup…" opens the fields Game name, Game folder ("Browse…"), Engine, Mod folder (a game with 3 locations reads "... this game has 3; pick one to edit"), File extensions, Grouping rule, Steam App ID, Required launcher. An edit shows "Saving will:" with lines "update the game name" or "lock in your mod folder, so future definition updates leave it alone", and "Also worth knowing:". Buttons Save and Close. Read as before, never a raw key such as `GameSetup_...`.
- Add a game dialog (not walkable, it registers a game): the eyebrow "LIBRARY // ADD GAME", title "Add a game", "Quick add from Steam" with its sentence, the filter box "Filter detected games…" and its tooltip, "No installed Steam games detected.", "Set up (engine not detected)" with "Set up" buttons, the curated picker "Curated game (optional)", the expanders "Add with AI" ("Copy prompt", "Apply definition", status "Prompt copied — run it in your agent, then paste the JSON back here." and "Profile applied. OK <label> ...") and "Batch from Steam (multiple games)" ("Copy batch prompt", "Apply all", rows "READY  <name>", "SKIPPED  <name>", "NEEDS FOLDER  <name>", status "N of M ready to register. Click Add to commit; cancel to abandon."), then "Or add one manually" with Game name, Engine ("Select engine…"), "Auto-detected from the game folder — change if it's wrong.", "Can't find the engine? Request this game", Game folder with "Browse", Mod folder, Steam App ID, Save root, Save subfolder, Required launcher, and the error "Name, game folder, and engine are required.". Checking Steam games reads "Adding: <names>" and the button "Add 1 game" or "Add N games"; unchecked it reads "Add". Buttons "Add" and "Cancel". Read as before, never a raw key such as `AddGame_...`.
- Saves dialog (not walkable, it reads the active game's save tree and its buttons restore, reset and remove saves): the eyebrow "SAVES // SNAPSHOT-GUARDED", title "Save snapshots", Save folder with "Change…" and the Explorer button tooltip, "Label (optional)" with "Back up now", "Move to another PC…" and "Bring a save in…" with their tooltips, "Auto-backup before launch" with "keep", the lists "Save files" ("Clone to…" menu: "Clone to <type>", "Replace <type> (snapshots first)", "No other save types"), "Worlds" (a row reads "Last played yyyy-MM-dd HH:mm  ·  N files  ·  <id>" with Rename, Duplicate, Share…, Back up, Restore…), "Characters" ("MADE WITH MODS", "Lv N  ·  N runes  ·  <class>", Edit), "Installed save mods" ("Reset", the remove icon) and "Snapshots" (a row reads "auto · <label>" or "(unlabeled)", "Restore one type", "Restore", delete). Confirms: "Replace your saves with this snapshot?" with "Replace" and "Cancel", "Delete this snapshot?" with "Delete it", "Replace this game's saves?" with "Replace my saves". Status lines read "Set a save folder first.", "Snapshot saved: <file>", "Packed N files (size) and N mods.", "1 sign-in file was left out ...". Read as before, never a raw key such as `Saves_...` or `SavesDialog...`.
- Main window (the library walk is byte-identical before and after; the game view, dialogs and menus are not walked): in a game view the title bar reads "Home", the game picker ("Active game", tooltip "Switch game"), "Game options" with its flyout (Find mods in browser, Identify my mods…, Re-detect launchers & frameworks, Advanced, Check setup…, Help and guide, Remove this game…), "+ Game", the Launch menu ("Play vanilla (no mods)" or "Play modded (restore mods)" with "Bring my mods back (don't launch)", or "No launch options for this game"); the mod toolbar reads + Add mods, Enable all, Disable all, Profiles, Saves, Reorder, "↻ Refresh", the SHOW segments All/MP/SP with tooltips, "Filter mods…", GROUP BY and THEME; a row's chips (MP badge flyout "Mark MP-safe"…, "readme", "config", "INI", "path", "uninstall") keep their tooltips; the chip glossary reads "What do these mean?" with its 14 rows; dialogs: "Uninstall mod?" / "Uninstall family?", "Remove game?", "Enable mods on <game>?", "Managed by <TOOL>", the interrupted-restore notice ("A restore didn't finish", "Got it", "Remind me next time"), the Launch options and Config cockpit dialogs, and the drag captions ("Install to <game>").

## Layout in every language (L7)

The lane measures what it can open read-only. These changes are built and were never seen rendered. Expected for the lane: exit 0.

- Run the lane. Close 626, then `pwsh scripts/measure-layout.ps1 -Out <new folder>`. Expected: exit 0, `no new findings`, 48 reports (4 cultures x 2 sizes x 6 surfaces). Rule: `.claude/rules/layout-lane.md`.
- State strip: the chips sit in a `WrapPanel`. Open a game with many chips in a narrow window. Expected: the chips wrap to a second line and none runs off the window. On one line it looks as before.
- Saves dialog (not walkable): the world rows are two lines in English now, even when they fit, with the actions on their own line. Check a save at 100% and 125% display scale. Expected: the buttons never overlap the next row. In Russian the five buttons wrap.
- Saves dialog: the save-offer notice wraps inside the dialog.
- Chip glossary ("What do these mean?"): each row is a pill and a sentence. Expected: the sentence wraps inside the dialog and never runs past its edge.
- Vortex takeover banner in Russian: "Взять управление папкой на себя" is the closest fit, with about 8 DIPs to spare. Expected: the button text is whole. Needs a Vortex-managed game.
- Add a game dialog: a Steam row with a long name is two lines tall. Expected: the list scrolls and no name is cut.
- Updates view in Russian at 1024x700: the file list wraps. Expected: no file name is trimmed.
- Chinese: Han text in the UI font and in the mono face draws with `Microsoft YaHei UI`. Expected: no empty boxes.

## Switch the language live (L8a)

The switch builds a new window and retires the old one. The scripts drive the real App and restore `app-settings.json` and
`games.json` afterwards. Close 626 first. Expected for both: exit 0. Rule: `.claude/rules/language-switch.md`.

- `pwsh scripts/smoke-language-switch.ps1 -Exe <Debug exe, built with -p:Version=0.31.0> -Out <new folder>`, then again with
  `-Extended`. Expected: every line PASS (the chip carry may SKIP when no chip is as severe as the lead).
- The layout lane through the picker. Run `pwsh scripts/measure-layout.ps1 -Out <folder A>`, then
  `pwsh scripts/measure-layout.ps1 -Out <folder B> -SwitchFrom en-US -ParityWith <folder A>`. Expected: exit 0, no parity difference.
- Not scripted, check by hand: the window does not visibly jump on a switch. The screen reader reads each language name in its own
  language. The picker greys out while a long operation runs (Busy). A game with two equal-severity chips keeps the expanded chip.
  The failure arms (a constructor throw, an `Activate` throw) have no fault hook.


## Desktop icons and the mod626: link (outside activation, slices 1 and 2)

Run on 2026-12-29 against a Debug 0.32.0 build on Neb. Script: `pwsh scripts/smoke-desktop-icons.ps1` (close 626 first;
it refuses to run while `ModManager.App` runs). Build the Debug App with `-p:Version=0.32.0` and the Debug Mcp before it. It
compiles a stub exe, registers a throwaway "Icon Smoke Fixture" game with three inert paks through the agent tool, points
`HKCU\Software\Classes\mod626` at the Debug exe, and starts real links the way the shell does. It backs up and restores
`games.json`, `app-settings.json`, `launch-log.json` and the registry key byte for byte. Results: **10 verified, 4 require a
human.**

| Case | Result |
|---|---|
| Cold, modded to vanilla | Pass. No window, 626 exited in 9 s, stash names all 3 mods, 3 held, one stub started. |
| Cold, vanilla to modded | Pass. No window, stash gone, 3 mods back, one stub started. |
| Cold, game already running | Pass. Window with `ActivationNotice` "Icon Smoke Fixture is running. Nothing changed..." Nothing moved. |
| Cold, unknown game id | Pass. Window with `Activation_UnknownGame`. Nothing moved. |
| Cold, hostile link `mod626://play/..%2F..?mode=modded` | Pass. Window with `Activation_UnreadableLink`, "unreadable activation" logged. Nothing moved. |
| Cold, double click (two links 200 ms apart) | Pass after a fix, see below. One step-aside, stash names 3, one stub, the second click finds the game running. |
| Icon files (`Start-Process x.url`, vanilla then modded) | Pass. Same result as the link, no window, mods away then back. |
| Ban-risk fixture, not acknowledged | Pass. Window opens to the game view, "Enable mods on Icon Smoke Fixture?" shows, Cancel leaves the stash and mods as they were, no game starts. The fixture names a game the compiled floor marks high risk (`manifestId` `madden-nfl-27`, in its own games.json entry), so no real game, the shipped catalog or the feed cache is touched. |
| Warm, close to tray off | Pass. The open 626 ran it, no second process stays, a minimized window stayed minimized, no notice. |
| Warm, close to tray on, hidden in the tray | Pass. The same 626 ran it, window stayed hidden, no second process stays. |

**Bug found and fixed by this run.** On a double click the second link reached the first 626 while its first load was still
running. The router read the busy view-model and refused it with "Something else is still running.", and that notice's open
dialog then held the one-at-a-time lock, so the first link did nothing until someone clicked OK. Evidence from the failing
run: window titled `WinUI Desktop` up after 75 s, 3 mods live, no stash, no stub, UIA tree holding `ActivationNotice` with the
busy sentence; after clicking OK the step-aside ran. Fix: `LoadHiddenAsync` completes `FirstLoadDone` in a `finally`, and
`ActivationRouter.RunAsync` awaits `FirstLoadDone` before it routes (counted in `InFlight`). Now the second link waits, then finds the game running. The fix
has no unit test (App layer); this case is its test.

**Human steps.** These need an install this machine should not make.

1. Not run here: the Make desktop icons dialog writing real files. Open a game, Launch menu, "Make desktop icons", tick the
   vanilla box, Make. Expected: two `.url` files on the Desktop with the game's icon. Double click each. Expected: the game
   starts in that mode with no 626 window.
2. Velopack round trip. Pack: `pwsh scripts/build-velopack-release.ps1 -Version 0.32.1-test`. `Setup.exe` lands in
   `dist/release/`. Install it into Windows Sandbox or a test account, never into Este's account (the Velopack pack id is
   frozen and the install tree holds the vault). The install hook writes the key. Run
   `reg query HKCU\Software\Classes\mod626\shell\open\command`. Expected: the default value is
   `"<install>\current\ModManager.App.exe" "%1"`. Then uninstall. Expected: `reg query HKCU\Software\Classes\mod626` says the
   key was not found. Repeat with a foreign key: before the uninstall, run
   `reg add HKCU\Software\Classes\mod626\shell\open\command /ve /d "\"C:\Other\other.exe\" \"%1\"" /f`, then uninstall.
   Expected: the key stays, because it does not start 626. Remove it afterwards with
   `reg delete HKCU\Software\Classes\mod626 /f`.
3. Store build. Build the sealed package: `dotnet build src/ModManager.App/ModManager.App.csproj -c Store -p:Platform=x64 -p:Version=0.32.0.0`.
   It writes `src/ModManager.App/AppPackages/.../ModManager.App_<v>_x64_Store.msixbundle`; see `docs/release-msstore.md` (line 35 and
   the sideload note near line 181). Sideload it: trust a self-signed cert, or run the `Add-AppDevPackage.ps1` in the `..._Test`
   folder beside the bundle. Press Win+R and paste `mod626://play/<game id>?mode=modded` (Win+R takes the URL itself; `start`
   is a cmd command). Expected: the game's launch target starts, or the log shows the request:
   `%LOCALAPPDATA%\Packages\<package family>\LocalCache\Local\ModManagerBuilder\app-errors.log` gains an `activation` line.
   Then run `reg query HKCU\Software\Classes\mod626`. Expected: key not found, because a packaged app's HKCU writes land in a
   virtual hive.
4. Not scriptable: the tray icon's Quit. The run closes a tray 626 by relaunching it, turning close to tray off in Settings and
   closing the window instead.
