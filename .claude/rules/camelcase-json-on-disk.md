# Rule: camelCase JSON on disk

## The convention

Every file the launcher writes to disk uses **camelCase JSON keys**. No exceptions, no per-shape overrides.

## Why

The launcher historically shared on-disk JSON with an Electron predecessor that produced camelCase. User installs in the field carry that shape. Snake_case or PascalCase keys silently break round-trips against existing user data — the file deserializes to default values, the user thinks their settings got wiped.

This is the one place "but the legacy" outranks "but C# convention."

## How

Configure `JsonSerializerOptions` once per write site:

```csharp
private static readonly JsonSerializerOptions JsonOpts = new()
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    WriteIndented = true, // optional — pretty-prints for human-readable state files
};
```

Use those options on every `JsonSerializer.Serialize(...)` and `JsonSerializer.Deserialize<T>(...)` call. **Don't pass `null` or the default options** to either method — that's PascalCase by default in System.Text.Json and will break the convention silently.

`AtomicJson` in `src/ModManager.Core/AtomicJson.cs` is the canonical wrapper for the atomic-write side. If you're writing JSON state, use it (or follow its pattern).

## The test

Every new persisted shape ships with a round-trip test:

```csharp
[Fact]
public void FooConfig_RoundTripsAsCamelCase()
{
    var original = new FooConfig { SomeProperty = "value", OtherThing = 42 };

    var json = JsonSerializer.Serialize(original, JsonOpts);
    Assert.Contains("\"someProperty\"", json); // camelCase key on disk
    Assert.DoesNotContain("\"SomeProperty\"", json);

    var roundTripped = JsonSerializer.Deserialize<FooConfig>(json, JsonOpts);
    Assert.Equal(original.SomeProperty, roundTripped!.SomeProperty);
    Assert.Equal(original.OtherThing, roundTripped.OtherThing);
}
```

The string-contains assertion is what protects you — without it, the round-trip passes whether the keys are camelCase or PascalCase, because System.Text.Json deserializes case-insensitively by default.

## The reviewer

`catalog-entry-reviewer` flags new persisted shapes that don't set the policy. The `check-camelcase-json` hook (`.claude/hooks/check-camelcase-json.ps1`) does a best-effort PostToolUse grep on Edit/Write touches and warns when a likely-new serializer call lands without the policy set.

## Surfaces this rule already governs

- `DirectInjectConfigOverrides` (`src/ModManager.Core/Catalog/DirectInjectConfigOverrides.cs`)
- `FrameworkInstaller` / `FrameworkRegistry` install manifests (`src/ModManager.Core/Frameworks/`)
- Profile / loadout state (`src/ModManager.Core/GameProfile.cs`, `Profile.cs`)
- Theme files (`src/ModManager.Core/Themes.cs`)
- Registry / settings (`src/ModManager.Core/Registry.cs`; `GameEntry.manifestId`, the entry a game was added as, covered by `ManifestIdentityTests.ManifestId_round_trips_as_camelCase_and_is_omitted_when_null`; `GameEntry.loaderCheckedExeUtc`, the executable date the stale-loader chip was marked checked against, covered by `StaleLoadersTests.LoaderCheckedExeUtc_round_trips_as_camelCase`)
- Tool registry (`src/ModManager.Core/Tools/ToolRegistry.cs`)
- `ModMeta` `installedUtc` + `sourceConfidence` (`src/ModManager.Core/Mod.cs`)
- Restore-point manifest (`src/ModManager.Core/RestorePoints/RestorePointManifest.cs`), including the
  vanilla turn-off record on each game (`turnedOffByClear` / `turnOffSkipped` / `dataDir`, schema 2;
  round-trip in `RestorePointManifestTests.Turn_off_record_round_trips_as_camelCase`) and the held-copy
  record (`heldCopies: [{ name, files: [{ rel, bytes, sha256 }] }]`;
  `RestorePointManifestTests.Held_copy_record_round_trips_as_camelCase`), and the vanilla-remainder
  record (`vanillaRemainder: [{ rel, bytes, sha256 }]`, `leftInPlace: [{ path, reason }]`;
  `SafeClearRemainderTests.Remainder_record_round_trips_as_camelCase`)
