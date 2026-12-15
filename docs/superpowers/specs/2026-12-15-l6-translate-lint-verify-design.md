# L6: translate, lint, verify

Status: draft for Este's review. This is roadmap step L6. It comes after L5, which put every App and Core sentence into a table.

## The result

L6 gives 626 three complete translated catalogs: German (`de-DE`), Russian (`ru-RU`) and Simplified Chinese (`zh-Hans`). Each one covers both the App table and Core's table. Every translation passes the deterministic fences and a voice review before it lands.

Nobody sees these languages yet. `UiLanguage.Shipped` stays `en-US` until L8 declares the languages. `Program.ApplyLanguage` always sets the resource override to the resolved tag, so a German Windows still gets English until then.

L6 also makes "translations land in the same PR as their keys" a fence rather than a habit.

L6 ships as 5 PRs:

| PR | Delivers |
|---|---|
| L6a | The grammar carries, rewritten so they can be translated, plus fence 9 (argument counts) |
| L6b | The pipeline tool, the glossary, the voice brief, fence 8 (stale translations) and the verifier probe |
| L6c | German |
| L6d | Russian |
| L6e | Simplified Chinese |

Este's rulings, 2026-12-15 (dashboard eQx4V9XPdvlwfcyjT3IL):

- **Who translates:** Claude subagents. Sonnet workers translate one surface at a time, Opus reviews each chunk, and the verifier judges voice.
- **Where translations live:** one JSON file per culture and catalog. A generator writes the culture tables from those files.
- **When the carries are fixed:** first, in their own PR, before anything is translated.
- **How Chinese is judged:** probe the verifier with one small Chinese chunk. If it refuses or the result is weak, an Opus review against the same rubric judges Chinese.

## Size

| Catalog | Keys | English words |
|---|---|---|
| App, `Strings/en-US/Resources.resw` | 1,480 | 8,979 |
| Core, `CoreStrings.resx` | 797 | 10,348 |
| **Total per language** | **2,277** | **19,327** |

Three languages come to about 58,000 translated words. Core's keys are fewer, but they are long: refusals, Safe Clear summaries and restore reports.

## L6a: the carries

L2 and L5 left sentences that English gets away with and other languages do not. A translator works key by key. A key that holds half a sentence, an English plural "s", or a name that another language must inflect cannot be translated correctly.

**The inventory comes from two sources:**

- the "Carried to L6" entries in `docs/superpowers/specs/2026-12-13-l2-core-text-design.md` (12 entries);
- the L6 lines in the L5 run's `docs/cart-runs/2026-12-15-l4-l5-626/decisions.md` (11 entries).

L6a's first task writes the combined list, site by site, to `docs/superpowers/research/2026-12-15-l6-carries.md`.

**The classes and their fixes:**

| Class | Examples | Fix |
|---|---|---|
| English plural built into the text | `file(s)`, `archive(s)`, `change(s)`, `Vortex mod(s)`; `1 games`, `1 runes`, `Added N games`, `all N variants` | A plural family (`_one` / `_other`, and `_few` / `_many` once Russian exists), through `Loc.Plural` or `CoreText.Plural` with the real count |
| A name spliced in where it would need to inflect | `NexusCatalog_ThisGame` in 3 sentences; game, world, field and category names; `update the {field}` | The noun phrase moves into each sentence, so each sentence is a whole key. The name is `{0}` only where it is a proper noun that never inflects (a game title) |
| Sentence fragments joined in code | `MainVm_DropIdentifiedCf` / `Nexus`, `RescanMe2`, `DepHint` (starts with a period); Identify's pass clauses; blocker sentences after "626 can't point it there yet:"; "is not back on: " | One whole-sentence key per branch. The shared head is repeated in each, as in `core-text.md` |
| List joins in English | `JoinAnd`, `", "` joins, `Saves_LabelsOr`, `EndSentence`'s full stop, the load-order `{list}` | A list helper in Core (`CoreText.List(items, ListKind.And\|Or)`) that reads the separator and the last-pair word from the table. `zh-Hans` gets `、` and `和`/`或` through its own table |
| Counted phrases inside a sentence | `Saves_FileCount`, `Saves_ModCount`, `Transport_FileCount` | Stay as counted-phrase keys, because the count needs its own plural form. Each is recorded in the carries list as accepted, so a translator sees the pair |
| English units and possessives | `Mb()`'s unit, the `DataDirMoveJournal` possessive, "not set" inside Clobbered, "min ago" / "hr ago" | Unit and relative-time keys, plus a whole-sentence key where a possessive was built in code |
| Multi-paragraph bodies | `"\n\n"` joins in the Saves and MainWindow confirms | **Stay as written.** A paragraph is a whole sentence group, and translators can keep paragraph order. Recorded as accepted |

