# Rule: Core's sentences come from the table

Any sentence or label a person reads that Core produces goes through `CoreText` (`src/ModManager.Core/Text/`), by key,
from `CoreStrings.resx`. Never a literal. Spec: `docs/superpowers/specs/2026-12-13-l2-core-text-design.md`.

- Keys are `<Surface>_<Thing>`. Plurals are a family, `<Key>_one` / `<Key>_other`, count as `{0}`: `CoreText.Plural`.
  A culture's own plural rule applies only once that culture has its own table; until then English's rule picks the
  form, so a Russian Windows never sees "21 probe".
- No leading or trailing spaces in a value. Join sentences with `" "` in code.
- Put the whole sentence in one key, with the data as `{0}`, `{1}`. A key holding half a sentence, an English
  possessive or plural "s" built in code, or a noun phrase spliced into another sentence is a translation bug waiting
  for L6.
- A message a person reads from a throw: `throw new CoreUserException("Key", [args])`. Programmer-error guards
  (`ArgumentException`) stay plain English. The error log writes `CoreTextLog.Describe(ex)`, which is English with the
  key, through wrappers, and never throws.
- A typed exception that code catches by its type keeps that type and implements `ICoreText` (`TextKey`, `TextArgs`,
  `EnglishMessage`, from a `CoreTextParts` or its own stored key and args), passing the localized text to its base
  constructor. The keyed stand-ins for the common bases are `CoreInvalidOperationException`, `CoreIOException`,
  `CoreHttpRequestException` and `CoreFileNotFoundException`: each is still its base type, so an existing `catch` keeps firing. A test that asserted
  the exact base type moves to `Assert.ThrowsAny<Base>`, never to a different base. The one exception is
  `CoreInvalidDataException`: `InvalidDataException` is sealed, so the stand-in is an `IOException`, caught by its own
  name where the old type was caught, and its asserts move to `Assert.ThrowsAny<CoreInvalidDataException>`. Check a
  new caller's `catch (IOException)` before throwing it there.
- A sealed exception type that code catches by its own name (`HeldCopyCollisionException`, `PluginsTxtException`)
  becomes `ICoreText` in place: a `(key, args)` constructor, no free-text one, and its exact-type asserts stay exact. A
  new such type also goes into `CoreTextKeyTests`' `Thrown` pattern so its keys count as used.
- A static table (a catalog, a known-product list) holds resolvers, never resolved text: `() => CoreText.Get("Key")`,
  read when shown. A static initializer that calls `CoreText` freezes the language at first touch, and a key held as a
  plain string fails `CoreTextKeyTests`. A name the code matches by value (`Mod Engine 2`) stays a marked literal.
- A sentence that embeds another failure's message passes `CoreTextArg.MessageOf(e)` as the argument, never `e.Message`.
  It renders the localized message on screen and `CoreTextLog.English(e)` when the sentence is written in English, so a
  keyed inner exception never puts its translation into a log or onto disk.
- A message shown from a keyed exception goes through `CoreTextLog.Shown`. A Core record composed when read, not when made, is
  the pattern for a sentence that must follow a language switch: `LibraryFinding` is the reference.
- A string code compares or matches (a skip reason an agent or a test checks, a token read back from a file) is not
  prose: make it a named constant marked `// not-prose`, compared by name. `SkipReasons` in `GameContext.cs` is the
  reference.
- A sentence with branches gets one whole-sentence key per branch, the shared head repeated in each. Never a head key
  and a tail key joined in code: a keyed exception carries one key, and a translator needs the whole sentence. A
  thrown plural goes through `CoreInvalidOperationException.Plural` or `HeldCopyCollisionException.Plural`, count
  first in the arguments.
- A sentence a record must keep is a `StoredText` (key, string args, optional count) beside the English it stores:
  the record's text field is `English()`'s output, the key rides next to it, and display shows `ShowOr(english)`, which
  falls back to the stored English for a key this build doesn't know. The key is the kind: code that classifies a
  record reads the key, and keeps the old English matchers for records written before the key existed.
  `InPlaceNote`, `ClearSkip` and `PatchDayRecord.RestorePointErrorText` are the reference.
- Never persist a composed sentence. Store the kind and data; compose when shown. Until a record stores kind and data,
  anything written to disk or the agent audit takes `CoreTextLog.English(ex)`, never `ex.Message`, so a German Windows
  never leaves a German restore point. `EnglishOnDiskTests` is the reference.