- Game-definition manifest `modPathModOnly` (`src/ModManager.Core/Manifest/GameManifest.cs`, cached on disk by
  `RemoteManifestCache`; `ModPathModOnlyTests.Round_trips_as_camelCase`)
- Restore-point manifest `kind` (`src/ModManager.Core/RestorePoints/RestorePointManifest.cs` — optional, omitted when null; 
  `"patchDay"` marks the capture-only one-game snapshot from `RestorePointOrchestrator.CaptureGameOnlyAsync`; covered by
  `RestorePointOrchestratorCaptureOnlyTests.Manifest_kind_round_trips_as_camelCase_and_is_omitted_when_null`);
  `"beforeRestore"` marks the snapshot a kind-point restore takes of the current state first; and
  `frameworks[].installedUtc` (`FrameworkArchive`), the install stamp an overlay restore compares, covered by
  `RestorePointOrchestratorKindRestoreTests.The_framework_install_stamp_is_recorded_in_camelCase`
- `GameEntry.patchDay` (`src/ModManager.Core/PatchDayRecord.cs` — the per-game Patch Day record in the
  registry; the choice serializes as a camelCase string; covered by
  `PatchDayRecordTests.PatchDay_round_trips_as_camelCase`)
- Game manifest `loaderReleases` list (`src/ModManager.Core/Manifest/GameManifest.cs` — `LoaderReleaseEntry`;
  covered by `LoaderReleasesTests.Round_trips_as_camelCase_with_key_assertions`)
- `TakenOverState` taken-over.json (`src/ModManager.Core/VortexTakeover.cs`)
- `VanillaStash` vanilla-stash.json (`src/ModManager.Core/VanillaLaunch.cs`)
- `NexusOAuthConfig` nexus-oauth-cache.json (`src/ModManager.Core/Nexus/NexusOAuthConfig.cs` — `JsonOpts`; written/read via `src/ModManager.App/Services/NexusOAuthConfigSource.cs`)
- `AppSettingsService` app-settings.json (`src/ModManager.App/Services/AppSettingsService.cs` — camelCase keys merged one at a time by `AppSettingsFile.WriteKey` in `src/ModManager.Core/AppSettingsFile.cs`, locked, atomic temp+rename, shared with the agent's `apply_theme`; per-key tolerant loads; `language` (the UI language tag, null for Follow Windows; `AppSettingsFileTests`; written by L8a's picker (`AppSettingsLanguageTests`)); covered by `tests/ModManager.App.NexusValidate.Tests/AppSettings*Tests.cs` and `AppSettingsFileTests.WriteKey_merges_one_key_and_keeps_every_other_setting`)
- `ModNameIndex` nexus-name-index.json (`src/ModManager.Core/Discovery/ModNameIndex.cs` — per-game Nexus name cache; written via `AtomicJson` by `ModNameIndexSource`)

- `KnownGood` known-good.json (`src/ModManager.Core/KnownGood.cs` — per game in the data dir, the setup of the last
  modded launch where every loader ran: `{ stampedUtc, gameExeUtc, enabled: [{ location, name }] }`, written via
  `AtomicJson`, read case-insensitively, a torn file reads as none; covered by
  `KnownGoodTests.It_round_trips_on_disk_as_camelCase_and_a_missing_or_torn_file_reads_as_none`)

- Replaced-store manifest `__626replaced.json` `placedSha256` (`src/ModManager.Core/ReplacedStore.cs` —
  `ReplacedEntry.PlacedSha256`, the hash of the file 626 put in place, so provenance can tell 626's file from the game's
  own after a verify or patch; `null` on records from older builds; covered by
  `ProvenanceByContentTests.The_manifest_records_the_placed_hash_in_camelCase`), and `placedBuildId`, the Steam build the
  game was on when 626 placed the file, so an edit made in place can be told from a patch's new copy (`null` off Steam and
  on older records; covered by `EditedGameFileTests.The_install_records_the_build_it_placed_the_file_under_in_camelCase`)

