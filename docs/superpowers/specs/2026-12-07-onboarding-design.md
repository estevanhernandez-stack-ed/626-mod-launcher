# Onboarding: teach in place, with a guide you can come back to

**Status:** approved in conversation 2026-12-07, written spec pending review.
**Dashboard task:** task-1782943892661-vx5kf9paz.
**Decisions:** yT3whydbi4IXALn8a9fr (teach in place), PyfQ6ja9guvMQ5rwiSD0 (docs in the repo, 626labs.dev later).

## The problem

A person who installs 626 from the Microsoft Store and has never modded a game opens it and gets no
first-run guidance at all. Most land on a Library listing the games 626 found on their PC with a `+ Add`
on each, and nothing says what that list is. The written help, `GETTING-STARTED.md`, is 49 lines aimed at
the portable build: it opens with SmartScreen, describes All / MP / SP, and ends with "Tell Este". It never
mentions the Store build, which is now how most people get the app.

What already works and stays: `ModListEmptyState.MessageFor` (Core) says what is true and what to press in
every empty mod-list case, and the mod list's `?` glossary explains the chips.

## Audience and success

- **For:** a Store user who has never modded. The `ux-new-modder` reviewer stands in for them.
- **Success:** they get from install to a modded game without leaving the app, are never left wondering
  whether something was deleted or whether they will be banned, and can find answers later in one click.
- **Never:** a tour, a modal, or anything that blocks the window. Every hint can be dismissed and brought back.

## What the user sees

### The Library, first open

Above the found-games list, while no game is managed yet:

> 626 found these games on your PC. Add one to start managing its mods.

The existing "Your library is empty" panel (nothing managed and nothing found) is unchanged.

### The empty mod list

The current sentence stays ("No mods here yet. Drop a mod archive on this window, or use + Add mods.").
Under it, a link: **Where do mods come from?**, opening `your-first-mod.md`. It appears only in the
`totalRows == 0` case, never under a filter-empty message.

### Hints

One-time lines, each with **Got it** (dismisses it for good) and, where useful, a guide link.

| Id | Shows when | Sentence | Guide page |
|---|---|---|---|
| `library-found-games` | Library: found games > 0 and managed games == 0 | 626 found these games on your PC. Add one to start managing its mods. | `adding-a-game.md` |
| `ban-risk` | Main window: the game-state strip carries the ban-risk chip | This game has anti-cheat. 626 asks before turning mods on here, and never decides for you. | `ban-risk.md` |
| `loader` | Main window: the current game lists a loader row | `<loader name>` is the mod loader. Turning it off turns every mod for this game off at once. | `loaders.md` |
| `first-enable` | Main window: a mod was just turned on successfully | Turned on. Turning it off moves its files to a holding folder; nothing is deleted. | `turning-mods-off.md` |

**Copy amended during the build (2026-12-07):** the Library line now says "Press Start managing on one to manage its
mods." (the button's real label). The ban-risk line never says "anti-cheat" (the manifest knows the risk, not the
mechanism; Palworld has none), and it promises an ask only on High-risk games, where the enable gate actually asks:
High reads "Modding this game for online play can get your account banned. 626 asks before turning mods on here.",
Medium reads "... Play offline, or use Play vanilla before you go online." First enable reads "Turned on. Turning it
off sets it aside; nothing is deleted.", since a Mod Engine 2 mod is switched off in its config, not moved.
`HintContext` gained `BanRiskAsksFirst`.

These four are the moments where a first-timer either gets scared (deleted? banned?) or breaks something
without knowing (turning the loader off). Everything else explains itself or has the `?` glossary.

### Help

- **Help and guide** in the options menu opens `GETTING-STARTED.md` on github.com.
- **Show tips again** in Settings clears every dismissal.

### Out of scope

A tour or walkthrough. Hints for profiles, saves, Patch Day or any power feature. Any change to the
ban-risk gate itself. Screenshots in the guide (they arrive with the 626labs.dev move).

## Mechanics

### One slot per surface

Each surface has exactly one hint slot, so a first-timer never gets a stack of them:

- **Library slot:** above the found-games list.
- **Main window slot:** directly under the game-state strip.

A hint is never placed inside a row template. Rows virtualize and scroll away, would repeat per row, and
are hard for the smoke harness to reach. The loader hint names the row instead.

### Core: `src/ModManager.Core/FirstRunHints.cs`

Pure, no WinUI. Contents:

- `HintIds`: string constants `library-found-games`, `ban-risk`, `loader`, `first-enable`. Stable
  kebab-case, never display copy.
- `FirstRunHint` record: `Id`, `Text`, `GuidePage` (nullable). Copy lives here, next to
  `ModListEmptyState`, the existing home of "say what is true" copy.
- `HintContext` record of plain facts the view models already hold:
  `ManagedGames`, `FoundGames`, `HasBanRiskChip`, `LoaderName` (nullable), `JustEnabled`.
