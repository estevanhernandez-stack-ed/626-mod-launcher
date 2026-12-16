# Roadmap

Drafted 2026-12-12 for #457. It replaces `docs/2026-08-05-backlog.md`, which is retired: 46 of its 50 items
shipped. **Status: ratified by Este 2026-12-12; Now refreshed 2026-12-13 (localization, awaiting rulings).** Every Now item has a GitHub issue or a dashboard task. Edit this file in
place as items ship or the order changes. Don't write a second, dated roadmap beside it.

Sizes run from `XS` to `L`. "Task" means a 626 dashboard task on this project.

## Where these came from

- **Task meditation** on the open dashboard tasks and the old backlog's leftovers (A17, E1, E2 carried; C4
  finished; B3 stays dropped).
- **Cross-pollination** across the portfolio's decisions. RoRoRo is the sibling to learn from: same stack, and it
  just built a release gate, a support kit, a known-issues feed and damaged-file salvage.
- **Radar** (`.vibe-iterate/`): the competitors' recent releases and the version gaps on our packages. Vortex ships
  monthly. Mod Organizer 2 and the Nexus Mods App have gone quiet.
- **Este**, directly: desktop icons for modded games.

## Shipped from the first Now

All five shipped 2026-12-12 and 2026-12-13: damaged per-game files set aside (#458, PR #462), Game Pass Skyrim base
files (#463), the missing-master chip (#464), v0.31.0 with `verify-published.ps1` (#459, #465), and the Store listing
in German, Russian and Simplified Chinese (#460, published as submission 1152921505702694595).

## Now: localize the app's UI

Refreshed 2026-12-13. **Status: draft, awaiting Este's rulings (end of file).** The listing speaks four languages;
the app speaks one. Every translated description says so, which is honest but a promise to keep. RoRoRo already made
this trip on the same platform family and paid for most of the mistakes. The research, with commits and counts, is
`docs/superpowers/research/2026-12-13-localization-lessons-from-rororo.md`. 626 starts from zero: no `.resw`, no
`x:Uid`, ~570 XAML literals, ~660 in App C# and ~470 in Core. The order below follows RoRoRo's rework, not its
original plan.

L1. **Prove the shape before touching a string.** Done 2026-12-13
    Restart and live switching both work on the unpackaged, Velopack-published and packaged Store builds. Four traps
    went into L3 and L8: the Store manifest declares a language from a single `.resw`; the packaged override is sticky
    and the WinAppSDK getter hides it; clearing it through the WinAppSDK API crashes the packaged app; and the publish
    trims WinUI's own languages. Write-up: `docs/superpowers/research/2026-12-13-l1-localization-spike.md`.
L2. **Core stops writing sentences.** `L`
    Spec: `docs/superpowers/specs/2026-12-13-l2-core-text-design.md`. Core asks a `.resx` table (`CoreText`) for
    every sentence by key instead of writing English literals; the process's UI culture picks the language, so the
    agent tool pins invariant and stays English from the same file, and user-facing exception messages localize
    with the key kept for an English log. Chosen over RoRoRo's kind-plus-data after the survey: every Core string
    the agent reads is also UI, and ~107 thrown messages are UI copy. ~380 strings in 88 files, eight PRs by
    surface, a fence that bans prose by shape (RoRoRo's name-based fence let seven composers slip), and the English
    byte-identical throughout.
    PR 1 (foundation, the state strip, Patch Day, Known Good, broken-mod logs):
    `docs/superpowers/plans/2026-12-13-l2-pr1-core-text-foundation.md`. The fence's real size is larger than the
    survey: it counted 1143 lines in 125 files on day one (shape-based, so it also counts text nobody sees), 1080 in
    121 after PR 1. Each surface PR moves its user-facing sentences to the table and marks the rest `// not-prose`
    with a reason, so budget triage on top of the ~380 moves. Left for the surface PRs and L6: details that join whole
    sentences with a space in code, fallback nouns ("This game", "Your loader") spliced into a sentence, callers that
    still pass English fragments as arguments ("12 mods and 79 save files"), and lists joined in code ("A, B and C").
    PR 2 split into 2a (refusals) and 2b (intake: `DirectInject`, `Scanner`, `DropRouter`). 2a,
    `docs/superpowers/plans/2026-12-13-l2-pr2a-refusals.md`: typed exceptions keep their base type through `ICoreText`,
    a conversion ledger proves each moved literal reads the same from the table, twelve surfaces converted, and restore
    points and the agent audit write English whatever the UI language. The fence stands at 985 lines in 110 files.
    Left for PR 3: audit records that still store a composed English sentence instead of kind and data.
    2b, `docs/superpowers/plans/2026-12-13-l2-pr2b-intake.md`: intake's refusals, toggle failures and outcome reasons
    read the table, embedded failures stay English on disk through `CoreTextArg.MessageOf`, and skip reasons became
    named constants. `Scanner.cs` is off the fence. The fence stands at 875 lines in 105 files.
    PR 3 split into 3a (persisted) and 3b (display-only). 3a, `docs/superpowers/plans/2026-12-13-l2-pr3a-persisted.md`:
    restore-point reasons and Patch Day's stored error keep a key beside their English (`StoredText`), old manifests
    still read by their English, and the off-boarding sheet reads the table. The fence stands at 747 lines in 103
    files.
    3b, `docs/superpowers/plans/2026-12-13-l2-pr3b-display.md`: Safe Clear's pre-flight and summary, restore, kind
    restore, prune, replay and overlay reasons, the restore journal and vanilla launch read the table, and the
    constants that carried sentences became properties. The fence stands at 639 lines in 95 files.
    PR 4, `docs/superpowers/plans/2026-12-13-l2-pr4-discovery.md`: the game-shape notes, stale-loader warning,
    adoption review, name search and Identify's run report read the table, with real plural families in place of
    the inline "s". The fence stands at 573 lines in 89 files.
    PR 5, `docs/superpowers/plans/2026-12-13-l2-pr5-saves.md`: the Saves dialog and the save editor read the table, and
    the Safe Clear undo restore that failed silently now returns and shows its failure, and a finished recovery stops
    the "A reset didn't finish" prompt from returning. The fence stands at 486 lines in 79 files.
    PR 6, `docs/superpowers/plans/2026-12-14-l2-pr6-frameworks.md`: framework chips and tooltips, loader rows and
    confirms, the UE4SS built-in rows, the load-order statuses and the Plugins.txt refusals read the table; MpCompat
    and ManifestValidator are marked as never-shown text, and PR 7 is re-cut into 7a/7b/7c. The fence stands at 334
    lines in 59 files.
    PR 7a, `docs/superpowers/plans/2026-12-14-l2-pr7a-registration.md`: registration changes, the repair-save outcome,
    engine labels, pasted game definitions, the data-folder move and its journal, the persistence refusals and the
    damaged-file notice read the table. The fence stands at 244 lines in 50 files.
    PR 7b, `docs/superpowers/plans/2026-12-14-l2-pr7b-launch.md`: the Launch options dialog, the launch status line,
    the launch check's summary and the busy-operation refusal read the table; launch-target labels stay marked data.
    The fence stands at 203 lines in 41 files.
    PR 7c, `docs/superpowers/plans/2026-12-14-l2-pr7c-profiles.md`: the profile report, the restore summary, save
    bundles, the held backup, the personal-data notice, the contrast warning, the bulk snapshot, the tool registry and
    the archive reader read the table. The fence stands at 147 lines in 31 files.
    PR 8a, `docs/superpowers/plans/2026-12-14-l2-pr8a-mod-rows.md`: the tree text, the library and loose-root row
    descriptions, the "Detected" line and the base-game-file refusal read the table. The fence stands at 101 lines in
    26 files.
    PR 8b, `docs/superpowers/plans/2026-12-14-l2-pr8b-library-check.md`: the browse door, the empty mod list, the
    needs-a-framework dialog, the first-run hints, the CurseForge failure and the library check read the table. The
    fence stands at 50 lines in 20 files.
    Closing sweep, `docs/superpowers/plans/2026-12-14-l2-closing-sweep.md`: the last 50 segments were data and got
    markers. The fence stands at 0 lines in 0 files, so a new English sentence in Core fails the day it is written.
    L2's Core work is done; L3 is next.
L3. **The mechanism and its fences, on one surface.** `M`
    `x:Uid` + `Strings/en-US/Resources.resw`, a `Loc` helper over `ResourceLoader` for code, CLDR plurals (port
    RoRoRo's `Plurals.cs`), and the culture bootstrap from L1: 626 stores the language in `app-settings.json`
    and applies it in `Program.Main` on every launch, through `Windows.Globalization` when packaged and the WinAppSDK
    API when not, never throwing at startup. The manifest's languages are pinned instead of `x-generate`, and a test
    reads the built manifest. The fences land in the same PR, each with a vacuity floor:
    - every key in every culture, with cultures read from disk;
    - no raw prose in XAML display attributes;
    - the same format tokens in each translation;
    - every plural category present;
    - product nouns kept English.
    Convert one surface (Settings) end to end as the reference.
    Turn `InvariantGlobalization` off for `ModManager.App` first. `Directory.Build.props` has set it on for every
    project since the scaffold, and under it `new CultureInfo("de-DE")` throws, so Core's text could never leave
    English and setting the culture at startup would crash. Windows supplies ICU; check the Store and Velopack builds
    still start. The agent tool pins invariant and can keep it on. ICU also turns culture-sensitive comparisons
    linguistic where they are ordinal today (`PopularGames` CurrentCultureIgnoreCase, `StartsWith`/`EndsWith` with a
    string and no comparer in `ModSiteUrl`, `PathGate`, `SaveModInstaller`, `Scanner`, `ToolDetector`, `Ue4ssManifest`):
    make them `Ordinal` in the same PR.
    L3a, `docs/superpowers/plans/2026-12-14-l3a-icu-on.md`: the App runs ICU with both cultures pinned to `en-US`, and
    the agent tool stays invariant (`GlobalizationModeTests`). 12 comparisons and 6 sorts are `Ordinal`, a zero-width
    file name no longer reads as a folder, and 12 file-name dates are `InvariantCulture`. Three `"g"` time stamps now
    read in 12-hour form. The Velopack and Store builds wait on a smoke.
    L3b, `docs/superpowers/plans/2026-12-14-l3b-mechanism-and-fences.md`: the `language` key, `UiLanguage`, the
    bootstrap (`Program.ApplyLanguage`, both cultures and the MRT override), `Loc` with no caller, an empty
    `Resources.resw`, the manifest pinned to `en-US` with a Store CI check, and the 6 fences. The XAML baseline is 416
    prose-shaped literals in 28 files; `CountAll` counts 570, Settings 77. Settings is done at `CountAll` 5, not at
    fence 1 zero. Five live start cases passed on Neb. The Velopack and Store builds wait on a smoke.
    L3c, `docs/superpowers/plans/2026-12-14-l3c-settings.md`: Settings reads the table. 61 `x:Uid`s (70 keys) and 99 `Settings_`
    code keys. `CountAll` for the file is 0 (the credits are one key with link holes, not 5 literals). The UIA walk reads 130 lines
    and matches in Debug and Release. Both attached-property key forms work live. The App gets 3 more fences (C# prose, key and
    conversion ledger) and `SettingsHasNoEnglishTests`. L3 is done; L4 is next.
L4. **A WinUI writer for Vibe-Lingual.** `M`, cross-repo
    Its master already has the .NET detect arm, the XAML scanner and a `wpf-resx` writer that rewrote RoRoRo's 29 XAML
    files with 7 honest stand-downs. A `winui-resw` writer (emits `x:Uid` and `.resw`) makes 626 its first WinUI
    consumer and does the bulk XAML sweep. If it stalls, the sweep goes by hand from the same scanner inventory.
    L4, `docs/superpowers/specs/2026-12-14-l4-winui-writer-design.md` and Vibe-Lingual's KTD-8 design: the `winui` stack
    and the `winui-resw` writer are built. A dry run on 626 changed nothing and would convert 27 files: 466 rows under 349
    `x:Uid`s, 26 sites staged (all `uid-collision`), 0 key collisions with the `.resw`. Rows plus staged equal `CountAll`,
    which measures 492, on every file. `scripts/apply-xaml-manifest.ps1` turns a manifest into ledger rows and baseline
    lines. Record: `docs/superpowers/research/2026-12-14-l4-winui-dry-run.md`. L4 is done; L5 is next.
L5. **Sweep the rest.** `L`
    XAML through L4, then App C#: view-models, dialogs built in code-behind, `catch` sites, formatters. Count C#
    literals per PR, not just XAML.
L6. **Translate, lint, verify.** `M`
    Port RoRoRo's pipeline (`lint-translations.py`, `translate-cycle.py`, the generator with a `.resw` writer). The
    deterministic lint gates. Translation Verification judges voice, in chunks per language (it timed out on
    RoRoRo's whole catalog at once). Translations land in the same PR as their keys.
    L6a, `docs/superpowers/plans/2026-12-15-l6-translate-lint-verify.md`: the grammar carries. 199 rows closed (162 done,
    37 accepted), in `docs/superpowers/research/2026-12-15-l6-carries.md`. Counted English is plural families, lists and
    sentence joins read their words from the table (`CoreText.List`, `Sentences`), sizes and relative times are keys,
    possessives are whole keys, and a reason that fills "{0}: {1}" carries its own period. Fence 9
    (`ArgumentCountFenceTests`) checks that every `Loc` and `CoreText` call supplies the holes its English value has.
    L6b, the pipeline: `tools/L10n` has five commands (`todo`, `merge`, `export`, `apply`, `generate`) and a runbook at
    `docs/l10n/README.md`. The verifier probe ruled for the Opus fallback in all three cultures, because the Translation
    Verification tool cannot read a local dataset and has no UI-copy rubric, plural handling or `zh` code (it waits on
    translation-verification #13). Fence 8 (`StaleTranslationFenceTests`) fails on a stale translation or a
    hand-edited generated table. L6c to L6e, one culture each, are next.
    L6c, German (`de-DE`): 2,375 keys (1,531 App, 844 Core) in 20 chunks. Sonnet translated 19 chunks and Opus the
    safety-critical Core chunk. Every chunk had an Opus fix pass and an independent Opus verdict review (route opus),
    then one round over the 17 fields a cross-chunk term sweep changed. 15 blockers fixed, all rule 1 or wrong meaning,
    among them "Registry", which German reads as the Windows registry. Log: `docs/l10n/de-DE/review-log.md`. Carried to
    L7: month-first date formats under `de-DE` and two long Nexus sort labels.
    L6d, Russian (`ru-RU`): 2,549 fields (1,612 App, 937 Core) in 18 chunks; Russian plurals take three forms (one, few,
    many). Sonnet translated 17 chunks and Opus the safety-critical Core chunk, each with an Opus fix pass and an
    independent Opus verdict review. Then an Opus pass over 26 `_one` forms (Russian `one` also covers 21 and 31), and a
    final round over the 46 fields the sweeps and fence fixes changed. 31 blockers fixed, all rule 1 or wrong meaning,
    among them three uninstall lines that softened a permanent delete. Log: `docs/l10n/ru-RU/review-log.md`. Carried to
    L7: date formats under `ru-RU` and long chip and button labels.
    L6e, Simplified Chinese (`zh-Hans`): 2,201 fields (1,450 App, 751 Core) in 16 chunks; one plural form (`_other`),
    which must read right at 1. Sonnet translated 15 chunks and Opus the safety-critical Core chunk, each with an Opus
    fix pass and an independent Opus verdict review. The cross-chunk sweeps ran before the verdicts, which found 0
    blockers. The fix passes caught the main risk: «移除» (remove) on actions that delete files for good, now «删除».
    Log: `docs/l10n/zh-Hans/review-log.md`. Carried to L7: date formats under `zh-Hans`. L6 is complete.
L7. **Measure layout in every language.** `M`
    A harness lane that walks each surface with `uia-lib` in each culture and fails on clipped or overflowing text.
    German and Polish clipped all over RoRoRo, and only after translation. Simplified Chinese adds what RoRoRo never
    tested: font fallback and line breaking.
    Done. `scripts/measure-layout.ps1` measures 6 surfaces in 4 cultures at 2 sizes (48 reports) and `L10n layout-check`
    compares them with a baseline. The first run found 87 raw findings: 52 `font`, 18 `outside`, 17 `trimmed`. Layout fixes
    cleared them (a WrapPanel for the state strip and the Saves actions, wrapping rows, `Microsoft YaHei UI` for Han text).
    The final run exits 0: the 16 raw `trimmed` findings are game names on the baseline. 24 surfaces stay unmeasured, with
    reasons (they write files or need sign-in). Rule: `.claude/rules/layout-lane.md`.
L8a. **Switch the language live.** `M`
    Este's ruling: restart is fine during the sweep, live ships before the Store does. Picking a language in Settings
    reloads every open surface in place, the main window, the library and any open dialog, without a restart. It
    reuses the `x:Uid` keys from L3 to L5, so no second sweep. The L7 harness lane runs once per switch, not just once
    per launch. Core's text is translated when it is composed (L2), so a surface that recomputes switches, but a
    one-shot message the App is holding (a status line after an action, an error shown) keeps its language until
    something replaces it. If that is not good enough for the Store, keep the key and arguments beside the message
    (`CoreTextException` already carries them) and recompose on switch. Sized with that cost named.
    Done. The picker in Settings builds a new window in the new culture and retires the old one, with held status lines,
    library findings and the tray recomposed. A failed switch restores the old window and setting. The smoke
    (`scripts/smoke-language-switch.ps1`) and the lane (`measure-layout.ps1 -SwitchFrom`, `-ParityWith`) check it live.
    Known limits: scroll position, an unapplied drag arrangement and the restore size of a maximized window are not
    carried, and disk-derived blocker sentences stay in the pass's language until the next check. Rule:
    `.claude/rules/language-switch.md`.
L8. **Declare the languages and ship.** `S`
    Package manifest languages only once a catalog is complete (and the publish's `TrimWinUiLanguages` keeps the same
    cultures, or WinUI's own control text stays English), a language picker in Settings, localized listing
    screenshots (with #456), and the listing's "the app is in English" line removed per language as each one ships.
    Done in the App. 626 ships en-US, de-DE, ru-RU and zh-Hans: Shipped, the manifest and the trim name the four, and the
    picker shows in Release. WinUI's own folder for Simplified Chinese is zh-CN, so each shipped language carries its WinUI
    folder name, and startup sets Windows' MUI language to it, or WinUI's menus stay in the Windows language.
    `scripts/check-release-languages.ps1` proves both on a Release build. Known limit: WinUI's own strings change on the
    next start after a live switch, not during it. The listing copy and the 0.32.0 Store release follow.

## Next: the next stretch

Ranked. The first three change what a user does every day. The rest close gaps a reviewer or a switcher notices.

6. **Desktop icons that start a game modded or vanilla.** `M` (task)
   Este's idea. A Modded icon, plus an optional Vanilla one. Each puts the game in its own state, whatever state
   it was left in, without the user opening 626. The icon always calls 626 with no window
   (`--play <gameId> --modded|--vanilla`). 626 checks whether the game is running before it touches a file,
   brings mods back or sets them aside through the existing Play paths, launches the game, and exits. It opens a
   window only when it needs the user: a ban-risk acknowledgment, Patch Day, or a broken state. The ban-risk gate
   is never skipped. The Store build needs a `626mod://` link or an execution alias, because its exe path isn't
   stable. Needs a spec.
7. **`nxm://` "Mod Manager Download" handler.** `M-L`
   The main path non-premium Nexus users install by, and the first thing Vortex and MO2 switchers look for. It is a
   front door onto the intake we already have. Check Nexus's app-registration terms first. Register it on both the
   Store and Velopack builds; gotcha from RoRoRo: a Velopack uninstall leaves the registration behind.
8. **Shareable loadouts.** `M`
   Export and import a game's mod set, so the least technical friend in a co-op group can match everyone else
   without DM-ing for help (Easy Game Mods' north star, same builder, same friend group).
9. **Agent write tools in every build, without asking.** `M` (task, backlog E1)
   Este's ruling, 2026-12-12: an agent may use every write tool without a per-session consent prompt. That reverses
   the Store build's read-only cut (2026-10-16 MCP-in-Store spec, section 5) and retires the separate development
   posture. Unchanged: every write goes through the same Core paths and lands in the audit log, and the ban-risk
   acknowledgment stays user-only. An agent can reach that gate, never answer it.
10. **Known-issue notices in the signed game feed.** `M`
   Patch Day knows when a game updated but can't say "this update broke ModEngine2, wait for 2.x." A per-game
   advisory field in `626-game-manifest` says it without a binary release. It's a schema field, a
   `minBinaryVersion` bump, and a strip-chip or Patch Day line. Gotcha: our feed refreshes on a 24 h debounce
   (RoRoRo's runs every 4 h), so notice wording has to match the real clock.
11. **A support kit.** `S`, or `M` with in-app support info
   There are no issue templates, and nothing gathers `app-errors.log`. Add two issue forms (something broke, an
   idea), `docs/support/faq.md` and an incident playbook. Optionally add a "Copy support info" button that strips
   user paths first. Logs and the registry are full of `C:\Users\<name>`, so the zip goes by email and the public
   form takes scrubbed text. Capture the forms from RoRoRo once they're on its master.
12. **Refresh the state strip when Plugins.txt changes outside 626.** `S` (task)
   The game rewrites Plugins.txt at startup and exit, and the strip doesn't notice until the game is reopened in 626.
   Recompute when the window is focused, or watch the file.
13. **Find Game Pass installs in Add game.** `M` (task)
   #453 made a Game Pass folder register correctly. Add game still doesn't discover `XboxGames` installs; they have
   to be added by path.
14. **Package upgrade sweep.** `M`
    Three major versions behind: Velopack 0.0.1298 to 1.2.161 (installer and updates), ModelContextProtocol 1.3.0 to
    2.4.1 (the agent tool), SharpCompress 0.48.1 to 1.0.0 (every intake). Also the Windows App SDK, 2.1.3 to 2.7.2.
    Do one at a time, each behind a full release dry run, and after v0.31.0, not inside it.
15. **REFramework: install from a zip and report its version.** `M` (task, backlog A17)
    It's visible and the old-loader chip shipped, but there's no `KnownFramework` entry or `re-engine` preset. Code
    here, plus data in `626-game-manifest`, plus `NOTICE` (praydog). Remove it through its own install record, the
    way r2modman now uninstalls a loader from its state file.
16. **Install and update from the mod detail view.** `M`
    This is Vortex 2.12's headline feature: install, update or manage a mod from its details pane, with the
    button showing downloaded, installed or update due. Compare it against our Nexus catalog dialog before scoping.
17. **Release smoke lanes.** `M`
    A UI coverage ledger test that fails when a window ships without a row, plus a Velopack Setup lane in Windows
    Sandbox: install, two starts, quiet uninstall, and what it leaves behind. Several automation ids are still
    "not walked on a live tree", and both installed-only surprises so far (MSIX AppData redirection, the Store-build
    Plugins.txt gate) are what an installed lane catches.
18. **A network-disclosure test.** `S`
    Count every outbound call site in source and pin `PRIVACY.md` to the list. Covers added two hosts this week, and
    the privacy page has drifted once already.
19. **Say why a loader didn't load.** `M`
    `LaunchVerifier` reads only a log's write time. Reading the loader's own log (ModEngine2, BepInEx, SKSE, UE4SS)
    for a known failure line turns "the loader did not run" into "ModEngine2 refused: version mismatch." The cost is
    a known-answer fixture per loader.
20. **"New in the feed" badges.** `S`
    Games arrive through the signed feed without anyone noticing. Mark newly supported games, the way r2modman's
    "New" row does.

## Later: bigger bets, or ones that need a ruling first

- **An agent that sees the app.** `L` (task, backlog E2). Connect `ModManager.Mcp` to the UIA harness, so an agent
  can check the window, not just the registry. All four v0.18.x bugs were window-only.
- **Thunderstore for BepInEx games.** `M`. Lethal Company, Content Warning and R.E.P.O. live there, not on Nexus.
- **Screenshot-safe mode.** `S` at capture time, `M` as a user toggle. Mask user paths on screen; #456 (product-page
  screenshots) hits this today.
- **EA covers for games with no Steam listing.** `S`. Try the Microsoft catalog Poster by title.

## Housekeeping

- Reorder position boxes need row automation ids (`LoadOrderPosition.<name>`). `XS` (task)
- #456: recapture the product-page screenshots.
- #100 (launcher readiness sheet on add) and #102 (Safe Clear misses mod-location mods and FromSoft DLLs) are still
  open. Re-check both against the code before ranking them; neither was looked at in this pass.

## Blocked

- **A gallery in the mod detail view.** Nexus's v2 API has no per-mod gallery. Revisit when it does. (task)

## Rulings, 2026-12-12

1. The order stands.
2. Translate the Store listing now, through the publication tools (Now, item 5).
3. `nxm://` and shareable loadouts move up into Next.
4. E1 is decided: the agent writes without asking, in every build. The ban-risk acknowledgment stays user-only
   (Next, item 9).

## Rulings, 2026-12-13

A. **Restart to apply for now, live before the Store ship.** The sweep builds on restart; live switching (L8a) is a
   gate on the localized Store release, not a later nicety.
B. **Wave 1 is German, Russian and Simplified Chinese**, matching the listing, so every listing line saying the app
   is English can come down.
C. **Dates and numbers follow the UI language**, not the region.
D. **The agent tool stays English.** Its ~125 strings are read by agents, and they parse them.
E. **Interleave.** The `S` items from Next (refresh on Plugins.txt change, the network-disclosure test) go between
   the `L` localization PRs.

