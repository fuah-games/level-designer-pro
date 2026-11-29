"""Builds the API reference pages from the C# doc comments, with the examples in examples/<Type>.md.

Every public (and protected) type and member in Runtime gets documented. The build lists every one that lacks a summary,
a <param> or a <returns>. A test in the package compares the pages with the compiled assembly, in case the reader below
misses a member.
"""
import html
import re
import xml.etree.ElementTree as ElementTree
from dataclasses import dataclass, field

TYPE_PATTERN = re.compile(r"^(\s*)public (?:(?:static|sealed|abstract|readonly|partial) )*(class|struct|enum|interface) (\w+)")
MODIFIERS = r"^(?:(?:public|protected|static|const|readonly|virtual|override|abstract|sealed|new) )+"


@dataclass
class Parameter:
    name: str
    type: str
    modifier: str
    default: str


@dataclass
class Member:
    name: str
    kind: str  # "method", "constructor", "property", "field", "constant" or "value" (of an enum)
    type: str  # return or value type
    modifiers: str
    writable: bool = False
    generics: str = ""
    parameters: list = field(default_factory=list)
    constraints: str = ""
    value: str = ""
    doc: ElementTree.Element = None
    inherited_from: str = ""
    line: int = 0


@dataclass
class ApiType:
    name: str
    kind: str
    namespace: str
    declaration: str
    base: str
    doc: ElementTree.Element
    members: list
    source: object = None


def parse_doc(lines, where, problems):
    text = "\n".join(line.strip()[3:].removeprefix(" ") for line in lines)
    try:
        return ElementTree.fromstring(f"<doc>{text}</doc>")
    except ElementTree.ParseError as error:
        problems.append(f"{where}: bad doc comment ({error})")
        return ElementTree.Element("doc")


def split_top_level(text, separator=","):
    parts, depth, current = [], 0, ""
    for char in text:
        depth += char in "<([{"
        depth -= char in ">)]}"
        if char == separator and depth == 0:
            parts.append(current.strip())
            current = ""
        else:
            current += char
    return [p for p in parts + [current.strip()] if p]


def parse_parameter(text):
    declaration, _, default = (s.strip() for s in text.partition("="))
    kind, name = declaration.rsplit(" ", 1)
    modifier = ""
    first = kind.split(" ", 1)
    if first[0] in ("out", "ref", "in", "params", "this"):
        modifier, kind = first
    return Parameter(name, kind, modifier, default)


def declaration_at(lines, index):
    """The declaration starting at a line, up to its body or value, and what follows."""
    text, depth = "", 0
    for offset, line in enumerate(lines[index:]):
        stripped = line.strip()
        for position, char in enumerate(stripped):
            depth += char == "("
            depth -= char == ")"
            arrow = stripped.startswith("=>", position)
            if depth == 0 and (char in "{;" or arrow):
                head = " ".join((text + " " + stripped[:position]).split())
                return head, "\n".join([stripped[position:]] + lines[index + offset + 1:])
        text += " " + stripped
    return " ".join(text.split()), ""


def has_setter(rest):
    if not rest.startswith("{"):
        return False
    depth = 0
    for position, char in enumerate(rest):
        depth += char == "{"
        depth -= char == "}"
        if depth == 0:
            return re.search(r"(?<!private )(?<!internal )\bset\b\s*(;|=>|\{)", rest[:position]) is not None
    return False


def matching_parenthesis(text, start):
    depth = 0
    for position in range(start, len(text)):
        depth += text[position] == "("
        depth -= text[position] == ")"
        if depth == 0:
            return position
    return len(text)


