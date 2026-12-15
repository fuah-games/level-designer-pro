# /// script
# requires-python = ">=3.10"
# dependencies = ["markdown==3.7", "pygments==2.19.1"]
# ///
"""Builds the HTML documentation in ../html from the Markdown pages, so the text is only written once.

The API reference pages come from the C# doc comments (see apidoc.py).

Run from anywhere, after editing a page, the changelog, the license, a documented source file or this folder:

    uv run build_docs.py

Screenshots: a page marks the place of one with  <!-- screenshot: images/name.png | description -->.
Once that file exists, the build replaces the marker in the Markdown with the image.

sources.sha256 records what the HTML was built from; the package's tests fail when it is out of date.
"""
import hashlib
import html
import re
import shutil
import sys
from pathlib import Path

import markdown
from markdown.extensions.codehilite import CodeHiliteExtension
from markdown.extensions.toc import TocExtension

SOURCE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(SOURCE))
import apidoc  # noqa: E402

DOCS = SOURCE.parent
PACKAGE = DOCS.parent
OUTPUT = DOCS / "html"
LOGO = PACKAGE / "Editor" / "Icons" / "FuahGamesLogo.png"

# The API reference: every public type of Runtime, grouped (the build fails if one is missing here).
API_GROUPS = {
    "Core": ["LevelDesignerEngine", "RandomSettings", "GenerationScope", "SeededRandom", "LevelDesignerPro"],
    "Placement": ["ObjectPlacement", "TerrainTrees", "PrefabPalette", "PaletteEntry", "PrefabGenerationSettings", "IObjectSpawner",
                  "PoissonDisc", "DensityNoise", "PlacementMode", "SingleModePick", "AreaDistribution",
                  "EntryAlignment", "TiltFallback"],
    "Terrain": ["TerrainGeneration", "TerrainProfile", "HeightLayer", "HeightContext", "NoiseLayer",
                "RidgedNoiseLayer", "TerraceLayer", "CraterLayer", "IslandMaskLayer", "ArchipelagoMaskLayer", "HydraulicErosionLayer",
                "HydraulicErosionAdvanced", "ThermalErosionLayer", "RiverLayer", "RiverSurface", "RiverSurfaceSettings", "RiverSurfaceObject", "Island", "Crater", "River", "Lake",
                "GradientNoise", "TerrainTemplate", "TemplateMode", "NoiseCombine", "IslandShape", "IslandProfile", "RiverEnd",
                "ExecutionMode"],
    "Textures": ["TerrainTexturing", "TextureProfile", "TextureRule", "HeightReference"],
    "Areas": ["Area", "BlockedArea", "AreaOfEffect", "AreaShape"],
}
API_PAGES = {f"api-{name}": name for types in API_GROUPS.values() for name in types}
RUNTIME = PACKAGE / "Runtime"

# The sidebar, in order. Every Markdown page must be listed (the build fails otherwise).
NAVIGATION = [
    ("Start here", [("index", "Overview"), ("getting-started", "Getting started")]),
    ("Placing prefabs", [("placement", "Prefab placement"), ("palettes", "Prefab palettes")]),
    ("Shaping the ground", [("terrain", "Terrain generation"), ("erosion", "Erosion"), ("rivers", "Rivers"),
                            ("custom-layers", "Custom layers"), ("textures", "Texture painting")]),
    ("Across features", [("areas", "Areas"), ("seeds", "Seeds"), ("scripting", "Scripting")]),
    ("API reference", [("api", "All types")] + [(f"api-{t}", t) for types in API_GROUPS.values() for t in types]),
    ("About", [("changelog", "Changelog"), ("license", "License"), ("third-party-notices", "Third-party notices")]),
]
# Pages whose Markdown lives at the package root.
ROOT_PAGES = {"changelog": PACKAGE / "CHANGELOG.md", "license": PACKAGE / "LICENSE.md",
              "third-party-notices": PACKAGE / "Third Party Notices.md"}
LINKS_TO_ROOT = {"html/api.html": "api.html", "../CHANGELOG.md": "changelog.html", "../LICENSE.md": "license.html", "LICENSE.md": "license.html"}