**Not in L6a:**

- `GroupMode` comparing display text. That is L8a's work.
- Catalog names that are also identity (an id and label split). These stay marked data, as `core-text.md` already says.

**Fence 9: the arguments match the holes.** This closes dashboard task task-1797323439573-gtfw27fxs.

- For every `Loc.Format`, `Loc.Plural`, `CoreText.Format` and `CoreText.Plural` call whose key is a literal, the number of arguments equals the highest `{n}` in the English value, plus 1.
- A plural call counts the count as `{0}`.
- The L5 review checked this by script (0 mismatches in 437 calls). Fence 9 makes that check permanent, because a translator who reorders `{0}` and `{1}` relies on it.

**English must not change, with one exception.** Every key L6a rewrites keeps its English output for the cases that were already correct. The pins and the conversion ledgers prove this. The output does change where the old English was wrong ("1 games" becomes "1 game"), and each such change is listed in the PR.

## L6b: the pipeline

A C# console tool at `tools/L10n/`, beside `tools/ManifestMiner`. Tests live in `tests/ModManager.Tests/L10n/`. It is C# so that the suite runs its tests and the repo keeps one language. CI never runs the tool itself: the generated tables are committed, and fences 3 to 9 gate them.

### Source of truth

`docs/l10n/<culture>/app.json` and `docs/l10n/<culture>/core.json`, camelCase:

```json
{
  "schemaVersion": 1,
  "culture": "de-DE",
  "entries": {
    "Settings_Backdrop": { "text": "Hintergrund", "en": "sha256:…", "note": null }
  }
}
```

- `en` is the SHA-256 of the English value the translation was made from, in UTF-8 with no normalization.
- `note` holds an optional translator note, which never reaches the tables.

### Commands

| Command | Does |
|---|---|
| `generate --culture <c>` | Writes `src/ModManager.App/Strings/<c>/Resources.resw` and `src/ModManager.Core/Text/CoreStrings.<c>.resx` in the English table's key order and schema. It refuses a missing, extra or empty entry and a stale hash, and writes nothing on refusal. A refusal names every bad key, not only the first |
| `export --culture <c> --surface <prefix> [--all]` | Writes a verifier dataset (`{field, en, translations}` rows) for one surface prefix (`Settings_`, `Main`, `Saves_`). It skips rows whose `en` hash and text match the last approved export, unless `--all` is given. It writes to `dist/l10n/` (gitignored) |
| `apply --verdicts <file> [--write]` | Applies each `revise` issue's `suggestedFix` to the JSON. It refuses a quote it cannot find, or one that appears twice in the entry. It reports without `--write` |
| `todo --culture <c>` | Lists the keys that are missing or stale for a culture, grouped by surface. This is the work list a translating worker takes |

### Fence 8: no stale translation

For every culture under `docs/l10n/`, each entry's `en` hash equals the hash of the current English value.

Fence 3 already fails a key that is missing from a culture table. Fences 3 and 8 together mean a PR that adds or changes English must carry each shipped culture's translation in the same PR. Without them, the culture table drifts, as RoRoRo's did when 32 keys went out in English.

### Glossary and voice brief

**`docs/l10n/glossary.json`** has one term list per culture, and the tool loads it into every worker brief.

- It seeds from fence 6's 23 product nouns, which stay English.
- It also holds 626's own feature names, which are translated (Este, 2026-12-14): Safe Clear, Patch Day, restore point, load order, library check, loadout.
- It also holds the modding vocabulary each market uses ("mod", "loader", "pak", "plugin").

**`docs/l10n/voice.md`** is the README voice rules in a translator's terms:

- second person, using the familiar or formal form each market expects for software (German `du`, Russian `вы`);
- sentence case where the language has it;
- periods at the end of microcopy;
- no corporate tone;
- "honest about what it does".

### The verifier probe

L6b's last task runs three probes and records the results in `docs/superpowers/research/2026-12-15-l6-verifier-probe.md`.

**1. A profile probe.** The tool's rubric is written for Store listings. Two of its rules work against an in-app catalog:

- Rule 3 keeps "UI paths" English, because a listing assumes the app is English. Inside the app, a path in a sentence must match the translated menu.
- Rule 1 checks a trademark disclaimer and the "interface is English" line, and neither exists in the app.

The dataset declares a 626 UI profile that sets both rules aside. The probe shows whether the tool honors that profile. If it does not, every language uses the Opus fallback below.

