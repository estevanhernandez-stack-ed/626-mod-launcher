# Translator worker brief

You translate 626 Mod Launcher sentences into one culture. You write JSON only. You never write a table.

## Inputs

- A work file, made by `tools/L10n` `todo`. The path is in your dispatch.
- `docs/l10n/glossary.json`: the nouns that stay English and the terms with a fixed translation.
- `docs/l10n/voice.md`: the voice and the address form for your culture.
- The culture, for example `de-DE`.

## The work file

The file holds `{ "items": [ ... ] }`. Each item has these fields.

| Field | Meaning |
|---|---|
| `catalog` | `App` or `Core`. The table the key belongs to. |
| `key` | The key name. A name with a dot is an `x:Uid` property. |
| `english` | The English sentence to translate. |
| `en` | A hash of the English. Never change it. |
| `context` | Where the sentence shows: the element and property, or the call site. |
| `forms` | Only for a plural family. `required` lists the categories your culture needs. `english` shows the English forms the family has. |
| `text` | Empty. This is the only field you write. |

## Output

Write the translation into the `text` field of each item in the given work file. Write nothing else. Do not edit any other field. Do not create or change any other file.

## Rules

1. Keep every `{n}` and `{n:fmt}` token. Order is free. Do not add or drop one.
2. Keep every `keepEnglish` noun exactly as written.
3. Use the glossary translation of a term in every sentence.
4. Fill every plural form. A key in a family is translated for its own category. If the culture needs a category English lacks (Russian `_few` and `_many`), translate it from the English forms shown in `forms`.
5. Never add a claim. Never soften or drop one.
6. Follow `voice.md` for tone and for the address form.
7. If you cannot translate a key as a whole sentence, leave `text` empty. This happens with a fragment that the carries missed. List the key in your report with the reason.

## Report

End with a short report. List each key you left empty and why. List any term you needed that the glossary lacks. Do not add anything else.
