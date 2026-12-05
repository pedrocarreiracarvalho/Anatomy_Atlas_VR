#!/usr/bin/env python3
"""
Builds Assets/Anatomy/Data/definitions.json for the Anatomy Atlas.

For every named structure in BodyParts3D it looks up a textual definition in the
UBERON ontology (CC BY 3.0, https://obophenotype.github.io/uberon/):

  1. "fma"        - UBERON term cross-referenced to the structure's FMA ID
  2. "name"       - UBERON label / exact synonym equal to the structure name
  3. "unlateral"  - same, after removing "left"/"right" (UBERON has no laterality)
  4. "category"   - very specific structures (e.g. a segmental branch of the pulmonary artery)
                    get the definition of their general type (e.g. "pulmonary artery")
  5. "parent"     - uses the structure it belongs to ("... of X" / "... branch of X")
  Matches 4-5 are shown in the app as "About <label>: ...", so they are never presented
  as the definition of the structure itself.

Usage:
  python tools/build_definitions.py <uberon-basic.obo> <element_index.tsv> <output.json> [partof_parts_list_e.txt]
element_index.tsv: file_id, concept_id (FMA...), name  (one row per BodyParts3D OBJ file)
partof_parts_list_e.txt (optional): BodyParts3D concept list, adds organ-level names
"""
import json, re, sys
from collections import OrderedDict

def parse_obo(path):
    terms, cur, version = [], None, ""
    for line in open(path, encoding="utf-8"):
        line = line.rstrip("\n")
        if line.startswith("data-version:"):
            version = line.split(":", 1)[1].strip()
        if line == "[Term]":
            cur = {"id": None, "name": None, "def": None, "fma": [], "syn": [], "obsolete": False}
            terms.append(cur); continue
        if line.startswith("[") and line.endswith("]"):
            cur = None; continue
        if cur is None or ":" not in line: continue
        key, val = line.split(":", 1); val = val.strip()
        if key == "id": cur["id"] = val
        elif key == "name": cur["name"] = val
        elif key == "def":
            m = re.match(r'"((?:[^"\\]|\\.)*)"', val)
            if m: cur["def"] = m.group(1).replace('\\"', '"').replace("\\n", " ")
        elif key == "xref" and val.startswith("FMA:"):
            cur["fma"].append(val.split()[0][4:])
        elif key == "synonym":
            m = re.match(r'"((?:[^"\\]|\\.)*)"\s+EXACT', val)
            if m: cur["syn"].append(m.group(1))
        elif key == "is_obsolete" and val == "true": cur["obsolete"] = True
    terms = [t for t in terms if t["id"] and t["id"].startswith("UBERON:") and not t["obsolete"] and t["def"]
             and not t["def"].lower().startswith("missing definition")]
    return terms, version

def clean_definition(d):
    """Removes inline source tags such as [Wikipedia,modified], (MSH) or (Nolte, ..., 2009, pg 659)."""
    d = re.sub(r"\[[^\]]*\]", "", d)
    d = re.sub(r"\((?:[A-Z]{2,6}|[^()]*\d{4}[^()]*|[A-Z][a-z]+ [A-Z][\w-]+)\)", "", d)
    d = re.sub(r"\s+([.,;])", r"\1", d)
    d = re.sub(r"\.{2,}", ".", d)
    return re.sub(r"\s{2,}", " ", d).strip()

def norm(s):
    return re.sub(r"\s+", " ", s.lower().strip())

# Auto-generated definitions such as "A putamen that is part of a left cerebral hemisphere."
GENERIC = re.compile(r"^an? [^.]{0,80}? that (is|are) (part of|located in|in) [^.]*\.?$", re.I)

def generic(t):
    return bool(GENERIC.match(t["def"].strip()))

LAT = re.compile(r"\b(left|right)\b\s*")

def unlateral(s):
    return norm(LAT.sub("", s.lower()))

