#!/usr/bin/env python3
"""
Builds Assets/Anatomy/Data/structures.json: one entry per BodyParts3D OBJ file with
  file    - BodyParts3D file id (FJxxxx)
  name    - English name
  system  - body system shown as a checkbox in the app
  organ   - organ the file belongs to (its parts are selectable inside it), or "" for standalone structures
  tissue  - tissue type, used for the colour and a short label

The BodyParts3D part-of hierarchy is used where it exists (heart, lungs, liver, brain, ...);
name rules fill the gaps (limb bones and most muscles are not under any system concept).

The is-a tree (isa_element_parts.txt), when given, provides reliable type categories
("bone organ", "muscle organ", "artery", "vein", "nerve", ...) that take priority over name rules.

Usage:
  python tools/build_structures.py <element_index.tsv> <partof_element_parts.txt> <output.json> [isa_element_parts.txt]
"""
import json, re, sys
from collections import OrderedDict, defaultdict

# Organs whose files are grouped as selectable parts (concept name in BodyParts3D, display name)
ORGANS = [
    ("heart", "Heart"), ("brain", "Brain"), ("right lung", "Right lung"), ("left lung", "Left lung"),
    ("liver", "Liver"), ("pancreas", "Pancreas"),
]

SYSTEMS = ["Skeletal", "Muscular", "Cardiovascular", "Respiratory", "Nervous", "Digestive",
           "Urinary & reproductive", "Endocrine & lymphoid", "Sense organs", "Skin", "Other"]

R = lambda p: re.compile(p, re.I)
BONE = R(r"\bbone\b|vertebra|\brib\b|femur|tibia|fibula|humerus|radius|ulna|skull|mandible|maxilla|sternum|"
         r"manubrium|xiphoid|scapula|clavicle|sacrum|coccyx|patella|phalanx|metacarpal|metatarsal|calcaneus|talus|"
         r"hyoid|\bilium\b|ischium|pubis|hip bone|\batlas\b|\baxis\b|scaphoid|lunate|triquetrum|pisiform|trapezium|"
         r"trapezoid|triquetral|capitate|hamate|cuboid|cuneiform|navicular|vomer|concha|\btooth\b|incisor|molar|canine|premolar|"
         r"ossicle|malleus|incus|stapes")
CONNECTIVE = R(r"cartilage|ligament|meniscus|intervertebral dis[ck]|tendon|aponeurosis|fascia|retinaculum|"
               r"iliotibial tract|symphysis|membrane")
MUSCLE = R(r"muscle|pectoralis|oblique|rectus|psoas|piriformis|obturator|rhomboid|serratus|subclavius|brachialis|"
           r"anconeus|coracobrachialis|levator|sphincter|diaphragm|deltoid|trapezius|latissimus|biceps|triceps|gluteus|"
           r"sartorius|gracilis|vastus|soleus|gastrocnemius|tibialis|peroneus|fibularis|sternocleidomastoid|scalene|"
           r"masseter|temporalis|pterygoid|intercostal|teres|supraspinatus|infraspinatus|subscapularis|iliacus|"
           r"quadratus|pronator|supinator|flexor|extensor|abductor|adductor|palmaris|plantaris|popliteus|pectineus|"
           r"tensor|buccinator|orbicularis|platysma|uvula|genioglossus|hyoglossus|styloglossus|digastric|mylohyoid|"
           r"geniohyoid|omohyoid|sternohyoid|sternothyroid|thyrohyoid|transversus|multifidus|erector|spinalis|"
           r"longissimus|iliocostalis|semispinalis|splenius|gemellus|semitendinosus|semimembranosus|"
           r"interosseous|lumbrical|corrugator|frontalis|occipitalis|zygomaticus|risorius|mentalis|nasalis|procerus|"
           r"depressor|elevator|constrictor|coccygeus|puborectalis|cricothyroid|raphe|linea alba|tendinous ring|"
           r"conus elasticus|intertransversari|interspinales|interossei|longus colli")
