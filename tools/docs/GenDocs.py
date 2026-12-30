"""Builds the function reference for one toolkit from its manifest plus real answers."""
import json, io, subprocess, sys, re

IBU = "CC(C)Cc1ccc(cc1)C(C)C(=O)O"   # ibuprofen, the molecule every example uses

# Extra arguments for the functions that need more than a molecule.
EXTRA = {
    "CDK_WeightOfElement": ["C"],
    "CDK_HasSubstructMatch": ["c1ccccc1"],
    "CDK_CountSubstructMatches": ["[CH3]"],
    "CDK_ApplySmirks": ["[C:1](=[O:2])[O;H1:3]>>[C:1](=[O:2])[O;H0:3]C"],
    "CDK_SmirksProducts": ["[c;H1:1]>>[c;H0:1]F"],
    "CDK_BCUTWithIndex": ["1"],
    "RDKit_HasSubstructMatch": ["c1ccccc1"],
    "RDKit_CountSubstructMatches": ["[CH3]"],
    "RDKit_ChiNn": ["2"],
    "RDKit_ChiNv": ["2"],
    "RDKit_RunReactionSmiles": ["Cc1ccccc1"],
    "RDKit_TverskySimilarity": [None, "0.5", "0.5"],
}
# The similarity functions take two fingerprints, not a molecule.
SIMILARITY = re.compile(r"Similarity$|^CDK_Tanimoto$")


def group_of(name, description, toolkit):
    """Which section a function belongs in. First match wins, so order matters."""
    n = name.split("_", 1)[1]
    rules = [
        ("Names (OPSIN)", lambda: name.startswith("OPSIN_")),
        ("Names (openclatura)", lambda: name.startswith("Openclatura_")),
        ("Fragment counts", lambda: n.startswith("fr_")),
        ("Surface-area contributions (VSA)", lambda: "_VSA" in n or n.startswith("VSA_")),
        ("Mass to composition", lambda: n in (
            "FormulasFromMass", "FormulaFromMass", "MassOfFormula")),
        ("Scaffolds", lambda: n in ("MurckoScaffold", "GenericScaffold")),
        ("Mass and composition", lambda: n == "WeightOfElement"),
        ("Standardizing", lambda: n in (
            "Cleanup", "Normalize", "Reionize", "DisconnectMetals", "LargestFragment",
            "Uncharge", "CanonicalTautomer", "FragmentParent", "ChargeParent",
            "TautomerParent", "IsotopeParent", "StereoParent", "SuperParent", "StripMol")),
        ("Similarity", lambda: bool(SIMILARITY.search(name))),
        ("Fingerprints", lambda: "Fingerprint" in n or re.match(r"^[EF]CFP\d$", n)
            or n in ("RDKFingerprint", "MACCSKeysFingerprint", "LayeredFingerprint",
                     "PatternFingerprint", "MorganFingerprint")),
        ("Structural alerts", lambda: "StructuralAlert" in n),
        ("Substructures", lambda: "Substruct" in n or n == "Smarts"),
        ("Reactions", lambda: n in ("ApplySmirks", "SmirksProducts")),
        ("Reading and writing", lambda: n in (
            "SMILES", "Smiles", "CXSmiles", "MolBlock", "InChI", "InChIKey", "MolFormula",
            "PDBBlock", "XYZBlock", "TPLBlock", "AddHs", "RemoveHs", "Generate3D",
            "EmbedMolecule") or n.startswith("ParseTo")),
        ("Mass and composition", lambda: n in (
            "MolecularWeight", "MolWt", "ExactMass", "ExactMolWt", "MonoIsotopicMass",
            "HeavyAtomMolWt", "AMolarRefractivity", "MolMR", "FormalCharge",
            "NumValenceElectrons", "NumRadicalElectrons")),
        ("Lipophilicity and solubility", lambda: "logP" in n or "LogP" in n
            or n in ("ALogP", "MolLogP", "QED", "TPSA", "LabuteASA", "FractionalPSA")),
        ("Three dimensions", lambda: n in (
            "WHIM", "CPSA", "GravitationalIndex", "MomentOfInertia", "LengthOverBreadth",
            "PetitjeanShapeIndex", "GETAWAY", "MORSE", "RDF", "AUTOCORR3D", "PBF",
            "PMI1", "PMI2", "PMI3", "NPR1", "NPR2", "RadiusOfGyration",
            "Asphericity", "Eccentricity", "SpherocityIndex", "InertialShapeFactor",
            "MMFFOptimize", "UFFOptimize")),
        ("Counting what is there", lambda: n.startswith("Num") or n.endswith("Count")
            or n in ("AtomCount", "BondCount", "NumAtoms", "NumBonds", "RingCount",
                     "HeavyAtomCount", "NOCount", "NHOHCount", "SpiroAtomCount",
                     "AromaticAtomsCount", "AromaticBondsCount")),
        ("Partial charges and electronic state", lambda: "PartialCharge" in n
            or "EState" in n or n in ("AutocorrelationCharge", "Ipc", "AvgIpc")),
        ("Shape and branching indices", lambda: n.startswith("Chi") or n.startswith("Kappa")
            or n in ("BalabanJ", "BertzCT", "HallKierAlpha", "Phi", "ZagrebIndex",
                     "WienerNumbers", "WeightedPath", "PetitjeanNumber", "VAdjMa",
                     "EccentricConnectivityIndex", "FragmentComplexity", "SPS",
                     "MDE", "KierHallSmarts")),
    ]
    for title, test in rules:
        if test():
            return title
    return "Everything else"


