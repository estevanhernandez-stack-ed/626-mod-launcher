# Localizing the app UI: what RoRoRo already paid for

Research for the roadmap's localization item, 2026-12-13. RoRoRo (`ROROROblox`, WPF on .NET 10) shipped its UI in
six languages at v1.27.0.0 (2026-09-08): 1,130 keys, one neutral `Strings.resx` plus `fr`, `de`, `ru`, `pt-BR`, `pl`
and `es`. Everything below was checked against its commits and docs unless marked as inference. The 626 numbers come
from this repo's master at `ce517c06`.

## Where 626 starts

| Surface | Today |
|---|---|
| Resource files (`.resw` / `.resx`) | 0 |
| `x:Uid` in XAML | 0 |
| Literal display attributes in 30 XAML files | ~570 |
| Copy-shaped literals in App C# | ~660 (~340 of them interpolated) |
| Copy-shaped literals in Core | ~470 (~445 interpolated) |
| Agent tool (`ModManager.Mcp`) | ~125, read by agents, not people |
| Manifest | `<Resource Language="x-generate" />`, which resolves to English only |

Core is the hard part. It writes user-facing sentences (state chips, refusals, library-check findings, Patch Day
lines), and the pure-core law means a WinUI `.resw` can never live there. RoRoRo hit the same wall with less prose in
its core than 626 has.

## What cost RoRoRo rework

1. **Half the prose wasn't in XAML.** The XAML sweep (480 strings) shipped green. A localized smoke on v1.26 then
   found ~430 strings composed in view-models, `catch` sites and formatters. It took 15 PRs (#172 to #189), plus 8 for
   Core's composers (#164 to #171), and v1.26 was held back. Seven Core composers slipped past a fence that banned
   `string Message` because they used other member names.
2. **The first binding couldn't switch languages.** `{x:Static}` resolves once. Adding the language picker forced a
   second sweep of every XAML site (PR #163, 586 sites). The WPF details don't apply to 626; the lesson does:
   decide live-switch or restart-to-apply BEFORE the sweep.
3. **A static dictionary of strings froze the culture at startup.** Store keys, and resolve them when they're used.
4. **New keys shipped untranslated.** The parity fence listed its cultures by hand, so 32 keys rendered English in all
   six languages (`da1c0e44`). The fix discovers cultures from disk.
5. **German and Polish clipped everywhere,** but only after translation landed: the nav rail, the Library columns,
   pills, empty-state hints. The fix was a test that measures wrap and clipping on the real surfaces in every
   language (`1251e7d0`).
6. **Dates followed the region, not the UI.** Only `CurrentUICulture` was set, so a French UI on an English-region PC
   showed "Nov 3" (`34d19868`).
7. **The automation harness targeted English text.** RoRoRo had to add AutomationIds afterward (`00c6c1ac`). 626
   already has 141, under `.claude/rules/automation-ids.md`.
8. **The verifier timed out at 1,017 keys x 6 languages.** About 10 of its 16 pilot findings were preferences, not
   defects. The deterministic lint did the real gating, and the LLM pass judged voice.
9. **Store listing drift.** The translated descriptions went out with English screenshots, and the keywords stayed
   English. 626's listing (#460) already translated its keywords and captions.

## What transfers to WinUI 3

- **Core hands over a kind and data, never a sentence.** RoRoRo's PR #157 made Core return `enum Kind` + data, with
  one App-side catalog turning kinds into resource keys. For 626 this is the purity law applied to language. The
  fence bans prose by SHAPE (an interpolated or concatenated literal reaching a public member), not by member name.
- **Count C# strings before estimating, not just XAML.** For 626 that's ~1,130 composed literals against ~570 in
  XAML. Some of those are log lines and exceptions that stay English, but the count is what the estimate starts from.
- **WinUI has the mechanism natively.** `x:Uid` + `Strings/<lang>/Resources.resw` for XAML, `ResourceLoader` in
  code. There's no accessor class to generate and no markup extension to write.
- **Live switching costs more on WinUI than WPF.** `x:Uid` resolves when a page loads. Changing
  `PrimaryLanguageOverride` affects new loads, not the open window. (Inference, to verify in a spike.) Shipping
  "applies on restart" is honest and cheap, and RoRoRo's first cut did the same.
- **Day-one fences:**
  - every key in every culture, with cultures discovered from disk;
  - no raw prose in XAML display attributes;
  - the same format tokens in every translation;
  - every CLDR plural category present for each language;
  - product nouns kept English (626, Steam, Nexus Mods, ModEngine2, SKSE, ...).
  Each fence needs a vacuity floor, so an empty scan can't pass.
- **Translate in the same PR that adds the key.** No "English for now": that's how the 32 keys slipped.
- **Plurals.** `.resw` has no plural engine. Port RoRoRo's `Plurals.cs` (CLDR integer rules; Russian and Polish need
  one/few/many) and its `_one/_few/_many/_other` key family.
- **Culture bootstrap** in `Program.Main`, before any window: `CurrentUICulture` AND a deliberate `CurrentCulture`
  for dates and numbers.
- **Measure layout in every language.** 626's UIA harness (`scripts/uia-lib.ps1`) can walk the real surfaces, so a
  clipping check per language is a harness lane, not a new tool.
- **Declare manifest languages only when a catalog is complete.** That's the never-lie rule #460 followed for the
  listing.
- **Tests that set the UI culture run serialized** (RoRoRo's `MutatesUiCulture` collection).

## Reusable

- **Scripts** (`ROROROblox/scripts/`):
  - `lint-translations.py` (self-tested; only its paths are resx-specific);
  - `translate-cycle.py` (lint, generate, export);
  - `gen-culture-resx.py` (swap its writer for `.resw`);
  - `export-ui-translations.py`;
  - `apply-translation-verdicts.py`.
- **Tests to port:**
  - `CultureKeyParityFenceTests`;
  - `NoRawXamlProseFenceTests`;
  - `CoreStringBoundaryFenceTests`;
  - `LabelWrapMeasurementTests` (WPF-specific mechanics, but the idea carries);
  - `MutatesUiCultureCollection`.
- **Docs:**
  - `docs/store/localization-plan.md`, with its rule that "languages" means three different things: listing,
    manifest and UI;
  - `docs/feedback-vibe-lingual-2026-09-08.md`;
  - the phase D step 3 spec.
- **Vibe-Lingual.** Its repo's master (unreleased; the installed plugin, 0.1.1, predates it) has a .NET detect arm, an
  XAML scanner and a `wpf-resx` writer that dry-ran RoRoRo at 29 of 29 files, ~470 entries, with 7 sites set aside
  and a named reason for each. The scanner should carry over to WinUI XAML. The writer has to emit `x:Uid` + `.resw`
  instead of `{x:Static}` + `.resx`.

## Not covered by RoRoRo's evidence

RoRoRo shipped no CJK and no right-to-left language. The Store listing already serves Simplified Chinese, so a
Simplified Chinese UI means font fallback, line breaking and glyph-width layout checks that nobody in the portfolio
has done yet.