- A default written to disk (a window title, a fallback name or id) is never keyed: mark it, even when the fence can't see it.
- A string persisted and compared by value (a launch-target label) is data: mark it, never key it, even where a person also reads it.
- A sentence with two counts takes a plural family on the first and the second as a counted-phrase key (`Transport_FileCount`); record it as an L6 carry.
- An English pin written before a conversion asserts the English, and the exception type at most as its base (`IsAssignableFrom`, `ThrowsAny`): a keyed stand-in is a subclass, and an exact-type pin goes red with the English unchanged.
- `ErrorRemedy` sends a `CoreInvalidDataException` to its default arm, as the `InvalidDataException` it replaced always went; a new keyed stand-in whose base `ErrorRemedy` never matched before gets the same treatment.
- Every literal a conversion moves gets a line in `tests/ModManager.Tests/Text/conversion-ledger.txt`:
  `Key<TAB>literal`, the C# string body as written in the source (escapes and holes as written), under a
  `# <file>` header, one header per key. `ConversionLedgerTests` proves the table's English reproduces it. A plural
  family whose singular has no `{0}` cannot be ledgered: pin both forms' English instead. Pass the real count to
  `CoreText.Plural`, never a count clamped to 1 or 2.
- English on purpose (LLM prompts, agent-only text, text matched against a mod's own log, a format string the fence
  mistakes for prose): end the line with `// not-prose: <why>`, or list the file in `CoreProseFenceTests.Exempt` with
  the reason. The marker counts only as a real trailing comment, not inside a string. It is ignored on a line with
  an odd number of unescaped quotes, and one verbatim string that ends in `\` is enough to make it odd. Where such a
  line is counted, move the literal to a const (`FolderNames.ExtendedPrefix`). `RealPath.cs:89-90` count as even only
  because each holds two such strings.
- `CoreProseFenceTests` holds the per-file count at its baseline, exactly, and the baseline is empty: a new
  sentence in Core fails the fence the day it is written. Key it, or mark it with a reason. Never add a line to
  `tests/ModManager.Tests/Text/core-prose-baseline.txt` to make it pass (`MMB_UPDATE_BASELINE=1` only to check that
  the file stays empty). The fence counts by shape, so it also counts strings nobody sees; those get the
  marker, never a scanner tweak. CI never sets `MMB_UPDATE_BASELINE`. It cannot see one-word labels ("Remove",
  "MISSING") or multi-line verbatim strings: convert those by hand when you take a surface.
- Every converted surface proves it reads the table under `PseudoTable` (wraps each value in `[…]`), branch by
  branch. `StateStripReadsTheTableTests` is the reference.
- The agent tool pins the invariant culture (`McpCulture.Pin`, its first statement) and stays English from the same
  table.
- Tests run with the UI culture and formatting culture pinned to invariant (`CultureTestEnvironment`). A test that
  changes a culture restores it, `DefaultThreadCurrentUICulture` included, in a `finally` or `UiCultureScope`.
- Once a culture exists under `docs/l10n/`, a PR that adds or edits English carries that culture's translation (fences 3 and 8): `todo`, translate with `worker-brief.md`, `merge`, `generate`. Fence 8 (`StaleTranslationFenceTests`) fails on a stale translation or a hand-edited generated table.
- The App's sentences follow `app-text.md`, and the catalog fences (3 to 6) read the `CoreStrings` satellites too.
- CI runs Release, where a missing key returns its own name; Debug throws. Code that must tell whether a key exists
  checks `CoreText.Has`, never catches `KeyNotFoundException`. Run a converted surface's filter in Release locally
  too (`-c Release --artifacts-path <scratch folder>`), because `ModManager.Mcp` holds the Release DLLs open.

## Joins, units, periods, possessives and fence 9 (L6a)

- A list goes through `CoreText.List(items, ListKind.And|Or|Plain|Clauses)`. It reads `List_<Kind>_{Two,Start,Middle,End}` from the
  table. Never `string.Join` with a word or a separator a person reads.
- Sentences joined for a person go through `CoreText.Sentences(params string[])`. It reads `Sentence_Join`. Never `" "` or `". "` in code.
- Logs, disk and the agent tool use `ListInvariant` and `SentencesInvariant`, which stay English. A keyed exception's list argument is
  `CoreTextArg.ListOf(items)`, so the log gets the English.
- A size goes through Core's `SizeText` (`Size_*` keys, current culture). A relative time ("min", "hr", "mo", "yr") is a plural family.
- A reason that fills "{0}: {1}" carries its own final period in the table. Code never adds or trims a period. `LastFragmentsPinsTests`
  holds the test, with its exemptions and the reason for each. Read it before adding a reason.
- A possessive is a whole key with "{0}'s". No English morphology in code (`EndsInS` is gone).
- Fence 9, `ArgumentCountFenceTests` with `ArgumentCountScanner`: every `Loc` or `CoreText` `Format`, `Plural`, `FormatInvariant` and
  `PluralInvariant` call with a literal key, every keyed `Core*Exception` throw with a collection, and every `*Exception.Plural(...)`
  factory supplies as many arguments as the English value's highest `{n}` plus 1. A plural counts the count as `{0}`. A lone `args`
  pass-through or a `..` spread is skipped.
