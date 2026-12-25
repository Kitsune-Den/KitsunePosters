"""Builds KitsunePosters/Config/Localization.csv from tools/loc/<language>.json.

    python tools/build_localization.py          check everything, then write the CSV
    python tools/build_localization.py --check  check only, and that the CSV is up to date

english.json decides the keys and their order. Edit the JSON files, never the CSV.
Nothing is written while any language has a missing or extra key, a different set of
{0} placeholders, a long dash, a line break, or a keyword (fit, stretch, 90 ...) that
got translated: players have to type those exactly.
"""
import csv
import io
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "KitsunePosters" / "Config" / "Localization.csv"
LANGUAGES = ["english", "german", "spanish", "french", "italian", "japanese", "koreana",
             "polish", "brazilian", "russian", "turkish", "schinese", "tchinese"]
# Typed by the player or names of commands, sites and formats: the same in every language.
LITERALS = ["fit", "stretch", "90", "180", "270", "PNG", "JPG", "Kitsune", "1x1", "2x2", "3x2", "2x3",
            "kpadmin domains", "kposters", "i.imgur.com"]


def words(text, literal):
    return len(re.findall(r"(?<![A-Za-z0-9])" + re.escape(literal) + r"(?![A-Za-z0-9])", text))


def main():
    texts = {lang: json.loads((ROOT / "tools" / "loc" / f"{lang}.json").read_text(encoding="utf-8")) for lang in LANGUAGES}
    english = texts["english"]
    problems = []
    for lang, table in texts.items():
        problems += [f"{lang}: {key} is missing" for key in english if not table.get(key, "").strip()]
        problems += [f"{lang}: {key} is not in english.json" for key in table if key not in english]
        for key, text in table.items():
            source = english.get(key, "")
            if sorted(re.findall(r"\{\d\}", text)) != sorted(re.findall(r"\{\d\}", source)):
                problems.append(f"{lang}: {key} has other placeholders than the English")
            if re.search("[\u2013\u2014\r\n]", text):
                problems.append(f"{lang}: {key} has a long dash or a line break")
            for literal in LITERALS:
                if words(source, literal) and not words(text, literal):
                    problems.append(f"{lang}: {key} lost '{literal}'")
    if problems:
        print("\n".join(problems))
        print(f"{len(problems)} problems, nothing written")
        return 1

    buffer = io.StringIO()
    writer = csv.writer(buffer, lineterminator="\n")
    writer.writerow(["Key", "File", "Type", "UsedInMainMenu", "NoTranslate"] + LANGUAGES)
    for key in english:
        kind = ["UI", "Tooltip"] if "kposters" in key else ["blocks", "Block"]
        writer.writerow([key] + kind + ["", ""] + [texts[lang][key] for lang in LANGUAGES])
    built = buffer.getvalue()
    if "--check" in sys.argv:
        current = OUT.read_text(encoding="utf-8") if OUT.exists() else ""
        if current != built:
            print("Localization.csv is out of date: run tools/build_localization.py")
            return 1
    else:
        OUT.write_bytes(built.encode("utf-8"))
    print(f"{len(english)} keys, {len(LANGUAGES)} languages: ok")
    return 0


if __name__ == "__main__":
    sys.exit(main())