- Direct-inject holding record `__626mod.json` `restored` list (`src/ModManager.Core/DirectInject.cs` — `DisabledMeta.Restored`,
  `[{ entry, batch }]`: the game originals a turn-off swapped back in from `<play>/_626/replaced/<batch>/`, `null` on a
  mod that replaced nothing; written via `AtomicJson`; covered by
  `DirectInjectReplacedSwapTests.The_hold_record_names_the_batch_in_camelCase`)

- `ModInstallManifest` per-install records (`src/ModManager.Core/ModInstallRegistry.cs` — written to
  `<dataDir>/installs/<installId>.json` via `AtomicJson`; what an intake actually placed, so a row can
  say which files are its own; optional `locationPath`, where the location was when 626 installed, covered by
  `SafeClearRound8Tests.The_location_path_round_trips_as_camelCase_and_an_old_record_loads_without_it`)

- `DataDirMoveJournal` pending-moves/<id>.json (`src/ModManager.Core/DataDirMoveJournal.cs` — the A6
  breadcrumb for a data-folder move, written via `AtomicJson`; covered by
  `DataDirMoveJournalTests.A_record_round_trips_as_camelCase`)

- `RestoreJournal` pending-restore.json (`src/ModManager.Core/RestorePoints/RestoreJournal.cs` — the breadcrumb a
  Kind restore leaves in the data root between its `beforeRestore` snapshot and the end of its overlay:
  `{ restorePoint, undoSnapshot, gameId, gameName, startedUtc }`, written via `AtomicJson`, read case-insensitively
  and never throwing; covered by `RestoreJournalTests.A_record_round_trips_as_camelCase_with_every_field`)

- Game manifest `loaders` list (`src/ModManager.Core/Manifest/GameManifest.cs` — `LoaderManifestEntry`,
  serialized with `ManifestJson.Options`; written by the miner to `games-manifest.json`, curated in
  `overrides/loaders/*.json`; covered by `ManifestLoadersTests.Loaders_round_trip_as_camelCase`)

- Game manifest `extraModTrees` (`src/ModManager.Core/Manifest/GameManifest.cs` — `GameManifestEntry.ExtraModTrees`,
  serialized with `ManifestJson.Options`; curated in `overrides/*.json`; covered by
  `ModTreesTests.ExtraModTrees_round_trips_as_camelCase`)

- Game manifest `saveTypes` (`src/ModManager.Core/Manifest/GameManifest.cs` — `ManifestSaveType`
  `{ extension, label, kind }`, serialized with `ManifestJson.Options`; covered by
  `SaveTypesManifestTests.SaveTypes_round_trip_as_camelCase`)

- `GameEntry.saveOfferDismissed` (`src/ModManager.Core/GameEntry.cs` — the save-type offer's per-game, per-target
  "Don't ask" list, omitted when null; covered by
  `SaveOfferDismissalTests.SaveOfferDismissed_round_trips_as_camelCase_and_is_omitted_when_null`)

- `LaunchTarget.env` / `LaunchTarget.skipsAntiCheat` in the registry (`src/ModManager.Core/GameEntry.cs` — env is
  a dictionary whose KEYS are OS variable names and stay verbatim (`SteamAppId`), since `PropertyNamingPolicy`
  never touches dictionary keys; both omitted when unset; covered by
  `Ac8LaunchTests.Launch_target_env_and_skipsAntiCheat_round_trip_as_camelCase_with_env_names_kept_verbatim`)

- `hintsSeen` in app-settings.json (`src/ModManager.Core/HintsSeenFile.cs` — the onboarding hints a person
  dismissed, a string array merged in by `AppSettingsFile.WriteKey`; unknown ids kept; covered by
  `HintsSeenFileTests.Dismiss_round_trips_as_camelCase`)

- Holding record `meta.json` `anchors` (`src/ModManager.Core/Scanner.cs` — `DisabledMeta.Anchors`,
  `[{ plugin, anchor }]`: on Skyrim SE / Fallout 4 / Starfield, the Plugins.txt line each plugin sat below when it
  was turned off, so turning it on puts it back there; omitted when null, and an older record turns on at the end;
  covered by `PluginsTxtToggleTests.The_hold_record_names_the_anchors_in_camelCase`)

