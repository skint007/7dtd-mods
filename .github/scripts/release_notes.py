#!/usr/bin/env python3
"""Write one mod's release notes: GitHub's generated notes, with only the PRs that touch the mod.

Usage:
    release_notes.py <mod-dir> <tag> <target-sha> [--previous <tag>]

GitHub generates notes from every PR merged since the previous tag, whichever mod it was for.
This drops the entries whose PR changed no file under <mod-dir>, and any heading left with
nothing under it. Prints the notes. Needs gh, GH_TOKEN and GITHUB_REPOSITORY (owner/repo).
"""

import argparse
import os
import re
import subprocess

# The files API lists at most this many of a PR's files.
MAX_LISTED_FILES = 3000


def gh_api(*args: str) -> str:
    return subprocess.run(["gh", "api", *args], stdout=subprocess.PIPE, check=True, text=True).stdout


def touches(repo: str, number: str, mod: str) -> bool:
    files = gh_api(
        "--paginate",
        f"repos/{repo}/pulls/{number}/files?per_page=100",
        "--jq",
        ".[] | [.filename, .previous_filename // empty] | @tsv",
    ).splitlines()
    # A PR too big to list in full is kept rather than lost.
    return len(files) >= MAX_LISTED_FILES or any(
        path.startswith(f"{mod}/") for line in files for path in line.split("\t")
    )


def only_for(notes: str, repo: str, mod: str) -> str:
    entry = re.compile(rf"^\* .*/{re.escape(repo)}/pull/(\d+)\s*$")
    kept: list[str] = []
    for line in notes.splitlines():
        match = entry.match(line)
        if match is None or touches(repo, match[1], mod):
            kept.append(line)
    text = "\n".join(kept)
    # A heading followed by nothing but blank lines, up to the next heading, the changelog link or the end.
    return re.sub(r"^## .*\n*(?=^## |^\*\*Full Changelog|\Z)", "", text, flags=re.MULTILINE).strip()


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("mod")
    parser.add_argument("tag")
    parser.add_argument("target")
    parser.add_argument("--previous")
    args = parser.parse_args()

    repo = os.environ["GITHUB_REPOSITORY"]
    fields = ["-f", f"tag_name={args.tag}", "-f", f"target_commitish={args.target}"]
    if args.previous:
        fields += ["-f", f"previous_tag_name={args.previous}"]
    notes = gh_api(f"repos/{repo}/releases/generate-notes", *fields, "--jq", ".body")
    print(only_for(notes, repo, args.mod.strip("/")))


if __name__ == "__main__":
    main()