- `HintPicker.ForLibrary(HintContext, IReadOnlySet<string> seen)` and
  `HintPicker.ForMain(HintContext, IReadOnlySet<string> seen)`, each returning `FirstRunHint?`.
  - Library: `library-found-games` when `FoundGames > 0 && ManagedGames == 0` and unseen. It clears
    itself once a game is managed, dismissed or not.
  - Main: first unseen of, in order, `ban-risk` (when `HasBanRiskChip`), `loader` (when `LoaderName` is
    set; its text carries the name), `first-enable` (when `JustEnabled`).
- `HintsSeen`: parse and serialize the seen list. Ids it does not know are kept, so an older build never
  erases a newer build's dismissals. A missing or malformed value reads as empty.
- `GuideLinks`: `Base = "https://github.com/estevanhernandez-stack-ed/626-mod-launcher/blob/master/docs/guide/"`,
  `Index` (the `GETTING-STARTED.md` URL) and `For(page)`. The 626labs.dev move changes `Base` and `Index` only.

### Persistence

A new key in `app-settings.json`: `"hintsSeen": ["first-enable", ...]`, written through
`AppSettingsFile.WriteKey` (camelCase, locked, atomic temp + rename, merges one key). **Got it** adds the
id. **Show tips again** writes `[]`. Added to `.claude/rules/camelcase-json-on-disk.md`'s surface list.
No Nexus dependency: the Store and GitHub builds behave the same.

### App

- `HintBar` user control: the sentence, an optional guide `HyperlinkButton`, and **Got it**. Collapsed
  when the picker returns null. Used in both slots.
- `LibraryViewModel` and `MainViewModel` build a `HintContext`, ask the picker, and expose the result.
  `JustEnabled` is set by the toggle path on success and cleared on game switch.
- Options menu: **Help and guide** item. Settings: **Show tips again** button. Mod-list empty state:
  the **Where do mods come from?** link.
- Guide links open through the existing external-URL launcher.

### Automation ids

Per `.claude/rules/automation-ids.md`, in the same commit as the controls:

- Singletons: `LibraryHint`, `LibraryHintDismiss`, `LibraryHintGuide`, `MainHint`, `MainHintDismiss`,
  `MainHintGuide`, `MenuHelpGuide`, `ModListEmptyGuide`, `SettingsShowTipsAgain`.
- The sentence `TextBlock` in each slot also binds `AutomationProperties.Name` and a fact id
  `Hint.<id>`, so a harness asserts which hint is showing, not just that the slot is filled. Ids go on
  the `TextBlock` and buttons, never on the panel.

## The guide

### `GETTING-STARTED.md`, rewritten as the index

1. **Install:** the Store link first. "Other ways to install" (GitHub `Setup.exe`, the portable zip,
   SmartScreen) moves to the bottom.
2. **Your first ten minutes:** add a game, get a mod, turn it on, play. Each step links its page.
3. **Where your stuff lives** and **If something looks off:** kept, corrected against current paths.
4. "Tell Este" becomes a link to GitHub Issues.

What each build includes (Store vs GitHub) is checked against current code before writing. The old
"sealed-core, minus Nexus + anti-cheat toggle" line is not copied forward on trust.

### `docs/guide/`

| Page | The question it answers |
|---|---|
| `adding-a-game.md` | How do I get my game in? |
| `your-first-mod.md` | Where do mods come from, and what do I do with the file? |
| `turning-mods-off.md` | What happens when I turn one off? |
| `getting-your-files-back.md` | Something broke. How do I undo it? |
| `ban-risk.md` | What does the ban-risk chip mean? |
| `loaders.md` | What is a loader, and why is it special? |

Page rules: a one-line answer at the top, then steps, then "If it doesn't look like this". Second person,
sentence case, no jargon without saying what it does. Button names match the app exactly. Plain markdown,
relative links between pages, no GitHub-only syntax, so the 626labs.dev copy is a straight copy.

## Testing

**Core (xUnit, `tests/ModManager.Tests/FirstRunHintsTests.cs`):**

- Main picker priority: ban risk beats loader beats first enable; one hint at a time.
- Each hint is suppressed once seen; the next in priority then shows.
- The Library hint clears itself when a game is managed, with nothing dismissed.
- The loader hint's text carries the loader's name.
- `hintsSeen` round-trips as camelCase (asserts the `"hintsSeen"` key); unknown ids survive a round trip;
  missing or malformed reads as empty.
- **Every `GuideLinks` page and the index exist in the repo**, so the app cannot ship a link to a missing page.

**App:** a live UIA walk on a fresh data folder (Library hint shows, dismiss, Show tips again brings it
back; first enable shows the main hint; the ban-risk hint wins on a ban-risk game), plus an entry in
`docs/smoke-tests/pending.md`.

**Copy:** the `ux-new-modder` agent reads the hint sentences and every guide page before merge.

## Delivery

One PR, three commits: Core hints + tests; App surfaces + automation ids; the guide + `GETTING-STARTED.md`.

## Later

Mirror `docs/guide/` to `626labs.dev/mod-launcher/guide/` once the pages stop changing release to release,
add screenshots there, and repoint `GuideLinks.Base` and `GuideLinks.Index`.