- Restore-point game archive `pluginsTxt` (`src/ModManager.Core/RestorePoints/RestorePointManifest.cs` —
  `PluginsTxtRecord { path, sha256 }`, the Plugins.txt captured at `games/<id>/plugins-txt/Plugins.txt` for Skyrim SE /
  Fallout 4 / Starfield; omitted when null; covered by
  `PluginsTxtRestorePointTests.The_record_round_trips_as_camelCase` and
  `RestorePointManifestTests.PluginsTxt_key_is_omitted_when_null_and_written_when_set`)

- `LibraryCheckLog` library-check.json (`src/ModManager.Core/LibraryCheck/LibraryCheckLog.cs` — what the library check
  fixed, skipped and when it last ran: `{ applied: [{ id, gameId, kind, utc, changes: [{ field, before, after }] }],
  skipped: [{ gameId, kind, fingerprint, utc }], lastRunUtc }`, written via `AtomicJson`, a torn file reads as empty;
  covered by `LibraryCheckApplyTests.The_log_round_trips_as_camelCase`)

- `StoredText` beside the English in Safe Clear's records (`src/ModManager.Core/Text/StoredText.cs`: `{ key, args, count }`, a sentence
  stored as key and data so it is composed in the reader's language; the English `reason` stays beside it for older builds): `InPlaceNote.text`
  and `ClearSkip.text` in the restore-point manifest, and `PatchDayRecord.restorePointErrorText` in the registry; each omitted when null,
  an older file loads with it null; covered by `StoredTextTests.InPlaceNote_text_round_trips_as_camelCase_and_is_omitted_when_null`,
  `StoredTextTests.ClearSkip_text_round_trips_as_camelCase_and_is_omitted_when_null` and
  `StoredTextTests.RestorePointErrorText_round_trips_as_camelCase_and_is_omitted_when_null`

- `SaveBundleManifest` bundle.json inside a `.626save` (`src/ModManager.Core/Transport/SaveBundle.cs`; covered by
  `SaveBundleTests.The_manifest_is_camelCase_on_disk`)
- `ProfileArchiveManifest`, the profile archive's manifest (`src/ModManager.Core/Transport/ProfileArchive.cs`; covered by
  `ProfileArchiveTests.The_manifest_is_readable_without_extracting_and_is_camelCase_on_disk`)
- `held.json`, a held backup's stamp `{ heldUtc }` (`src/ModManager.Core/Transport/PendingRestore.cs`, camelCase options;
  no test asserts its key case yet)

- `CatalogFile` translation catalogs `docs/l10n/<culture>/{app,core}.json` (`tools/L10n/CatalogFile.cs`: `{ schemaVersion, culture, entries: { <key>: { text, en, note } } }`, `note` omitted when null, entries ordinal-sorted, written atomically; covered by `CatalogFileTests.It_round_trips_as_camelCase_and_keeps_non_Latin_text_readable`)

- The L10n work file (`tools/L10n/Todo.cs`: `{ items: [{ catalog, key, english, en, context, forms: { required, english }, text }] }`, a scratch hand-off between `todo` and `merge`, written atomically, `forms` omitted for a plain key; covered by `TodoMergeTests.The_work_file_round_trips_as_camelCase`)

- `Reviewed` reviewed.json (`tools/L10n/Reviewed.cs` — per culture at `docs/l10n/<culture>/reviewed.json`: `{ schemaVersion, fields: { "app:Key": "sha256:<hash of en-hash + newline + text>" } }`, what the translation reviewer passed, written atomically; tool-only, never shipped; covered by `ExportApplyTests.Reviewed_round_trips_as_camelCase`)

- `docs/l10n/glossary.json` (`{ schemaVersion, keepEnglish: [...], terms: { "<term>": { "de-DE", "ru-RU", "zh-Hans" } } }`, the translators' term list, tool-input only, never shipped; covered by `GlossaryTests.The_glossary_round_trips_as_camelCase`)

- `LayoutReport`, a layout probe's report (`src/ModManager.Core/Diagnostics/LayoutReport.cs` — `<MMB_LAYOUT_PROBE>/<culture>/<surface>.<size>.json`, written via `AtomicJson`, a torn file loads as null; covered by `LayoutReportTests.Report_round_trips_as_camelCase`)

If you're adding a new on-disk shape and it isn't in this list, add it.
