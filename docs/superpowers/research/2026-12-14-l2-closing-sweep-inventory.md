# L2 closing sweep inventory: the last 50 segments in 20 files

Source: the scanner replica (`scratchpad/scan-sweep.py`, a copy of the line-for-line Python port `scan7c.py` of `CoreProseScanner`) over the 20 files on `core-prose-baseline.txt`, at master `c800eadf`, branch `feat/l2-closing-sweep`. **The replica matches the baseline exactly: 20 files, 50 segments, every per-file count equal.** No mismatch, so `CoreProseScanner.cs` was not needed as the tiebreaker. A second run of the replica over copies with a marker appended to each counted line found one line that a marker cannot clear (FolderNames.cs:78, see *Risks*).

**Result in one line: 0 keys, 0 resolvers, 0 leaves, 50 markers.** Every segment is a URL, a regex, a file name, a token, a catalog identity or an external system's option string. None is a sentence a person reads from Core. 47 of the 48 counted lines take a trailing `// not-prose:` marker. FolderNames.cs:78 takes a restructure (two consts) because a marker on that line is not recognised.

Class: UI = a person reads it in the App; AGENT = the MCP tool returns it; LOG = thrown or logged, never read by a person; INTERNAL = URL, regex, file name, token, identity, format string, catalog name matched by value; PERSISTED = written to disk (alone or as well); UNREAD = composed, no surface shows it.
Pin: PINNED = a test asserts the whole text; PARTIAL = Contains / StartsWith or the value in a theory; UNPINNED = nothing asserts it. Where the English is not changing (every row here), a pin only guards against an accidental edit.

Abbreviations: DIM `src/ModManager.Core/DirectInject.cs`, MVM `src/ModManager.App/ViewModels/MainViewModel.cs`, TP `src/ModManager.App/Tools/ToolsPanel.xaml`, CC `src/ModManager.App/Services/CoverCache.cs`.

## How text from these files reaches a person (read first)

It does not, with one exception that is data, not prose. Four routes carry these literals:

- **To another system.** URLs, request bodies and query strings go to CurseForge, Steam, Microsoft Store, Nexus and GitHub. Their words belong to those systems (`CurseForgeClient.cs:68, 79`, CC:56, 61, 99, `UpdatesView.xaml.cs:77`, `AddGameDialog.xaml.cs:487`).
- **To the disk, for another tool.** `ModEngine2Config` writes `external_dlls = ...` into Mod Engine 2's own `config.toml`.
- **Back into code, by value.** Catalog names, location tags, grouping keys and Steam product names are compared with `==`, `StartsWith` or a `Dictionary` key. Some are also persisted (`DirectInject.DisabledMeta.Name`, `ToolEntry.DisplayName` in the tool registry).
- **Nowhere.** Three throws and one `ToString` that no surface reads.

The one place a catalog string is both shown and compared is the **direct-inject and tool catalogs**. Rule 4 of `core-text.md` says a display label in a static table becomes a resolver. That rule does not apply here, and the reason is written once so the plan can cite it. A resolver reads the table in the current language, so the string would change when the person changes language. These two strings cannot change:

1. `KnownDirectInjectMod.DisplayName` becomes `DirectInjectMod.Name` (DIM:455), is written as the holding record's `name` (`DisabledMeta`, DIM:558, 590) and read back as the row's identity (DIM:913). `DirectInjectModConfigResolver` then finds the catalog entry by `m.DisplayName == modDisplayName` (lines 16, 55), reached from MVM:1098-1099 with `rep.Name`. A localized name would orphan every disabled direct-inject mod on a language switch, and the config pencil would vanish.
2. `KnownTool.DisplayName` is copied into `ToolEntry.DisplayName` and saved (`ToolIntake.cs:34, 44`, `ToolRegistry.Save` at :54), and `PickRunnable` matches it by value (`ToolIntake.cs:108`).

Both are therefore **MARK, never RESOLVER**. The precedent is already on the code: `DirectInject.cs:76` marks `LoaderName = "DLL mod loader"` as "identity, compared ... and persisted as DisabledMeta.Name", and 21 other lines carry "catalog name, matched by value" or "catalog title, a UE4SS product name".

## Per-segment table

