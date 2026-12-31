#!/usr/bin/env python3
"""Validate and package one mod folder for release.

Usage:
    package_mod.py <mod-dir> <out-dir> [--since <git-ref>]

Reads Name, DisplayName, and Version from <mod-dir>/ModInfo.xml, checks that every XML file
the mod ships parses, and writes <out-dir>/<Name>-<Version>.zip with the mod folder at the
zip root, so players can extract it straight into <game>/Mods/.

Only git-tracked files are packaged. build.sh, .gitignore files, and the C# source folder
(the folder holding the .csproj) are left out. The DLL that build.sh copies into the mod
folder is what ships, so it has to be rebuilt and committed before a release.

--since <ref> fails if the mod's C# (.cs or .csproj) changed since <ref> but its DLL didn't, which
catches a release that would ship a stale DLL. Folders the .csproj leaves out of the build
(<Compile Remove="Folder/**" />) don't count.

Prints key=value lines (name, display_name, version, tag, zip) for $GITHUB_OUTPUT.
"""

import argparse
import subprocess
import sys
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path, PurePosixPath

# Third-party DLLs that ship with a mod but aren't built from its source.
BUNDLED_DLLS = {"GearsAPI.dll"}


def git(*args: str) -> str:
    return subprocess.run(["git", *args], capture_output=True, check=True, text=True).stdout


def fail(message: str) -> None:
    print(f"::error::{message}", file=sys.stderr)
    sys.exit(1)


def mod_info(mod: str) -> dict[str, str]:
    root = ET.parse(f"{mod}/ModInfo.xml").getroot()
    info = {}
    for field in ("Name", "DisplayName", "Version"):
        element = root.find(field)
        value = element.get("value") if element is not None else None
        if not value:
            fail(f"{mod}/ModInfo.xml has no {field} value")
        info[field] = value
    return info


def uncompiled_dirs(csproj: PurePosixPath) -> set[PurePosixPath]:
    """Folders a project leaves out of its build with <Compile Remove="Folder/**" />."""
    removed = set()
    for element in ET.parse(csproj).getroot().iter("Compile"):
        for pattern in element.get("Remove", "").replace("\\", "/").split(";"):
            folder = pattern.strip().removesuffix("/**")
            if folder and folder != pattern.strip() and "*" not in folder:
                removed.add(csproj.parent / folder)
    return removed


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("mod")
    parser.add_argument("out_dir")
    parser.add_argument("--since")
    args = parser.parse_args()

    mod = PurePosixPath(args.mod).as_posix().strip("/")
    if not Path(mod, "ModInfo.xml").is_file():
        fail(f"{mod} has no ModInfo.xml")
    info = mod_info(mod)

    tracked = [PurePosixPath(f) for f in git("ls-files", "-z", "--", mod).split("\0") if f]
    source_dirs = {f.parent for f in tracked if f.suffix == ".csproj"}

    def is_source(path: PurePosixPath) -> bool:
        return any(d == path.parent or d in path.parents for d in source_dirs)

    shipped = [
        f
        for f in tracked
        if not is_source(f) and f.name != ".gitignore" and f != PurePosixPath(mod, "build.sh")
    ]
    mod_dlls = {
        f for f in shipped if f.suffix == ".dll" and f.parent == PurePosixPath(mod) and f.name not in BUNDLED_DLLS
    }

    if source_dirs and not mod_dlls:
        fail(f"{mod} has C# source but no built DLL in the mod folder. Run build.sh and commit the DLL.")

    for f in shipped:
        if f.suffix == ".xml":
            try:
                ET.parse(f)
            except ET.ParseError as error:
                fail(f"{f} doesn't parse: {error}")

    # Only C# counts: a source folder can also hold scripts that build the mod's other files
    # (Contested Ground's prefab and model generators), and changing those needs no new DLL.
    # Nor do the Unity editor scripts among them, which the project doesn't compile.
    if args.since and source_dirs:
        uncompiled = {d for f in tracked if f.suffix == ".csproj" for d in uncompiled_dirs(f)}
        changed = {PurePosixPath(f) for f in git("diff", "--name-only", args.since, "HEAD", "--", mod).splitlines()}
        compiled = {
            f
            for f in changed
            if is_source(f) and f.suffix in (".cs", ".csproj") and not uncompiled.intersection(f.parents)
        }
        if compiled and not changed & mod_dlls:
            fail(
                f"{mod}'s C# source changed since {args.since}, but its DLL didn't. "
                "Run build.sh and commit the rebuilt DLL."
            )

    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    zip_path = out_dir / f"{info['Name']}-{info['Version']}.zip"
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as archive:
        for f in sorted(shipped):
            archive.write(f, f.as_posix())

    print(f"name={info['Name']}")
    print(f"display_name={info['DisplayName']}")
    print(f"version={info['Version']}")
    print(f"tag={mod}-v{info['Version']}")
    print(f"zip={zip_path.as_posix()}")


if __name__ == "__main__":
    main()