ARTERY = R(r"arter|aorta|aortic arch|\btrunk\b(?! of (left|right)? ?(coronary|hepatic|portal))|arcade|\barch\b")
VEIN = R(r"vein|vena|venous|\bsinus\b|azygos")
NERVOUS = R(r"nerve|plexus|ganglion|gyrus|lobule|insula|cerebr|cerebell|pons|medulla oblongata|midbrain|thalam|"
            r"hippocamp|colliculus|habenula|pineal|hypothal|tuber cinereum|internal capsule|spinal cord|"
            r"ventricle of brain|lateral ventricle|third ventricle|fourth ventricle|aqueduct|occipital lobe|"
            r"central canal|white matter|commissure|corpus callosum|amygdala|caudate nucleus|putamen|globus pallidus|"
            r"fornix|geniculate|mammillary|septum of telencephalon|stria terminalis|lamina terminalis|"
            r"interventricular foramen|interpeduncular|claustrum|nucleus accumbens|substantia nigra|red nucleus|"
            r"subthalamic|olive|optic chiasm|optic tract")
RESP = R(r"bronch|trachea|larynx|laryng|epiglott|lung|pleura|nasal cavity|nasopharynx")
DIGEST = R(r"esophag|stomach|intestin|colon|duodenum|jejunum|ileum|ileocecal|rectum|anal canal|cecum|appendix|"
           r"liver|hepat|gallbladder|cystic duct|biliar|bile|pancrea|tongue|pharynx|oropharynx|gingiva|palate|"
           r"salivary|parotid|submandibular|sublingual|taenia")
URO = R(r"kidney|ureter|urinary bladder|deferent duct|urethra|prostate|testis|epididym|seminal|penis|ductus deferens|ovary|uterus|vagina")
ENDO = R(r"adrenal|suprarenal|(?<!crico)thyroid|parathyroid|thymus|pituitary|spleen|lymph")
SENSE = R(r"eyeball|cornea|\biris\b|\blens\b|\bretina\b|\bchoroid\b|sclera|vitreous|lacrimal|nasolacrimal|anterior chamber|"
          r"posterior chamber|cochlea|tympanic|auricle|external ear|corona ciliaris|ciliary body|tarsal plate|ligament of (left |right )?lens")
SKIN = R(r"\bskin\b|integument|hair|eyebrow|\blip\b")

# is-a concepts -> system (checked in this order)
ISA_RULES = [
    ("laryngeal cartilage", "Respiratory"),
    ("bone organ", "Skeletal"), ("tooth", "Skeletal"), ("cartilage organ", "Skeletal"),
    ("intervertebral disk", "Skeletal"), ("articular disk of symphysis", "Skeletal"),
    ("ligament organ", "Skeletal"), ("skeletal ligament", "Skeletal"),
    ("muscle organ", "Muscular"), ("tendon", "Muscular"),
    ("artery", "Cardiovascular"), ("vein", "Cardiovascular"),
    ("nerve", "Nervous"), ("segment of neural tree organ", "Nervous"), ("segment of brain", "Nervous"),
]

def tissue_of(name, system):
    n = name.lower()
    if re.search(r"tendon|cartilage|ligament|dis[ck]\b|meniscus|retinaculum|aponeurosis", n): return "Connective"
    if "cavity of" in n and system == "Cardiovascular": return "Blood"
    if re.search(r"valve|leaflet|cusp|chorda", n): return "Valve"
    if system == "Skeletal": return "Connective" if CONNECTIVE.search(n) else "Bone"
    if system == "Muscular": return "Muscle"
    if re.search(r"papillary", n): return "Muscle"
    if re.search(r"bronch|trachea", n): return "Airway"
    if re.search(r"biliar|bile|hepatic duct|cystic duct|pancreatic duct", n): return "Bile"
    if ARTERY.search(n): return "Artery"
    if VEIN.search(n): return "Vein"
    if "white matter" in n or "internal capsule" in n: return "WhiteMatter"
    if re.search(r"ventricle|aqueduct|central canal", n) and system == "Nervous": return "CSF"
    if re.search(r"gyrus|lobule|insula|occipital lobe", n): return "Cortex"
    if system == "Nervous" and re.search(r"nerve|ganglion|plexus", n): return "Nerve"
    if system == "Nervous": return "Nervous"
    if system == "Skin": return "Skin"
    if system == "Sense organs": return "Sense"
    return "Organ"

