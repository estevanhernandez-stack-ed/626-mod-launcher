#!/usr/bin/env python3
"""Export the Store listing translations as one JSON for the translation verification gate.

Reads docs/store/listing/listing-copy.md (the English source) and the per-language
listing-copy-<code>.md sheets beside it, and writes docs/store/listing/listing-translations.json:
every field with the English source beside each translation, its Partner Center cap, and the
generating commit. The gate ingests that file from this public repo by URL. Corrections are
edits to the per-language sheets, then a re-run of this script.

Run from the repo root:

    python scripts/export-listing-translations.py

Modeled on RoRoRo's exporter (ROROROblox/scripts/export-listing-translations.py), with two
fields it lacks: screenshot captions and keywords, which this listing translates.
"""
from __future__ import annotations

import datetime
import json
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
LISTING = ROOT / "docs" / "store" / "listing"
LANGUAGES = ["de", "ru", "zh-hans"]
# The what's-new version the sheets carry. Step it with the sheets, every release: a stale
# value here silently pairs one release's English with another's translations.
WHATS_NEW_VERSION = "0.31.0.0"

# Product nouns and UI strings that stay exactly as written in every language. The app's UI is
# English, so a path the reader must click is English too.
UNTRANSLATED = [
    "626 Mod Launcher", "626Labs", "626Labs LLC", "Nexus Mods", "Nexus", "Steam", "EA app",
    "Game Pass", "Bethesda", "Skyrim Special Edition", "Fallout 4", "Starfield", "Plugins.txt",
    "INI", ".zip", ".7z", ".rar", "Check my library", "Undo", "Help", "Settings",
    "Show tips again",
]

# (json key, heading prefix in the sheets, whole-field cap, per-line cap, max lines)
FIELDS = [
    ("shortDescription", "## Short description", 270, None, None),
    ("longDescription", "## Long description", 10000, None, None),
    ("features", "## Product features", None, 200, 20),
    ("whatsNew", "## What's new in this version", 1500, None, None),
    ("copyright", "## Copyright", 200, None, None),
    ("screenshotCaptions", "## Screenshot captions", None, 200, 7),
    ("keywords", "## Keywords", None, 30, 7),
]


def block_after_heading(text: str, heading_prefix: str, path: Path) -> str:
    """The first fenced block after the heading line starting with heading_prefix."""
    lines = text.splitlines()
    for i, line in enumerate(lines):
        if line.startswith(heading_prefix):
            rest = "\n".join(lines[i + 1 :])
            m = re.search(r"```\n(.*?)```", rest, re.DOTALL)
            if not m:
                raise SystemExit(f"{path.name}: no fenced block under '{heading_prefix}'")
            return m.group(1).strip()
    raise SystemExit(f"{path.name}: heading '{heading_prefix}' not found")


def sheet(code: str | None) -> dict[str, str]:
    path = LISTING / ("listing-copy.md" if code is None else f"listing-copy-{code}.md")
    text = path.read_text(encoding="utf-8")
    return {key: block_after_heading(text, heading, path) for key, heading, *_ in FIELDS}


def check(key: str, value: str, cap, line_cap, max_lines, label: str) -> None:
    if cap is not None and len(value) > cap:
        raise SystemExit(f"{label}/{key}: {len(value)} chars exceeds cap {cap}")
    lines = value.splitlines()
    if line_cap is not None:
        for n, line in enumerate(lines, 1):
            if len(line) > line_cap:
                raise SystemExit(f"{label}/{key} line {n}: {len(line)} exceeds {line_cap}")
    if max_lines is not None and len(lines) > max_lines:
        raise SystemExit(f"{label}/{key}: {len(lines)} lines, the most allowed is {max_lines}")


def main() -> None:
    commit = subprocess.run(
        ["git", "rev-parse", "--short", "HEAD"], cwd=ROOT, capture_output=True, text=True
    ).stdout.strip()

    en = sheet(None)
    translations = {code: sheet(code) for code in LANGUAGES}

    fields = []
    for key, _heading, cap, line_cap, max_lines in FIELDS:
        check(key, en[key], cap, line_cap, max_lines, "en")
        per_language = {}
        for code in LANGUAGES:
            check(key, translations[code][key], cap, line_cap, max_lines, code)
            if key in ("features", "screenshotCaptions") and (
                len(translations[code][key].splitlines()) != len(en[key].splitlines())
            ):
                raise SystemExit(f"{code}/{key}: line count differs from the English")
            per_language[code] = translations[code][key]
        entry: dict = {"field": key, "en": en[key], "translations": per_language}
        if cap is not None:
            entry["charCap"] = cap
        if line_cap is not None:
            entry["perLineCharCap"] = line_cap
        if key == "whatsNew":
            entry["version"] = WHATS_NEW_VERSION
        if key == "features":
            entry["note"] = "One feature per line; Partner Center takes each line as one entry."
        if key == "screenshotCaptions":
            entry["note"] = ("One caption per line, paired by position with screenshots of the "
                             "English UI.")
        if key == "keywords":
            entry["note"] = ("Search terms, one per line. Not a translation of the English list "
                             "term for term: what a player in that market types. Never another "
                             "product's name.")
        fields.append(entry)

    payload = {
        "product": "626 Mod Launcher",
        "storeId": "9N53V6RRJK95",
        "sourceLanguage": "en",
        "languages": LANGUAGES,
        "sourceCommit": commit,
        "generatedUtc": datetime.datetime.now(datetime.timezone.utc)
        .replace(microsecond=0)
        .isoformat(),
        "sourceOfTruth": "docs/store/listing/listing-copy*.md - corrections are edits there, then re-run this script",
        "untranslatedTokens": UNTRANSLATED,
        "fields": fields,
    }

    out = LISTING / "listing-translations.json"
    out.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8",
                   newline="\n")
    print(f"wrote {out.relative_to(ROOT)} - {len(fields)} fields x {len(LANGUAGES)} languages, commit {commit}")


if __name__ == "__main__":
    main()