ORDER = ["Reading and writing", "Names (OPSIN)", "Names (openclatura)", "Substructures", "Reactions",
         "Structural alerts", "Scaffolds", "Standardizing",
         "Mass to composition", "Mass and composition",
         "Lipophilicity and solubility", "Counting what is there",
         "Shape and branching indices", "Partial charges and electronic state",
         "Surface-area contributions (VSA)", "Fragment counts", "Fingerprints",
         "Similarity", "Three dimensions", "Everything else"]


def ask(worker_cmd, calls):
    """Runs every call through one worker and returns the answers in order.

    One question at a time, and its answer read before the next is asked.
    Writing all of them first deadlocks: a fingerprint is a long line, and once
    the worker's stdout buffer is full it stops reading our stdin, while we are
    still writing and not yet reading.
    """
    p = subprocess.Popen(worker_cmd, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                         stderr=subprocess.DEVNULL, text=True, encoding="utf-8")
    out = []
    for i, (fn, args) in enumerate(calls):
        p.stdin.write(json.dumps({"id": i, "fn": fn, "args": args}) + "\n")
        p.stdin.flush()
        line = p.stdout.readline()
        try:
            out.append(json.loads(line))
        except Exception:
            out.append({"ok": False, "error": "no answer"})
    p.stdin.close()
    p.wait(timeout=120)
    return out


def shown(answer, limit=46):
    if not answer.get("ok"):
        return "`#VALUE!`"
    v = answer.get("value")
    if v is None:
        return "`#N/A`"
    if isinstance(v, bool):
        return "TRUE" if v else "FALSE"
    if isinstance(v, (int, float)):
        text = ("%.6g" % v)
    elif isinstance(v, list):
        # Numbers are shortened to keep the table readable; strings are quoted
        # as the cell quotes them, so that a list of names does not read as a
        # list of bare words.
        text = "[" + ", ".join("%.6g" % x if isinstance(x, (int, float))
                               else json.dumps(x) for x in v) + "]"
    elif "V2000" in str(v) or "V3000" in str(v):
        # A MOL block carries the date and time it was written, which would make
        # the generated file differ on every run for no reason anyone cares about.
        return "`(MOL block, %d lines)`" % len(str(v).strip().split("\n"))
    else:
        text = str(v).replace("\n", " ").replace("|", "\\|")
    if len(text) > limit:
        text = text[:limit - 1] + "\u2026"
    return "`" + text + "`"
