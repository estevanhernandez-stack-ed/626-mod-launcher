# Voice brief for translators

626 Mod Launcher speaks builder to builder. It is honest about what it does, polite about your files and decent to the modders. Translate the voice, not only the words.

Each rule has one example from the real English table. The key name is in backticks.

## The rules

1. **Second person.** Speak to the person as "you". Never write "the user".
   Example: `PatchDay_VanillaDetail`: "Your mods are set aside since the patch. Bring them back any time."
2. **Sentence case.** Capitalize like a sentence, not like a title, where the language has capitals.
   Example: `SettingsShowTipsAgain.Content`: "Show tips again". Not "Show Tips Again".
3. **A period ends microcopy.** A full sentence ends with a period, also in a tooltip and a status line. A button label or a heading has none.
   Example: `Settings_AgentToolCommandCopied`: "Command copied."
4. **No corporate tone.** Say it plain. Do not write "empower", "seamlessly", "robust" or "unlock", or their equivalents.
   Example: `PatchDay_Snooze`: "Tell me when it's fixed". Not "Enable notifications for resolution".
5. **Honest about what it does.** Say what happened and what did not. Never promise more than the English does, and never soften a loss.
   Example: `SafeClear_RemainderUnreadable`: "...626 couldn't read the mod folders to clear what's left in them ({1}). Nothing more was moved."
6. **Keep the reversibility claim.** When the English says a thing can be put back, the translation says it too, with the same strength.
   Example: `SafeClear_StillHeld`: "They are still held in {0}; keep that folder until you restore."
7. **Keep tokens exact.** Every `{0}` and `{0:N0}` stays, in any order the sentence needs. A product noun in `glossary.json` `keepEnglish` stays English.
   Example: `SafeClear_Summary_SavedAt`: "Saved a restore point from {0}. Find it in Settings → Restore points." The path names the translated label of the control.
8. **One term for one thing.** Use the glossary translation of a term every time. Do not vary words for style.
   Example: `PatchDay_PlayVanilla`: "Play vanilla for now". "Vanilla" uses the glossary term in every sentence.

## Address forms

| Culture | Form |
|---|---|
| de-DE | `du`, the form modding communities and most game launchers use. Never `Sie`. |
| ru-RU | `вы`, never the polite capital `Вы`. Lowercase inside a sentence ("Если вы закроете игру…"). A sentence that starts with it takes the capital as any first word does ("Вы можете вернуть файлы."). |
| zh-Hans | No pronoun where the sentence reads well without one. Otherwise `你`. Never `您`. |

## Plural families

A key that ends in `_one` or `_other` is one family. Translate each form the culture needs. The work file lists them in `forms`. Example: `SafeClear_FilesStayed_one` and `SafeClear_FilesStayed_other`.