**2. A chunk-size probe.** One surface of about 150 keys in German. This records the largest chunk that finishes without timing out. RoRoRo's 1,017 keys timed out.

**3. A Chinese probe.** About 20 keys in `zh-Hans`.

**The Opus fallback:** an Opus subagent reviews the chunk against a copy of the rubric with rules 1 and 3 replaced by the 626 UI rules. It writes verdicts in the tool's JSON schema, so `apply` handles both the same way.

### The 626 UI review rules

These replace rubric rules 1 and 3 for every 626 review, by the tool or by Opus:

- **1 (626).** Claim fidelity: the translation says exactly what the English says. These classes have zero tolerance:
  - what 626 moves, deletes or never touches;
  - what leaves the machine (Nexus, the feed, the agent tool);
  - ban-risk warnings and their acknowledgment;
  - reversibility ("you can put it back").
- **3 (626).** Untranslated tokens: the 23 product nouns, `{0}`-style placeholders, file names, extensions, paths, URLs and key names stay as written. A UI path names the translated label of the control it points at. The reviewer gets the referenced key's translation alongside.

## L6c, L6d, L6e: one language each

The same procedure in each PR. Only the culture changes.

1. `todo --culture <c>` lists every key, grouped by surface.
2. Sonnet workers translate one surface per dispatch, about 150 keys at a time. Each worker's brief holds:
   - the glossary and voice brief;
   - the English value and key name;
   - the `x:Uid` element and property, or the C# call site's file and line;
   - for a plural family, every form, with the culture's required categories (`Plurals.Required`).

   A worker writes JSON only, never a table.
3. Opus reviews each surface chunk against the 626 UI rules and fixes what it finds in the JSON.
4. `export` sends the chunk to the verifier, or to the Opus fallback where the probe said so. `apply --write` takes the fixes. Blockers must reach 0. Minors are taken or ruled on in the PR's ledger.
5. `generate` writes the tables. Fences 3 to 9 and the whole Release suite run.
6. A reads-the-table test per culture: under that culture, `CoreText` returns the culture's text for a sample of keys across every surface prefix, and a plural key returns each required form. This mirrors `StateStripReadsTheTableTests`. The App table is checked by the fences only. Seeing it rendered is L7's work.

**Model routing.** This follows the seat's tier map.

- Translation is `bulk` work and goes to Sonnet.
- Core's long messages (Safe Clear, restore and refusal text) go to Opus from the start. A wrong claim there costs a user their files.
- Review is `judgment` work and goes to Opus.

**Russian (L6d)** adds the `few` and `many` forms to every plural family. Fence 5 already requires them once a `ru-RU` table exists.

**Chinese (L6e)**:

- uses the list helper's `、` separator;
- has no plural forms beyond `other`;
- is reviewed by the tool or by Opus, as the probe decided.

The fonts are L7's concern.

**Order:** German, then Russian, then Chinese. German finds the voice and glossary gaps most cheaply. Russian is the plural stress test. Chinese is last, because it depends most on the probe.

## What changes for later PRs

From L6c on, fences 3 and 8 make every PR that adds or edits English carry each existing culture's translation. The `app-text.md` and `core-text.md` rules gain one line each that says so. A worker translates those few keys with `todo` and the glossary. This is the cost of "translations land with their keys", and it is paid per PR, not later in bulk.

## Out of scope

- Declaring the languages, the language picker and the listing's "the app is in English" line. These are L8.
- Measuring layout, a dev-only language override to run the App in a culture, and fonts. These are L7.
- Live switching. This is L8a.
- The agent tool. It stays English (ruling D, 2026-12-13).
- Translating the Store listing. That was done separately (#460).

## Risks

- **Volume.** About 58,000 words go through subagents. If Sonnet's German reads stiff after the first two surfaces, translation moves to Opus. That costs tokens only.
- **The verifier may not honor a profile.** If not, all three languages use the Opus fallback. Then no second model judges voice. The PR says so, and the L8 smoke is the backstop.
- **The carries list may be incomplete.** The L2 and L5 records are the known carries. A translator who meets a fragment the list missed flags it in the worker report, and the PR fixes it as an L6a-style rewrite.

## Done

L6 is done when:

- `de-DE`, `ru-RU` and `zh-Hans` tables exist for both catalogs, generated from `docs/l10n/`;
- fences 3 to 9 pass on all of them;
- every chunk has a recorded verdict with 0 blockers;
- the roadmap's L6 line is marked done, with the probe's findings and the per-language review route.