MARKER = re.compile(r"<!-- screenshot: (?:Documentation~/)?(images/[\w.-]+) \| (.*?) -->")


def source_of(page):
    return ROOT_PAGES.get(page, DOCS / f"{page}.md")


def examples_of(name):
    return SOURCE / "examples" / f"{name}.md"


def slugify(value, separator):
    """The anchors GitHub gives headings, so the same links work there and in the HTML."""
    return re.sub(r"[^\w\- ]", "", value.strip().lower()).replace(" ", separator)


def insert_screenshots(path, prefix):
    text = path.read_text(encoding="utf-8")

    def replace(match):
        image, description = match.groups()
        return f"![{description}]({prefix}{image})" if (DOCS / image).is_file() else match.group(0)

    updated = MARKER.sub(replace, text)
    if updated != text:
        path.write_text(updated, encoding="utf-8")


def rewrite_link(match):
    target = match.group(1)
    if re.match(r"[a-z]+:|#", target):
        return match.group(0)
    if target in LINKS_TO_ROOT:
        return f'href="{LINKS_TO_ROOT[target]}"'
    return 'href="%s"' % re.sub(r"\.md(?=#|$)", ".html", target)


def navigation(current, members=()):
    def item(page, title, inside=""):
        here = ' class="current" aria-current="page"' if page == current else ""
        return f'<li><a href="{page}.html"{here}>{title}</a>{inside}</li>'

    parts = []
    for group, pages in NAVIGATION:
        parts.append(f"<h2>{group}</h2><ul>")
        if group != "API reference":
            parts.extend(item(page, title) for page, title in pages)
        else:
            parts.append(item("api", "All types"))
            for name, types in API_GROUPS.items():
                entries = []
                for type_name in types:
                    inside = ""
                    if current == f"api-{type_name}" and members:
                        inside = "".join(f'<li><a href="#{m}">{m}</a></li>' for m in members)
                        inside = f'<ul class="members">{inside}</ul>'
                    entries.append(item(f"api-{type_name}", type_name, inside))
                opened = " open" if API_PAGES.get(current) in types else ""
                parts.append(f"<li><details{opened}><summary>{name}</summary><ul>{''.join(entries)}</ul></details></li>")
        parts.append("</ul>")
    return "".join(parts)


def contents(tokens):
    """The page's second level headings (with the third level under them), for the "On this page" list."""
    sections = []
    for token in tokens:
        sections.extend(token["children"] if token["level"] == 1 else [token])
    if len(sections) < 2:
        return ""

    def items(entries, depth):
        out = []
        for entry in entries:
            children = items(entry["children"], depth + 1) if depth < 1 and entry["children"] else ""
            out.append(f'<li><a href="#{entry["id"]}">{entry["name"]}</a>{children}</li>')
        return f"<ul>{''.join(out)}</ul>"

    return f'<aside class="toc"><h2>On this page</h2>{items(sections, 0)}</aside>'


def new_converter():
    return markdown.Markdown(extensions=[
        "tables", "fenced_code", "sane_lists",
        CodeHiliteExtension(guess_lang=False, css_class="code"),
        TocExtension(slugify=slugify),
    ])


def api_index(renderer):
    out = ["<h1>API reference</h1>",
           "<p>Every public type of the package. New to the code API? Start with the <a href=\"scripting.html\">scripting guide</a>.</p>"]
    for name, types in API_GROUPS.items():
        out.append(f'<h2 id="{name.lower()}">{name}</h2><div class="table"><table><tbody>')
        for type_name in types:
            api_type = renderer.types[type_name]
            renderer.type, renderer.names = api_type, set()
            summary = renderer.text(api_type.doc.find("summary")).split("</p>")[0]
            sentence = re.match(r"(.*?[.:])(\s[A-Z<]|$)", summary, re.S)
            summary = sentence.group(1).rstrip(":") if sentence else summary
            out.append(f'<tr><td><a href="api-{type_name}.html"><code>{type_name}</code></a></td>'
                       f"<td>{api_type.kind}</td><td>{summary}</td></tr>")
        out.append("</tbody></table></div>")
    return "\n".join(out)


