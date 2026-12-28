"""Builds the Asset Store version of the package: a normal folder to upload with "From Assets Folder".

    python3 Tools~/build_asset_store.py <project>/Assets

The project must not have the package installed too (the assemblies and asset ids would clash). Needs uv, which rebuilds the
HTML documentation. Running it again replaces the folder it made before.

Differences from the package: Samples~ and Documentation~ lose the "~" (Unity ignores those folders in Assets), the
third-party notices have the name the Asset Store asks for, the install instructions and minimum Unity version are the
store's, and the tests, package.json and development sources are left out.
"""
import hashlib
import json
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

PACKAGE = Path(__file__).resolve().parent.parent
FOLDER = "FUAH Level Designer PRO"
# The store's minimum is the version of the project that uploads, which is newer than the package's own minimum.
UNITY = "6000.7"
RENAMES = {"Samples~": "Samples", "Documentation~": "Documentation",
           "Third Party Notices.md": "Third-Party Notices.txt", "Third Party Notices.md.meta": "Third-Party Notices.txt.meta"}
EXCLUDED = ("Tests/", "Tests.meta", "Tools~/", "package.json", ".git", "Documentation~/Source~/", "Editor/Icons/Source~/",
            "Documentation~/html/sources.sha256")
TEXT = {".cs", ".md", ".txt", ".html"}

INSTALL = """1. In Unity, open **Window > Package Manager** and choose **My Assets**.
2. Select **FUAH Level Designer PRO**, then click **Download** and **Import**.
"""
# File, first line of the section, new text of the section. The section ends at the next heading.
SECTIONS = [
    ("README.md", "## Installation", INSTALL),
    ("README.md", "## Samples", f"""They are in `{FOLDER}/Samples`: a **Demo Scene**, **Build a Level**, **Scatter from Code** and **Custom Layer**. The
scene samples use the Universal Render Pipeline.
"""),
    ("Documentation~/getting-started.md", "## Install", INSTALL + f"""
The package needs Burst, Mathematics and Unity {UNITY} or later.
"""),
]
REQUIREMENT = ("README.md", "- Unity 6 (6000.0 or later). Tested with 6000.6 and the",
               f"- Unity {UNITY} or later. Tested with {UNITY} and the")
SAMPLES_INTRO = ("Documentation~/getting-started.md",
                 """In **Window > Package Manager**, select the package and open the **Samples** tab. Click **Import** on the ones you want;
Unity copies them into your project's `Assets/Samples/` folder.
""", f"The samples are in the `{FOLDER}/Samples` folder.\n")


def replace_once(path, old, new):
    text = path.read_text(encoding="utf-8")
    if text.count(old) != 1:
        sys.exit(f"{path.name}: expected this text once, update {Path(__file__).name}:\n{old}")
    path.write_text(text.replace(old, new), encoding="utf-8")


def replace_section(path, heading, body):
    text = path.read_text(encoding="utf-8")
    start = text.find(f"\n{heading}\n")
    end = text.find("\n## ", start + 1)
    if start < 0 or end < 0:
        sys.exit(f"{path.name}: section '{heading}' not found, update {Path(__file__).name}")
    path.write_text(f"{text[:start]}\n{heading}\n\n{body}{text[end:]}", encoding="utf-8")


def renamed(relative):
    return Path(*(RENAMES.get(part, part) for part in relative.parts))


def add_missing_metas(root):
    """Ids derived from the path, so they stay the same from one release to the next."""
    for path in [root, *sorted(root.rglob("*"))]:
        meta = path.with_name(path.name + ".meta")
        if path.suffix == ".meta" or meta.exists():
            continue
        relative = path.relative_to(root.parent).as_posix()
        guid = hashlib.md5(f"games.fuah.level-designer-pro/{relative}".encode()).hexdigest()
        folder = "folderAsset: yes\n" if path.is_dir() else ""
        meta.write_text(f"fileFormatVersion: 2\nguid: {guid}\n{folder}")


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    assets = Path(sys.argv[1]).resolve()
    if assets.name != "Assets" or not (assets.parent / "ProjectSettings").is_dir():
        sys.exit(f"{assets} is not the Assets folder of a Unity project")
    target = assets / FOLDER
    if target.exists() and not (target / "Runtime" / "FuahGames.LevelDesignerPro.asmdef").is_file():
        sys.exit(f"{target} exists and was not made by this script")

    version = json.loads((PACKAGE / "package.json").read_text())["version"]
    if f'Version = "{version}"' not in (PACKAGE / "Runtime" / "LevelDesignerPro.cs").read_text():
        sys.exit(f"LevelDesignerPro.Version is not {version}, the version in package.json")

    listed = subprocess.run(["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard"], cwd=PACKAGE,
                            check=True, capture_output=True, text=True).stdout
    files = [name for name in listed.split("\0") if name and (PACKAGE / name).is_file()]

    with tempfile.TemporaryDirectory() as temporary:
        stage = Path(temporary) / "package"
        for name in files:
            (stage / name).parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(PACKAGE / name, stage / name)

        for name, heading, body in SECTIONS:
            replace_section(stage / name, heading, body)
        for name, old, new in (REQUIREMENT, SAMPLES_INTRO):
            replace_once(stage / name, old, new)
        # [Icon] needs a constant, so this path can't be looked up like the others.
        replace_once(stage / "Runtime/LevelDesignerEngine.cs", "Packages/games.fuah.level-designer-pro/", f"Assets/{FOLDER}/")
        subprocess.run(["uv", "run", "Documentation~/Source~/build_docs.py"], cwd=stage, check=True)

        if target.exists():
            shutil.rmtree(target)
        for source in sorted(stage.rglob("*")):
            relative = source.relative_to(stage)
            if source.is_dir() or relative.as_posix().startswith(EXCLUDED) or "__pycache__" in relative.parts:
                continue
            destination = target / renamed(relative)
            destination.parent.mkdir(parents=True, exist_ok=True)
            if source.suffix in TEXT:
                text = source.read_text(encoding="utf-8")
                for old, new in RENAMES.items():
                    text = text.replace(old, new)
                destination.write_text(text, encoding="utf-8")
            else:
                shutil.copy2(source, destination)

    add_missing_metas(target)
    print(f"Built version {version} in {target}")


if __name__ == "__main__":
    main()
