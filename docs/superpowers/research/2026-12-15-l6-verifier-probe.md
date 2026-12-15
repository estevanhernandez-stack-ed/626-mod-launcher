# L6 verifier probe

Date: 2026-12-15. Task 13, step 5, of `docs/superpowers/plans/2026-12-15-l6-translate-lint-verify.md`.

## Result

All three cultures use the Opus fallback: `de-DE`, `ru-RU` and `zh-Hans`. The chunk size is one surface of up to about 150 keys.

The Translation Verification tool cannot review 626's catalog today. It cannot read a local dataset, it has no UI-copy rubric, it does not handle plural forms, and it has no `zh` language code. The tool's own tracker lists these gaps as open work.

## What was run

1. A throwaway German translation of the Settings surface (110 App keys). One Sonnet worker made it from `docs/l10n/worker-brief.md` in a scratch root outside the repo. It was never committed.
2. `L10n merge --culture de-DE` into the scratch root: 110 merged, 0 refused.
3. `L10n export --culture de-DE --surface Settings --all`: 110 fields, in RoRoRo's `fields` contract with `profile: "626-ui"`.
4. `ingest_translations` with the dataset's local path. The tool returned: `Translations file not found at: /workspace/C:/.../de-DE-Settings.json`. The tool runs remotely. It reads a URL, not a file on this machine.

## Why the probe stopped there

The tool reads a dataset only from a pushed URL. RoRoRo's `scripts/translate-cycle.py` records the same seam: commit and push the dataset, then ingest the raw GitHub URL. For 626, that means pushing each chunk's dataset to the public repository. For the probe, it means publishing a throwaway translation. That is Este's call, so the probe did not push.

The tool's open issue answers the probe's questions without a push. Issue #13 in `translation-verification` ("App-localization gate: what RoRoRo v1.27 (Phase D) needs") is open. It lists these as missing: incremental verify, scale, inline ingest, a UI-copy rubric, and plurals.

| Probe question | Answer | Evidence |
|---|---|---|
| Does ingest accept the `fields` dataset? | Only from a pushed URL | The local-path ingest failed; RoRoRo pushes a URL |
| Does it honor `profile: "626-ui"`? | No UI-copy rubric exists yet | Issue #13 lists it as missing; the rubric (`get_rubric`) is the Store-listing one |
| Chunk limit | Not measured | RoRoRo's 1,017 keys timed out; issue #13 lists scale as missing |
| `zh-Hans` | No `zh` code | `run_translation_review` lists fr, de, ru, pt-br, pl, es |
| Plural forms | Not handled | Issue #13 lists plurals as missing |

## Rulings

| Culture | Reviewer | Chunk |
|---|---|---|
| de-DE | Opus fallback | one surface, up to about 150 keys |
| ru-RU | Opus fallback | one surface, up to about 150 keys |
| zh-Hans | Opus fallback | one surface, up to about 150 keys |

The Opus fallback reviews each chunk against `docs/l10n/review-rules.md`. It writes verdicts in the tool's JSON schema, so `L10n apply` takes them the same way.

`Export` stays as it is. The `zh-hans` code and the `626-ui` profile wait for issue #13.

## Revisit when

Issue #13 lands inline ingest and a UI-copy rubric. Then re-run this probe on one surface per culture. A live URL probe is possible today if Este approves pushing one throwaway dataset to a scratch branch.