def parse_member(text, rest, type_name):
    modifiers = (re.match(MODIFIERS, text + " ") or [""])[0].strip()
    words = re.sub(MODIFIERS, "", text)
    # A tuple return type starts with a parenthesis: look for the parameters after it.
    skip = matching_parenthesis(words, 0) + 1 if words.startswith("(") else 0
    opening = words.find("(", skip)
    if opening >= 0 and "=" not in words[:opening]:
        closing = matching_parenthesis(words, opening)
        return_type, _, name = words[:opening].strip().rpartition(" ")
        generics = ""
        if "<" in name:
            name, generics = name[:name.index("<")], name[name.index("<"):]
        parameters = [parse_parameter(p) for p in split_top_level(words[opening + 1:closing])]
        kind = "constructor" if name == type_name and not return_type else "method"
        constraints = words[closing + 1:].strip()
        if constraints.startswith(":"):  # a constructor's call to another one
            constraints = ""
        return Member(name, kind, return_type, modifiers, generics=generics, parameters=parameters, constraints=constraints)

    head, _, value = words.partition("=")
    value_type, _, name = head.strip().rpartition(" ")
    if "const" in modifiers.split():
        value = value or rest.removeprefix("=").split(";")[0]
        return Member(name, "constant", value_type, modifiers, value=value.strip())
    kind = "property" if rest.startswith(("{", "=>")) else "field"
    writable = has_setter(rest) if kind == "property" else "readonly" not in modifiers
    return Member(name, kind, value_type, modifiers, writable=writable)


def read_types(runtime):
    """Every public type under a folder, by name, and the problems found in their doc comments."""
    types, problems = {}, []
    for path in sorted(runtime.rglob("*.cs")):
        lines = path.read_text(encoding="utf-8-sig").split("\n")
        namespace = next((m.group(1) for m in (re.match(r"\s*namespace ([\w.]+)", l) for l in lines) if m), "")
        for index, line in enumerate(lines):
            match = TYPE_PATTERN.match(line)
            if match:
                api_type = read_type(path, lines, index, match, namespace, problems)
                types[api_type.name] = api_type
    resolve_inherited(types, problems)
    for api_type in types.values():
        validate(api_type, problems)
    return types, problems


def doc_above(lines, index, where, problems):
    block, i = [], index - 1
    while i >= 0 and lines[i].strip().startswith(("///", "[", "//")):
        if lines[i].strip().startswith("///"):
            block.insert(0, lines[i])
        i -= 1
    return parse_doc(block, where, problems) if block else None


def read_type(path, lines, start, match, namespace, problems):
    indent, kind, name = match.groups()
    declaration = declaration_at(lines, start)[0]
    base = declaration.partition(" : ")[2].split(",")[0].strip()
    members = []
    inside = indent + "    "
    for i in range(start + 1, len(lines)):
        line = lines[i]
        if line.rstrip() == indent + "}":
            break
        if not line.startswith(inside) or line[len(inside):len(inside) + 1] in ("", " ", "{", "}", "/", "["):
            continue
        where = f"{path.name}: {line.strip()}"
        if kind == "enum":
            value = re.match(r"(\w+)\s*(?:=\s*([^,/]+?))?\s*,?\s*$", line.strip())
            if not value:
                continue
            member = Member(value.group(1), "value", name, "", value=value.group(2) or "")
        elif kind == "interface":
            member = parse_member(*declaration_at(lines, i), name)
        elif re.match(r"(public|protected) (?!internal)", line.strip()) and not TYPE_PATTERN.match(line):
            member = parse_member(*declaration_at(lines, i), name)
        else:
            continue
        member.doc = doc_above(lines, i, where, problems)
        member.line = i
        members.append(member)

    doc = doc_above(lines, start, f"{path.name}: {name}", problems)
    return ApiType(name, kind, namespace, declaration, base, doc, members, path)


def resolve_inherited(types, problems):
    """Replaces <inheritdoc/> with the comment of the same member further up."""
    for api_type in types.values():
        for member in api_type.members:
            if member.doc is None or member.doc.find("inheritdoc") is None:
                continue
            base = types.get(api_type.base)
            while base:
                found = next((m for m in base.members if m.name == member.name
                              and len(m.parameters) == len(member.parameters)), None)
                if found and found.doc is not None and found.doc.find("inheritdoc") is None:
                    member.doc, member.inherited_from = found.doc, base.name
                    break
                base = types.get(base.base)
            else:
                problems.append(f"{api_type.name}.{member.name}: nothing to inherit the comment from")


