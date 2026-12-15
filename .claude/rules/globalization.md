# Rule: name the culture

The App runs with ICU, so a culture-sensitive call follows the Windows region or the language setting, never a fixed
invariant. The agent tool (`ModManager.Mcp`) stays invariant. `GlobalizationModeTests` guards both, and guards the
startup pin. Spec: `docs/superpowers/specs/2026-12-14-l3-app-mechanism-design.md`.

- A string comparison names its comparison. Matching, gates, extensions and path tests use `StringComparison.Ordinal`
  or `OrdinalIgnoreCase`, or the `char` overload (`EndsWith('/')`). A string `StartsWith`/`EndsWith`/`IndexOf` with no
  comparison is linguistic under ICU: it read `mods/` plus U+200B as a folder and dropped the file
  (`PathGateTests`, `SaveModTests`).
- A sort on strings names its comparer. `StringComparer.Ordinal` for order code depends on;
  `StringComparer.OrdinalIgnoreCase` for a list a person reads, until the language setting asks for more.
- Casing uses `ToLowerInvariant` / `ToUpperInvariant`. A bare `ToLower()` follows the culture (Turkish `I`).
- A date or number in a file name, a key or anything written to disk formats with `CultureInfo.InvariantCulture`: the
  culture as the second argument of `ToString`, or `string.Create(CultureInfo.InvariantCulture, $"...")` for an
  interpolation. Round-trip stamps use `"O"`.
- A date or number a person reads formats with `CultureInfo.CurrentCulture`, which `Program.ApplyLanguage` sets at
  startup from the resolved language (`UiLanguage` in Core; `ShippedLanguagesAgreeTests` keeps the manifest, the
  App's list and `UiLanguage.Shipped` in agreement). Never `InvariantCulture` on display text.
- Tests run under invariant cultures (`CultureTestEnvironment`); a test that needs another culture restores it in a
  `finally`.
