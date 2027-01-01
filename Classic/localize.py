"""Compile HSK's shared Russian XML for the selected Classic profile."""

import json
from pathlib import Path
import xml.etree.ElementTree as ET


class RussianProfile:
    def __init__(self, ideology=False):
        source = Path(__file__).parent / "Localization"
        variants = json.loads((source / "Content.json").read_text(encoding="utf-8"))
        changes = json.loads((source / "Fields.json").read_text(encoding="utf-8"))
        self.fields = {}
        self.obsolete = {}
        for path, groups in changes.items():
            self.fields[path] = groups.get("Rename", {})
            self.obsolete[path] = {
                name for reason, names in groups.items() if reason != "Rename" for name in names
            }
        self.unavailable = {}
        for owner, groups in variants.items():
            for group, types in groups.items():
                if group == "Ideology" and ideology:
                    continue
                for kind, names in types.items():
                    self.unavailable.setdefault((owner, kind), set()).update(names)

    def compile(self, relative, original):
        """Return XML bytes, None for the original, or b'' for an entirely optional file."""
        parts = relative.parts
        if not any(p.startswith("Russian") for p in parts):
            return None
        # Rimefeller 1.7 uses Definjected. Keep the actual archive path intact.
        index = next((i for i, part in enumerate(parts) if part.casefold() == "definjected"), None)
        if index is None or index + 1 >= len(parts):
            return None
        kind = parts[index + 1].split(".")[-1]
        # Some HSK translation directories use the legacy plural spelling.
        if kind.endswith("Defs"):
            kind = kind[:-1]
        unavailable = self.unavailable.get((parts[1], kind), ())
        edits = self.fields.get(relative.as_posix(), {})
        obsolete = self.obsolete.get(relative.as_posix(), ())
        if not unavailable and not edits and not obsolete:
            return None
        parser = ET.XMLParser(target=ET.TreeBuilder(insert_comments=True))
        tree = ET.parse(original, parser)
        root = tree.getroot()
        changed = False
        for node in list(root):
            if not isinstance(node.tag, str):
                continue
            target = edits.get(node.tag, node.tag)
            if node.tag in obsolete or target.partition(".")[0] in unavailable:
                root.remove(node)
                changed = True
            elif node.tag != target:
                node.tag = target
                changed = True
        if changed:
            if not any(isinstance(node.tag, str) for node in root):
                return b""
            return ET.tostring(root, encoding="utf-8", xml_declaration=True)
        return None