def validate(api_type, problems):
    if api_type.doc is None or api_type.doc.find("summary") is None:
        problems.append(f"{api_type.name}: no <summary> on the type")
    for member in api_type.members:
        where = f"{api_type.name}.{member.name}({', '.join(p.name for p in member.parameters)})"
        if member.doc is None or member.doc.find("summary") is None:
            problems.append(f"{where}: no <summary>")
            continue
        documented = [p.get("name") for p in member.doc.findall("param")]
        expected = [p.name for p in member.parameters]
        if documented != expected:
            problems.append(f"{where}: <param> tags {documented} don't match {expected}")
        if member.kind == "method" and member.type != "void" and member.doc.find("returns") is None:
            problems.append(f"{where}: no <returns>")


class Renderer:
    def __init__(self, types, pages):
        self.types = types
        self.pages = pages  # type name -> HTML file
        self.type = None
        self.names = set()
        self.known = re.compile(r"\b(" + "|".join(sorted(pages, key=len, reverse=True)) + r")\b")

    def link(self, reference):
        """A <see cref> as code, linked when the target has a page or an anchor."""
        short = reference.split("(")[0].replace("{", "<").replace("}", ">")
        head, _, tail = short.partition(".")
        head = head.split("<")[0]
        label = f"<code>{html.escape(short)}</code>"
        if head == self.type.name and tail.split("<")[0] in self.names:
            return f'<a href="#{tail.split("<")[0]}">{label}</a>'
        if not tail and head in self.names:
            return f'<a href="#{head}">{label}</a>'
        if head in self.pages:
            target = self.types[head]
            anchor = f"#{tail}" if any(m.name == tail for m in target.members) else ""
            return f'<a href="{self.pages[head]}{anchor}">{label}</a>'
        return label

    def type_name(self, name):
        linked = self.known.sub(lambda m: f'<a href="{self.pages[m.group(1)]}">{m.group(1)}</a>', html.escape(name))
        return f"<code>{linked}</code>"

    def text(self, element):
        if element is None:
            return ""
        out = html.escape(element.text or "")
        for child in element:
            if child.tag in ("see", "seealso"):
                reference = child.get("cref")
                out += self.link(reference) if reference else f"<code>{html.escape(child.get('langword'))}</code>"
            elif child.tag in ("paramref", "typeparamref"):
                out += f"<code>{html.escape(child.get('name'))}</code>"
            elif child.tag == "c":
                out += f"<code>{self.text(child)}</code>"
            elif child.tag == "para":
                out += f"</p><p>{self.text(child)}"
            elif child.tag == "code":
                out += f'</p><pre class="signature">{html.escape(child.text.strip(chr(10)))}</pre><p>'
            else:
                raise SystemExit(f"{self.type.name}: unsupported doc tag <{child.tag}>")
            out += html.escape(child.tail or "")
        return out.strip()

    def paragraphs(self, element, css=""):
        body = f"<p{css}>{self.text(element)}</p>".replace("</p><p>", f"</p><p{css}>")
        return body.replace(f"<p{css}></p>", "")

    def signature(self, member):
        modifiers = member.modifiers.replace("public", "").strip()
        prefix = f"{modifiers} " if modifiers else ""
        if member.kind == "value":
            return member.name + (f" = {member.value}" if member.value else "")
        if member.kind in ("method", "constructor"):
            arguments = [" ".join(filter(None, [p.modifier, p.type, p.name])) + (f" = {p.default}" if p.default else "")
                         for p in member.parameters]
            head = " ".join(filter(None, [member.type, member.name + member.generics]))
            joined = ",\n    ".join(arguments)
            body = f"(\n    {joined})" if arguments else "()"
            return prefix + head + body + (f"\n    {member.constraints}" if member.constraints else "")
        if member.kind == "property":
            access = " { get; set; }" if member.writable else " { get; }"
            return f"{prefix}{member.type} {member.name}{access}"
        value = f" = {member.value}" if member.value else ""
        return f"{prefix}{member.type} {member.name}{value}"

    def overload(self, member):
        doc = member.doc
        names = ",".join(p.name for p in member.parameters)
        out = [f'<div class="overload" data-member="{member.name}" data-params="{names}">',
               f'<pre class="signature">{html.escape(self.signature(member))}</pre>',
               self.paragraphs(doc.find("summary"))]
        if doc.find("remarks") is not None:
            out.append(self.paragraphs(doc.find("remarks"), ' class="remarks"'))
        if member.inherited_from:
            out.append(f'<p class="remarks">Overrides {self.link(member.inherited_from + "." + member.name)}.</p>')
        if member.parameters:
            out.append("<h3>Parameters</h3><dl>")
            for parameter, description in zip(member.parameters, doc.findall("param")):
                extra = f'<span class="tag">{parameter.modifier}</span>' if parameter.modifier else ""
                if parameter.default:
                    extra += f'<span class="tag">optional, default <code>{html.escape(parameter.default)}</code></span>'
                out.append(f"<dt><strong>{parameter.name}</strong> {self.type_name(parameter.type)}{extra}</dt>"
                           f"<dd>{self.text(description)}</dd>")
            out.append("</dl>")
        if doc.find("returns") is not None:
            out.append(f"<h3>Returns</h3><dl><dt>{self.type_name(member.type)}</dt><dd>{self.text(doc.find('returns'))}</dd></dl>")
        if doc.findall("exception"):
            out.append("<h3>Throws</h3><dl>")
            for error in doc.findall("exception"):
                out.append(f"<dt><code>{error.get('cref')}</code></dt><dd>{self.text(error)}</dd>")
            out.append("</dl>")
        out.append("</div>")
        return "".join(out)

    def page(self, name, examples):
        self.type = self.types[name]
        self.names = {m.name for m in self.type.members}
        declaration = self.type.declaration
        out = [f"<h1>{name}</h1>",
               f'<p class="namespace">{self.type.kind.capitalize()} in <code>{self.type.namespace}</code></p>',
               f'<pre class="signature">{html.escape(declaration)}</pre>',
               self.paragraphs(self.type.doc.find("summary"))]
        if self.type.doc.find("remarks") is not None:
            out.append(self.paragraphs(self.type.doc.find("remarks"), ' class="remarks"'))
        if self.type.base in self.pages:
            out.append(f"<p>It also has the members of {self.link(self.type.base)}.</p>")
        derived = sorted(t.name for t in self.types.values() if t.base == name)
        if derived:
            out.append(f"<p>Derived types: {', '.join(self.link(t) for t in derived)}.</p>")

        groups = {}
        for member in self.type.members:
            groups.setdefault(member.name, []).append(member)
        unknown = set(examples) - set(groups) - {name}
        if unknown:
            raise SystemExit(f"examples/{name}.md has sections for members {name} doesn't have: {', '.join(sorted(unknown))}")
        if name in examples:  # an example for the type as a whole
            out.append(f'<div class="type-example"><h3>Example</h3>{examples[name]}</div>')

        if self.type.kind == "enum":
            out.append('<h2 id="values">Values</h2><dl class="values">')
            for member in self.type.members:
                out.append(f'<dt id="{member.name}" data-member="{member.name}" data-params=""><code>'
                           f'{html.escape(self.signature(member))}</code></dt><dd>{self.text(member.doc.find("summary"))}</dd>')
            out.append("</dl>")
            return "\n".join(out)

        for member_name, overloads in groups.items():
            example = examples.get(member_name, "") if member_name != name else ""
            if example:
                example = f'<div class="example"><div><h3>Example</h3>{example}</div></div>'
            kind = overloads[0].kind
            count = f"{len(overloads)} overloads" if len(overloads) > 1 else kind
            title = "Constructor" if kind == "constructor" else member_name
            out.append(f'<section class="member"><div class="about"><h2 id="{member_name}">{title} <small>{count}</small></h2>'
                       f"{''.join(self.overload(m) for m in overloads)}</div>{example}</section>")
        return "\n".join(out)

    def member_names(self, name):
        if self.types[name].kind == "enum":
            return []
        return list(dict.fromkeys(m.name for m in self.types[name].members if m.kind != "constructor"))


def read_examples(path, convert):
    """The examples file: a "## Member" heading (the type's own name for one about the whole type), then Markdown."""
    if not path.is_file():
        return {}
    parts = re.split(r"^## (\w+)\s*$", path.read_text(encoding="utf-8"), flags=re.M)
    return {name: convert(body) for name, body in zip(parts[1::2], parts[2::2])}
