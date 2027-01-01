"""Check actual ideology and precept identities in two uncompressed lab saves."""
import argparse
from collections import Counter
import xml.etree.ElementTree as ET


def snapshot(path):
    ideos = ET.parse(path).findall(".//ideoManager/ideos/li")
    if not ideos:
        raise ValueError(f"No ideologies in {path}")
    result = Counter()
    for entry in ideos:
        name = tuple(entry.findtext(k) for k in ("id", "name", "culture", "iconDef", "colorDef"))
        memes = tuple(sorted(x.text for x in entry.findall("memes/li")))
        precepts = tuple(sorted((x.findtext("ID", ""), x.findtext("def", ""))
                                for x in entry.findall("precepts/li")))
        result[name, memes, precepts] += 1
    return result


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("original")
    p.add_argument("resaved")
    args = p.parse_args()
    before = snapshot(args.original)
    after = snapshot(args.resaved)
    if before != after:
        changed = [key[0] for key in (before - after) + (after - before)]
        raise SystemExit(f"Review changes in {changed}")
    print("Unchanged ideologies", sum(before.values()), "memes",
          sum(len(key[1]) * n for key, n in before.items()), "precepts",
          sum(len(key[2]) * n for key, n in before.items()))