| # | file:line | literal (excerpt) | class | reader evidence | action | pin |
|---|---|---|---|---|---|---|
| 1 | Catalog/KnownDirectInjectMod.cs:50 | `Seamless Co-op` | INTERNAL + PERSISTED + UI | row name via DIM:455; resolver match `DirectInjectModConfigResolver.cs:16, 55`; MVM:1099 | MARK `catalog name, matched by value and persisted as the row's name (DisabledMeta.Name)` | PINNED `KnownDirectInjectModTests.cs:12`, `DirectInjectModConfigResolverTests.cs:21, 44, 57, 87, 104` |
| 2 | :67 | `ERSS2 Frame Gen` | same | same | MARK, same text | PARTIAL (used in DirectInject tests) |
| 3 | :75 | `Ultrawide / Widescreen Fix` | same | same | MARK, same text | PARTIAL |
| 4 | :79 | `Modded regulation.bin` | same | same | MARK, same text | PARTIAL |
| 5 | :83 | `DLL mod loader` | same | same; duplicate of `DirectInject.LoaderName` (DIM:76) | MARK, same text | PARTIAL |
| 6 | CurseForgeRequests.cs:153 | `gameId={gameId}&searchFilter=...&pageSize=...` | INTERNAL | `SearchRequest` -> `CurseForgeClient.cs:68` -> HTTP | MARK `a CurseForge API query string, data for another system` | PARTIAL `CurseForgeSearchTests.cs:16` (`searchFilter=Black+Market+Shipyard`) |
| 7 | :154 | `{baseUrl}/v1/mods/search?{qs}` | INTERNAL | same | MARK `a CurseForge API request URL, data for another system` | PARTIAL `CurseForgeSearchTests.cs:14, 24` (prefix) |
| 8 | :182 | `{baseUrl}/v1/games?pageSize=...&index=...` | INTERNAL | `GamesRequest` -> `CurseForgeClient.cs:79` | MARK, same text as 7 | UNPINNED |
| 9 | EngineScan.cs:54 | `Stardew Valley.exe` | INTERNAL | `HasStardew` -> `EngineDetect.cs:28` returns `"smapi"` | MARK `the game's executable name` | UNPINNED (engine detection tests use the file indirectly) |
| 10 | FolderNames.cs:78 | `\\?\UNC\" + full[2..] : @` (a misparse of two path prefixes) | INTERNAL | `ExactPath` -> `HoldingName.cs:99` | RESTRUCTURE, not MARK: hoist the prefixes to two consts, see *Risks 2* | PARTIAL `HoldingNameTests.cs` (odd-segment names) |
| 11-20 | GameRequestUrl.cs:17-26 | the ten dropdown options of `game-request.yml` | INTERNAL (external form data) | `Build` -> `AddGameDialog.xaml.cs:487` -> opens a GitHub URL | MARK each `an exact option string of game-request.yml in 626-game-manifest, data for GitHub's form` | PARTIAL: 6 of 10 pinned in `GameRequestUrlTests.Build_maps_engine_key_to_the_exact_dropdown_option` (ue-pak, bethesda, fromsoft, minecraft, custom, unknown = Not sure). UNPINNED: bepinex, melonloader, smapi, source |
| 21 | Library/LibraryList.cs:94 | `steam://rungameid/{game.AppId}` | INTERNAL | `StoreLaunch.UrlFor` -> `LibraryViewModel.cs:237, 871` -> shell launch | MARK `a launch URI` (existing wording, used 3 times) | PINNED `LibraryListTests.A_store_install_launches_through_its_own_store` |
| 22 | Manifest/EmbeddedGameManifest.cs:26 | `embedded games-manifest.json stream was null` | LOG (unreachable) | thrown inside `Lazy`; `EffectiveManifest.cs:22`, `ManifestIdLookup.cs:78`. The csproj embeds the file (`ModManager.Core.csproj:22`) and `EmbeddedGameManifestTests` reads 17 games | MARK `packaging-defect guard, the build embeds the resource; never reaches a person` | UNPINNED |
| 23 | :29 | `games-manifest.json failed to deserialize` | LOG (unreachable) | same | MARK, same text | UNPINNED |
| 24 | ModEngine2Config.cs:24 | `^[ \t]*external_dlls[ \t]*=...` | INTERNAL | `DllsRe`, used at :74 | MARK `a regex over Mod Engine 2's config.toml` | PARTIAL `ModEngine2ConfigTests` (the commented-example case, :103-104) |
| 25 | :77 | `external_dlls = []` | PERSISTED | `WriteExternalDlls` rewrites the user's TOML for ModEngine 2 to read | MARK `written into Mod Engine 2's own config.toml, never localized` | PARTIAL `ModEngine2ConfigTests.cs:17` (fixture text) |
| 26 | :78 | `external_dlls = [ ` | PERSISTED | same | MARK, same text | PARTIAL |
| 27 | :90 | `[ \t]*=[ \t]*(true|false)` | INTERNAL | `BoolField` | MARK `a regex over Mod Engine 2's config.toml` | PARTIAL (round-trip tests) |
| 28 | ModEngine2Listing.cs:31 | `mod engine 2` | INTERNAL | a location tag compared at `OffBoardingHydrator.cs:108`, `RestorePointEngine.cs:175, 515`, `RestorePointRemainder.cs:350`, each already marked | MARK `a location tag matched against listing rows` (existing wording) | PINNED `ModListingTests.cs:63` |
| 29 | ModUninstall.cs:344 | `ModUninstall_Left_{Plurals.Category(...)}` | INTERNAL | the table key, read by `CoreText.FormatInvariant` at :346 | MARK `the table key, composed from the plural category` | PINNED `ModToggleUninstallTextTests.cs:154, 159` (`ModUninstall_Left_one` / `_other`) |
| 30 | Nexus/NexusModPage.cs:20 | `https://www.nexusmods.com/{nexusDomain}/mods/{modId}` | INTERNAL | `UpdatesView.xaml.cs:77`, `SaveBundle.cs:328` | MARK `a Nexus page URL` | PINNED `NexusModPageTests.cs:9` |
| 31 | Nexus/NexusTokenSet.cs:22 | `NexusTokenSet { AccessToken = <redacted>, ... }` | LOG (UNREAD) | the record's `ToString`; no caller formats one into a log or a surface | MARK `debugger text that redacts the secrets; no surface shows it` | PARTIAL `NexusTokenSetTests.ToString_redacts_secret_tokens` (:40-46) |
| 32 | PakClassifier.cs:17 | `^pakchunk\d+.*-Windows[A-Za-z]*\.pak$` | INTERNAL | `IsShippingPakName` -> `BaseGameFiles.cs:185, 463` | MARK `a regex over a file name` | PINNED `PakClassifierTests` (:8-10, 43-64) |
| 33 | PendingUpdateGroups.cs:67 (2 segments) | `nexus:{...}:{id}` | INTERNAL | the `PendingUpdateGroup.Key`; only the grouping dictionary reads it (:55-62). No App or Mcp read of `.Key` | MARK once for the line: `a grouping key, compared by value, never shown` | UNPINNED (no test names the key text) |
| 34-35 | RealPath.cs:89, 90 | `\\?\UNC\", ...) return @` / `\\?\", ...) \|\| p.StartsWith(@` (two misparses of `StripPrefix`) | INTERNAL | private `StripPrefix`; Windows path prefixes | MARK each `a Windows path prefix` (the replica clears both with a marker) | UNPINNED directly; `RealPathTests` exercise `\\?\` paths |
| 36 | SteamCdn.cs:13 | `https://cdn.cloudflare.steamstatic.com/steam/apps/{id}/library_600x900.jpg` | INTERNAL | `PortraitCoverUrl` -> CC:61 | MARK `a Steam CDN URL` | PINNED `SteamCdnTests.PortraitCoverUrl_builds_the_public_library_600x900_path` |
| 37 | :20 (2 segments) | `{\"ids\":[{\"appid\":` and `}],\"context\":{\"language\":\"english\",` | INTERNAL | request body of `GetItemsUrl` -> CC:99 | MARK once for the line: `a Steam store API request body, data for another system; the language is the API's parameter, not ours` | PARTIAL `SteamCdnTests.GetItemsUrl_targets_the_store_browse_api_with_the_appid` (`include_assets`, the appid) |
| 38 | :21 | `\"country_code\":\"US\"},\"data_request\":...` | INTERNAL | same | MARK, same text | PARTIAL (same test) |
| 39 | SteamInstall.cs:24 | `appmanifest_{appId}.acf` | INTERNAL | `BuildIdFor` -> `EditedGameFile.cs:37`, DIM:194, 292, 796 | MARK `a Steam manifest file name` | PARTIAL `EditedGameFileTests.cs:41, 64` (the fixture writes the same name) |
| 40 | Stores/MicrosoftStoreArt.cs:68 | `https://displaycatalog.mp.microsoft.com/v7.0/products/{storeId}?market=US&languages=en-US` | INTERNAL | `CatalogUrl` -> CC:56 | MARK `a Microsoft Store catalog URL; market and languages are the API's parameters` | PINNED `MicrosoftStoreArtTests.The_catalog_url_asks_for_the_product_by_id` |
| 41 | Stores/SteamNonGames.cs:28 | `Steam Linux Runtime` | INTERNAL | `NamePrefixes`, `StartsWith` against `game.Name` (Steam's own appmanifest name) -> `StoreDiscovery.cs:37` | MARK `Steam's own product name, matched by value against the manifest` | PARTIAL `StoreDiscoveryTests.A_steam_runtime_or_redistributable_is_never_offered` (:75-79) |
| 42 | :29 | `Steamworks Common Redistributables` | INTERNAL | same | MARK, same text | PARTIAL (same theory, :75) |
| 43 | Tools/ToolCatalog.cs:41 | `WSE Save Editor` | INTERNAL + PERSISTED + UI | shown on the tool chips (TP:36, 53, 61, 74, 81); copied into `ToolEntry.DisplayName` and saved (`ToolIntake.cs:34, 44`); matched at :108 | MARK `catalog title, a third-party product name, matched by value and persisted in the tool registry` | PINNED `ToolCatalogTests.cs:11` |
| 44 | :51 | `save editor` | INTERNAL | `ZipFilenameHints`, a lowercase substring of the zip name | MARK `matched against a zip file name` | UNPINNED by text (`Every_entry_has_at_least_one_zip_filename_hint` counts only) |
| 45 | :59 | `RimmyCode (WSE Project)` | UNREAD | `KnownTool.Author`: no App, Mcp or Core read of it (grep `Author` in `src/ModManager.App/Tools`, `src/ModManager.Mcp`, `src/ModManager.Core/Tools`) | MARK `attribution, the author's own name for their project` | PARTIAL `ToolCatalogTests.cs:16` (`Contains("RimmyCode")`) |
| 46 | :63 | `WSE Save Fix` | INTERNAL + PERSISTED + UI | as 43 | MARK, same text as 43 | PARTIAL (`Catalog_has_wse_save_fix_entry_for_windrose`) |
| 47 | :73 | `save fix` | INTERNAL | as 44 | MARK, same text as 44 | UNPINNED |
| 48 | :85 | `RimmyCode (WSE Project)` | UNREAD | as 45 | MARK, same text as 45 | PARTIAL `ToolCatalogTests.cs:26` |

Rows 11-20 are ten segments, so the table has 48 rows for 50 segments (rows 33, 34-35, 37 hold the extra). Count check: rows 1-9 = 9, row 10 = 1, rows 11-20 = 10, rows 21-23 = 3, rows 24-27 = 4, rows 28-32 = 5, row 33 = 2, rows 34-35 = 2, rows 36-42 = 7 + one extra for line 20's two segments = 8, rows 43-48 = 6. Total: 9 + 1 + 10 + 3 + 4 + 5 + 2 + 2 + 8 + 6 = 50.

### Catalog tables, entry by entry

| Table | Entry | Display label a person reads, or a name matched by value? | Verdict |
|---|---|---|---|
| `KnownDirectInjectMod.Catalog` | all five flagged `DisplayName`s | Both. Shown as the row's name, and used as identity (persisted, then matched by `DirectInjectModConfigResolver`). `ReShade` is a one-word product name the fence never sees. | MARK. Never RESOLVER: a language switch would orphan disabled mods. |
| `ToolCatalog` | `WSE Save Editor`, `WSE Save Fix` | Both. Product names of a third party, copied into the saved tool registry, matched at `ToolIntake.cs:108`. | MARK. |
| `ToolCatalog` | `save editor`, `save fix` | Matched by value only (zip-name substrings). | MARK. |
| `ToolCatalog` | `Author` x2 | Neither today. Unread. Attribution, the author's own name. | MARK. |
| `EmbeddedGameManifest` | the two throw messages | Neither. A guard for a build defect. | MARK. |
| `SteamNonGames` | the two name prefixes | Matched by value against Steam's own `appmanifest` name. Never shown. | MARK. |

## GameRequestUrl (10) and CurseForgeRequests (3)

**What the external form expects.** `gh api repos/estevanhernandez-stack-ed/626-game-manifest/contents/.github/ISSUE_TEMPLATE/game-request.yml` (read 2026-12-14) holds a required dropdown `engine` whose options are exactly: `Not sure`, `ue-pak (Unreal .pak)`, `bethesda (Creation Engine — esp/esl/bsa)`, `bepinex (Unity — BepInEx)`, `melonloader (Unity — MelonLoader)`, `smapi (Stardew)`, `source (Source engine — vpk)`, `fromsoft (Souls / Mod Engine)`, `minecraft (jar mods)`, `custom / other`. The ten literals at `GameRequestUrl.cs:17-26` match those options byte for byte, em-dash (U+2014) included. GitHub drops a prefill value that is not an exact option, silently, so a translation would not fail loudly: the engine field would just arrive empty on the maintainer's side. English is the maintainer's language and the form's language. MARK each of the ten lines. The prefilled title prefix `"[game] "` (:34) matches the form's `title: "[game] "`; it is one word, the fence does not count it, and it needs no marker.

**CurseForgeRequests.** Lines 153, 154 and 182 are URL and query-string builders for the CurseForge REST API. `searchFilter`, `pageSize`, `gameId` and `index` are that API's parameter names. MARK. The API key and header names (:73-81) are data too and are not counted.

## Hand-convert pass (what the fence cannot see)

The fence counts a literal only when it has a space and two words. I listed every string literal in the 20 files (about 200 lines) and read each. No raw `"""` string exists in any of the 20 files. The two verbatim strings that the scanner misparses (`ModEngine2Config.cs:26, 84`, regexes with `""`) count 0 and are data. No multi-line verbatim string exists.

| file:line | literal | read by a person? | verdict |
|---|---|---|---|
| `ModUninstall.cs:359` | `" and "` and `", "` in `JoinAnd` | Yes: the held-folder list inside the `ModUninstall_Left_*` sentence | LEAVE. Already a named L6 carry in the code comment at :357 ("a list needs the language's own conjunction"). One word, so the fence cannot count it. Do not convert in this PR. |
| `ModUninstall.cs:278, 284` | two `InvalidOperationException` sentences | No: unreachable by construction | Already marked. |
| `GameRequestUrl.cs:34` | `"[game] "` | Only the maintainer, in the issue title | LEAVE (matches the form's title prefix). |
| `KnownDirectInjectMod.cs:67, 76, 80, 84` | `(unknown)`, `(community)`, `(varies)`, `(community)` as `Author` | No: `KnownDirectInjectMod.Author` is read by nothing (grep of `src/ModManager.Core/Catalog`, `DirectInject.cs`, App, Mcp) | LEAVE. See *Risks 5*. One word each, so uncounted. |
| `KnownDirectInjectMod.cs:44, 50, 67, 75, 79, 83` `chip:` values | `graphics`, `co-op`, `upscaler`, `display`, `gameplay`, `dll` | Not as written. `DirectInjectMod.Kind` is a classifier token matched at `MainViewModel.cs:1465` and `MpCompat.cs:25` | LEAVE (token). |
| `ToolCatalog.cs`, `KnownDirectInjectMod.cs` | `ToolId`, `Engine`, `ModId`, `SteamAppId`, file names, URLs | No: identity and detection data | LEAVE. |
| `ModEngine2Config.cs:61-63` | `{ enabled = `, `, name = "`, `, path = "` | No: TOML written for ModEngine 2 | LEAVE (uncounted, no spaces in two words). |
| `ModEngine2Listing.cs:28` | `Class = "both"` | No: a class tag | LEAVE. |
| `MicrosoftStoreArt.cs:86` | `"Poster"` | No: the catalog API's `ImagePurpose` value | LEAVE. |

Result: **no literal that a person reads is hidden from the fence in these 20 files.** Nothing to convert by hand.

## Summary table (rows are lines of the baseline, so counts are segments)

Counts are segments. "MARK" includes FolderNames.cs, which is cleared by two consts instead of a marker (the count of segments it removes is the same).

| file | segments | MARK | KEY | RESOLVER | LEAVE |
|---|---|---|---|---|---|
| Catalog/KnownDirectInjectMod.cs | 5 | 5 | 0 | 0 | 0 |
| CurseForgeRequests.cs | 3 | 3 | 0 | 0 | 0 |
| EngineScan.cs | 1 | 1 | 0 | 0 | 0 |
| FolderNames.cs | 1 | 1 (hoist) | 0 | 0 | 0 |
| GameRequestUrl.cs | 10 | 10 | 0 | 0 | 0 |
| Library/LibraryList.cs | 1 | 1 | 0 | 0 | 0 |
| Manifest/EmbeddedGameManifest.cs | 2 | 2 | 0 | 0 | 0 |
| ModEngine2Config.cs | 4 | 4 | 0 | 0 | 0 |
| ModEngine2Listing.cs | 1 | 1 | 0 | 0 | 0 |
| ModUninstall.cs | 1 | 1 | 0 | 0 | 0 |
| Nexus/NexusModPage.cs | 1 | 1 | 0 | 0 | 0 |
| Nexus/NexusTokenSet.cs | 1 | 1 | 0 | 0 | 0 |
| PakClassifier.cs | 1 | 1 | 0 | 0 | 0 |
| PendingUpdateGroups.cs | 2 | 2 (one marker) | 0 | 0 | 0 |
| RealPath.cs | 2 | 2 | 0 | 0 | 0 |
| SteamCdn.cs | 4 | 4 (3 markers) | 0 | 0 | 0 |
| SteamInstall.cs | 1 | 1 | 0 | 0 | 0 |
| Stores/MicrosoftStoreArt.cs | 1 | 1 | 0 | 0 | 0 |
| Stores/SteamNonGames.cs | 2 | 2 | 0 | 0 | 0 |
| Tools/ToolCatalog.cs | 6 | 6 | 0 | 0 | 0 |
| **total** | **50** | **50** | **0** | **0** | **0** |

Edit count: 47 trailing markers on 47 lines, plus the FolderNames restructure (two new `private const string` lines and one rewritten line). Keys proposed: **0**. `CoreStrings.resx`, `conversion-ledger.txt` and `CoreTextKeyTests` do not move.

## Proposed task split for the plan

Keep it to three tasks. There is no key task.

1. **Markers and the FolderNames hoist.** Add the 47 trailing markers (text in the table, one wording per kind, reused from the 21-line precedent where one exists). In `FolderNames.cs` add `private const string ExtendedPrefix = @"\\?\";` and `ExtendedUncPrefix = @"\\?\UNC\";` and rewrite line 78 to use them. Run the fence with `MMB_UPDATE_BASELINE=1` once, read the diff (every one of the 20 lines must go, and nothing else must move), and commit `core-prose-baseline.txt` empty. `CoreProseFenceTests` baseline run: `dotnet test tests/ModManager.Tests/ModManager.Tests.csproj -c Release --artifacts-path dist/inv-art --filter FullyQualifiedName~CoreProseFence`. Review line by line that no marker changed a statement (comment-only edits, except FolderNames).
2. **The fence at zero.** `CoreProseFenceTests.Core_holds_exactly_the_baseline_of_English_sentences` has `Assert.True(actual.Count > 0, "Found no prose in Core at all; the scanner is broken.")`, which fails at zero. Remove that line. The vacuity floor in the spec is "scanned at least 100 files, and a planted fixture string counts", and the test class already has both (`scanned >= 100`, `The_scanner_counts_a_planted_sentence`, `The_scanner_skips_what_is_not_shown_to_a_person`). Delete the stale baseline file's lines so the file is empty, keep the file (the test reads it). Optional, small: pin the four unpinned `GameRequestUrl` options (bepinex, melonloader, smapi, source) with four `InlineData` rows in `Build_maps_engine_key_to_the_exact_dropdown_option`, because the markers now say "exact option string" and only 6 of 10 are tested.
3. **Docs.** `core-text.md`: one bullet for the verbatim-backslash trap (a marker is ignored on a line that holds an odd number of verbatim strings ending in `\`; hoist the literals to a const) and one bullet that closes the loop (the baseline is zero, a new sentence fails the day it is written). `docs/superpowers/specs/2026-12-13-l2-core-text-design.md`: mark the exit criterion met and the "fence stands at 0 lines in 0 files" line, list the L6 carries from this sweep (below). The PR body and the dashboard decision log.

## Risks and latent issues (listed, not fixed)

1. **The fence test cannot pass at zero as written.** `CoreProseFenceTests.cs`, line `Assert.True(actual.Count > 0, "Found no prose in Core at all; the scanner is broken.")`. After the sweep `actual` is empty and the test fails. Task 2 fixes it. A failure here reads as a scanner bug, not as success.
2. **A marker cannot clear `FolderNames.cs:78`.** `HasMarker` counts unescaped quotes before `// not-prose` and needs an even number. On a line with `@"\\?\UNC\"` the closing quote follows a backslash and is not counted, so the line has an odd count and the marker is ignored. The replica proved it (the only leftover after marking all 48 lines). The scanner also misparses the line: the counted "segment" is `\\?\UNC\" + full[2..] : @`, which is code. Hoisting the two prefixes to consts is behavior-neutral and drops the count; the replica reads 0 for the rewritten line and for the two const lines. `RealPath.cs:89-90` has the same literals and does take a marker (even count there, by luck of the layout). A future edit to either line could flip it, which `core-text.md` should say.
3. **`GameRequestUrl` has no drift check against the form.** The form lives in another repo. The ten strings match it today (read through `gh api`, 2026-12-14), but a rename there is silent: GitHub drops the value and the field arrives empty. 4 of the 10 options are unpinned in tests (bepinex, melonloader, smapi, source).
4. **Display identity in the catalogs is English for good until an id/label split exists.** "Ultrawide / Widescreen Fix", "Modded regulation.bin" and "DLL mod loader" are generic descriptions a person reads as the row name, not product names. They cannot be keyed without orphaning persisted records. This is an L6 carry. Also, "DLL mod loader" is written twice (`KnownDirectInjectMod.cs:83` and `DirectInject.LoaderName` at DIM:76); no test pins that the two are equal, and the resolver and the listing compare them.
5. **Unread placeholder strings.** `KnownDirectInjectMod.Author` values "(unknown)", "(varies)", "(community)" and `KnownTool.Author` ("Attribution string for honor-the-builders surfaces" in the doc comment) are read by no surface. If an attribution line is ever added, "(unknown)" becomes an English parenthetical in front of a person and needs a key at that point.
6. **`JoinAnd` in `ModUninstall.cs:359`** joins held folders with the English `" and "` inside a keyed sentence. Already named as an L6 carry in the code, so it stays out of this PR.
7. **`EmbeddedGameManifest` throws would surface raw.** Both exceptions sit in a `Lazy` initializer and would reach `ErrorRemedy`'s default arm as a `TypeInitializationException`-wrapped English message. The build embeds the file and a test reads 17 games, so it is unreachable in a shipped build. MARK is right, a key would be wasted.

## What the fence reads after the sweep

- `core-prose-baseline.txt`: zero lines (an empty file, which `ReadAllLines` plus `.Where(l => l.Length > 0)` reads as an empty dictionary). With `MMB_UPDATE_BASELINE=1` the test writes a single `\n`.
- `Actual(out scanned)`: 0 files with a count above zero, outside the five exempt files (`GameDefinitionPrompt.cs`, `ThemePrompt.cs`, `Agent/AgentWriteRules.cs`, `AgentTool/DataRootProbe.cs`, `AgentTool/AgentToolInstall.cs`). `diffs` is empty, so the test passes, provided task 2 removed the `actual.Count > 0` assertion.
- The exit criterion in the spec ("baseline is zero outside the exempt list, and asserted") is then met, and the fence stays.
