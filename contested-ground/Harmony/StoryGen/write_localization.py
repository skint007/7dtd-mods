#!/usr/bin/env python3
"""Writes the story POIs' rows of Config/Localization.csv from lore.py.

The rows it writes replace any with the same key; everything else is kept as it is (other story keys such as
cgStoryCategory belong to other code). Run it after editing lore.py.
"""
import csv
import io
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import lore  # noqa: E402

CSV = Path(__file__).resolve().parents[2] / "Config" / "Localization.csv"


def rows():
    out = []
    for key, name in lore.POIS.items():
        out.append([key, "POI", "POIName", "", "x", "", name])
    for key, text in lore.UI.items():
        out.append([key, "UI", "Menu" if "GroundZeroSpecials" in key else "Buff" if "ThickAir" in key else "UI", "", "", "", text])
    for key, (name, desc) in lore.ITEMS.items():
        kind = ("blocks", "Block") if key.startswith(("cgStoryCase", "cgStoryClinicRecords", "cgStoryAirSampler",
                                                       "cgStoryEvacCase", "cgStoryStrainFreezer")) else ("items", "Item")
        out.append([key, *kind, "", "", "", name])
        out.append([key + "Desc", *kind, "", "", "", desc])
    for key, (title, text) in lore.NOTES.items():
        out.append([f"cgStoryNote{key}", "items", "Item", "", "", "", title])
        out.append([f"cgStoryNote{key}Desc", "items", "Item", "", "", "", text.replace("\n", "\\n")])
    for key, (title, _, text) in lore.LOGS.items():
        out.append([f"cgStoryLog{key}", "items", "Item", "", "", "", title])
        out.append([f"cgStoryLog{key}Desc", "items", "Item", "", "", "",
                    "A pocket recorder. Play it to listen; play it again to stop.\\n\\n\"" + text + "\""])
    return out


def main():
    # Other rows are kept byte for byte (one row per line: no value in the file spans lines).
    ours = {r[0] for r in rows()}
    kept = [line for line in CSV.read_text(encoding="utf-8").splitlines(keepends=True) if line.split(",", 1)[0] not in ours]
    buf = io.StringIO()
    csv.writer(buf, lineterminator="\n").writerows(rows())
    CSV.write_text("".join(kept) + buf.getvalue(), encoding="utf-8")
    print(f"{CSV}: {len(rows())} story rows")


if __name__ == "__main__":
    main()