# (pattern on the lower-case name, UBERON label). Tried before the "parent" fallback.
CATEGORY_FIRST = [
    (r"papillary muscle", "papillary muscle of heart"),
    (r"hippocampus", "hippocampal formation"),
    (r"internal capsule", "internal capsule of telencephalon"),
    (r"hepatic artery", "hepatic artery"),
    (r"portal vein", "hepatic portal vein"),
    (r"hepatic vein", "hepatic vein"),
    (r"biliary tree|hepatic duct|bile duct", "intrahepatic bile duct"),
    (r"bronchial tree|segmental bronch", "segmental bronchus"),
    (r"segmental artery|basal artery", "pulmonary artery"),
    (r"segmental vein|basal vein", "pulmonary vein"),
]
# Tried after the "parent" fallback (which gives more specific answers for coronary branches).
CATEGORY_LAST = [
    (r"coronary artery|conus artery", "coronary artery"),
    (r"cardiac vein|marginal vein", "cardiac vein"),
    (r"\bartery\b", "artery"),
    (r"\bvein\b", "vein"),
]

def main(obo, index, out, parts_list=None):
    terms, version = parse_obo(obo)
    by_fma, by_name = {}, {}
    for t in terms:
        for f in t["fma"]: by_fma.setdefault(f, t)
        for n in [t["name"]] + t["syn"]:
            by_name.setdefault(norm(n), t)

    structures = OrderedDict()  # name -> fma id
    with open(index, encoding="utf-8") as f:
        next(f)
        for line in f:
            cols = line.rstrip("\n").split("\t")
            if len(cols) < 3 or not cols[2]: continue
            structures.setdefault(cols[2], cols[1].replace("FMA", ""))
    if parts_list:
        with open(parts_list, encoding="utf-8") as f:
            next(f)
            for line in f:
                cols = line.rstrip("\n").split("\t")
                if len(cols) >= 3 and cols[2]:
                    structures.setdefault(cols[2], cols[0].replace("FMA", ""))

    def lookup_name(n):
        return by_name.get(norm(n)) or by_name.get(unlateral(n))

    def category(n, rules):
        for pattern, label in rules:
            if re.search(pattern, n.lower()):
                t = by_name.get(norm(label))
                if t: return t
        return None

    result, counts = OrderedDict(), {"fma": 0, "name": 0, "unlateral": 0, "category": 0, "parent": 0, "none": 0}
    for name, fma in structures.items():
        entry = None
        # direct candidates; prefer one whose definition is not an auto-generated "An X that is part of Y"
        direct = [(by_fma.get(fma), "fma"), (by_name.get(norm(name)), "name"), (by_name.get(unlateral(name)), "unlateral")]
        direct = [(t, how) for t, how in direct if t]
        if direct:
            entry = next(((t, how) for t, how in direct if not generic(t)), direct[0])
        elif category(name, CATEGORY_FIRST): entry = (category(name, CATEGORY_FIRST), "category")
        else:
            # walk "... of X" from the shortest prefix removal: "diagonal branch of anterior ... artery"
            parts = re.split(r"\bof\b", name)
            for i in range(1, len(parts)):
                tail = "of".join(parts[i:]).strip()
                t = lookup_name(tail)
                if t: entry = (t, "parent"); break
            if entry is None and category(name, CATEGORY_LAST):
                entry = (category(name, CATEGORY_LAST), "category")
        if entry is None:
            counts["none"] += 1; continue
        t, how = entry
        counts[how] += 1
        result[name.lower()] = OrderedDict([
            ("name", name.lower()), ("uberon", t["id"]), ("label", t["name"]),
            ("definition", clean_definition(t["def"])), ("match", how),
        ])

    data = OrderedDict([
        ("source", "UBERON"),
        ("version", version),
        ("license", "CC BY 3.0 (https://creativecommons.org/licenses/by/3.0/)"),
        ("note", "match: fma = via FMA cross-reference; name/unlateral = via label or exact synonym; "
                 "category = definition of its general type; parent = definition of the structure it belongs to"),
        ("entries", list(result.values())),  # a list, so Unity's JsonUtility can read it
    ])
    with open(out, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
    total = len(structures)
    print(f"UBERON {version}: {len(terms)} defined terms")
    print(f"{total} BodyParts3D structures -> " + ", ".join(f"{k}: {v}" for k, v in counts.items()))
    return result, structures

if __name__ == "__main__":
    main(*sys.argv[1:5])
