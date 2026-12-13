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
- Never persist a composed sentence. Store the kind and data; compose when shown.
- English on purpose (LLM prompts, agent-only text, text matched against a mod's own log, a format string the fence
  mistakes for prose): end the line with `// not-prose: <why>`, or list the file in `CoreProseFenceTests.Exempt` with
  the reason. The marker counts only as a real trailing comment, not inside a string.
- `CoreProseFenceTests` holds the per-file count at its baseline, exactly. Converting a surface lowers its line in
  `tests/ModManager.Tests/Text/core-prose-baseline.txt` in the same commit (`MMB_UPDATE_BASELINE=1`, then read the
  diff: only your files should move). The fence counts by shape, so it also counts strings nobody sees; those get the
  marker, never a scanner tweak. CI never sets `MMB_UPDATE_BASELINE`. It cannot see one-word labels ("Remove",
  "MISSING") or multi-line verbatim strings: convert those by hand when you take a surface.
- Every converted surface proves it reads the table under `PseudoTable` (wraps each value in `[…]`), branch by
  branch. `StateStripReadsTheTableTests` is the reference.
- The agent tool pins the invariant culture (`McpCulture.Pin`, its first statement) and stays English from the same
  table.
- Tests run with the UI culture and formatting culture pinned to invariant (`CultureTestEnvironment`). A test that
  changes a culture restores it, `DefaultThreadCurrentUICulture` included, in a `finally` or `UiCultureScope`.