def main(index, elements, out, isa_elements=None):
    names = OrderedDict()
    with open(index, encoding="utf-8") as f:
        next(f)
        for line in f:
            c = line.rstrip("\n").split("\t")
            if len(c) >= 3: names[c[0]] = c[2]

    concepts = defaultdict(set)
    with open(elements, encoding="utf-8") as f:
        next(f)
        for line in f:
            c = line.rstrip("\n").split("\t")
            if len(c) >= 3: concepts[c[1].lower()].add(c[2])

    isa = defaultdict(set)
    if isa_elements:
        with open(isa_elements, encoding="utf-8") as f:
            next(f)
            for line in f:
                c = line.rstrip("\n").split("\t")
                if len(c) >= 3: isa[c[1].lower()].add(c[2])

    def in_concept(fid, concept): return fid in concepts.get(concept, ())

    def isa_system(fid):
        for concept, system in ISA_RULES:
            if fid in isa.get(concept, ()): return system
        return None

    rows, counts = [], defaultdict(int)
    for fid, name in names.items():
        n = name.lower()
        organ = next((disp for concept, disp in ORGANS if in_concept(fid, concept)), "")

        # system: organ membership first, then vessels, then hierarchy + name rules
        if organ in ("Heart",): system = "Cardiovascular"
        elif organ == "Brain": system = "Nervous"
        elif organ in ("Right lung", "Left lung"): system = "Respiratory"
        elif organ in ("Liver",): system = "Digestive"
        elif organ == "Pancreas": system = "Digestive"
        elif not n: system = "Other"
        elif SKIN.search(n) or in_concept(fid, "integument"): system = "Skin"
        elif SENSE.search(n) and not BONE.search(n) and not re.search(r"nerve|plexus", n): system = "Sense organs"
        elif isa_system(fid): system = isa_system(fid)
        elif BONE.search(n): system = "Skeletal"
        elif SENSE.search(n) and not re.search(r"nerve|plexus", n): system = "Sense organs"
        elif re.search(r"gallbladder", n): system = "Digestive"
        elif (in_concept(fid, "skeletal system") and not CONNECTIVE.search(n)): system = "Skeletal"
        elif CONNECTIVE.search(n): system = "Skeletal"
        elif ARTERY.search(n) or VEIN.search(n) or in_concept(fid, "cardiovascular system"): system = "Cardiovascular"
        elif MUSCLE.search(n): system = "Muscular"
        elif NERVOUS.search(n) or in_concept(fid, "nervous system"): system = "Nervous"
        elif RESP.search(n) or in_concept(fid, "respiratory system"): system = "Respiratory"
        elif URO.search(n) or in_concept(fid, "urinary system") or in_concept(fid, "genital system"): system = "Urinary & reproductive"
        elif ENDO.search(n) or in_concept(fid, "endocrine system"): system = "Endocrine & lymphoid"
        elif DIGEST.search(n) or in_concept(fid, "alimentary system"): system = "Digestive"
        else: system = "Other"

        rows.append(OrderedDict([("file", fid), ("name", name), ("system", system),
                                 ("organ", organ), ("tissue", tissue_of(name, system))]))
        counts[system] += 1

    with open(out, "w", encoding="utf-8") as f:
        json.dump(OrderedDict([("source", "BodyParts3D 4.0 (part-of tree), CC BY 4.0"),
                               ("systems", SYSTEMS), ("structures", rows)]), f, ensure_ascii=False, indent=1)
    for s in SYSTEMS: print(f"{s:24s} {counts[s]}")
    return rows

if __name__ == "__main__":
    main(*sys.argv[1:5])