def render(page, title, template, pager, renderer):
    if page == "api":
        values = {"navigation": navigation(page), "contents": "", "content": api_index(renderer), "kind": "api"}
    elif page in API_PAGES:
        name = API_PAGES[page]
        examples = apidoc.read_examples(examples_of(name), lambda text: new_converter().convert(text))
        body = renderer.page(name, examples)
        values = {"navigation": navigation(page, renderer.member_names(name)), "contents": "", "content": body, "kind": "api"}
    else:
        converter = new_converter()
        body = converter.convert(source_of(page).read_text(encoding="utf-8"))
        body = re.sub(r'href="([^"]*)"', rewrite_link, body)
        # Images are relative to the Markdown pages, one folder above the HTML.
        body = re.sub(r'src="(images/[^"]*)"', r'src="../\1"', body)
        body = body.replace("<table>", '<div class="table"><table>').replace("</table>", "</table></div>")
        values = {"navigation": navigation(page), "contents": contents(converter.toc_tokens), "content": body, "kind": "guide"}
    values.update(title=html.escape(title), pager=pager)
    return re.sub(r"\{\{(\w+)\}\}", lambda m: values[m.group(1)], template)


def digest(path):
    # Line endings are ignored, so a checkout that converts them doesn't look like a change.
    data = path.read_bytes()
    if path.suffix != ".png":
        data = data.replace(b"\r\n", b"\n")
    return hashlib.sha256(data).hexdigest()


def main():
    order = [(page, title) for _, pages in NAVIGATION for page, title in pages]
    listed = {page for page, _ in order}
    missing = {path.stem for path in DOCS.glob("*.md")} - listed
    if missing:
        raise SystemExit(f"Add these pages to NAVIGATION: {', '.join(sorted(missing))}")

    insert_screenshots(PACKAGE / "README.md", "Documentation~/")
    api = set(API_PAGES) | {"api"}
    for page in listed - set(ROOT_PAGES) - api:
        insert_screenshots(source_of(page), "")

    types, problems = apidoc.read_types(RUNTIME)
    grouped = set(API_PAGES.values())
    problems += [f"{name}: add it to API_GROUPS" for name in sorted(set(types) - grouped)]
    problems += [f"{name}: in API_GROUPS, but there is no such public type" for name in sorted(grouped - set(types))]
    problems += [f"examples/{path.name}: no such type" for path in (SOURCE / "examples").glob("*.md") if path.stem not in types]
    if problems:
        raise SystemExit("The API reference can't be built:\n  " + "\n  ".join(problems))
    renderer = apidoc.Renderer(types, {name: f"api-{name}.html" for name in types})

    template = (SOURCE / "template.html").read_text(encoding="utf-8")
    shutil.rmtree(OUTPUT, ignore_errors=True)
    OUTPUT.mkdir()
    for index, (page, title) in enumerate(order):
        links = []
        for step, label, css in ((-1, "Previous", "previous"), (1, "Next", "next")):
            if 0 <= index + step < len(order):
                other, name = order[index + step]
                links.append(f'<a class="{css}" href="{other}.html"><span>{label}</span>{name}</a>')
        output = render(page, title, template, "".join(links), renderer)
        (OUTPUT / f"{page}.html").write_text(output, encoding="utf-8", newline="\n")

    shutil.copy(SOURCE / "style.css", OUTPUT / "style.css")
    shutil.copy(LOGO, OUTPUT / "logo.png")

    sources = [source_of(page) for page, _ in order if page not in api]
    sources += list(RUNTIME.rglob("*.cs")) + list((SOURCE / "examples").glob("*.md"))
    sources += [SOURCE / "apidoc.py", SOURCE / "build_docs.py", SOURCE / "template.html", SOURCE / "style.css", LOGO]
    lines = sorted(f"{digest(path)}  {path.relative_to(PACKAGE).as_posix()}" for path in sources)
    (OUTPUT / "sources.sha256").write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")
    print(f"Built {len(order)} pages in {OUTPUT}")


if __name__ == "__main__":
    main()
