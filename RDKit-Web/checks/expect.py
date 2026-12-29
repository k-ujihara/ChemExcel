"""Writes expected.json: what RDKit-Excel answers, for the web add-in to be held to.

    ..\\..\\RDKit-Worker\\dist\\python\\python.exe expect.py

Run it again when either side moves to another RDKit. Asks the desktop worker itself, so
an answer is wrong here only if it is wrong there.
"""

import hashlib
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "RDKit-Worker"))
sys.dont_write_bytecode = True
import rdkit_worker  # noqa: E402

MOLECULES = [
    "C", "CCO", "c1ccccc1C", "CC(C)Cc1ccc(cc1)C(C)C(=O)O", "CC(=O)Nc1ccc(O)cc1",
    "CC(=O)Oc1ccccc1C(=O)O", "CN1C=NC2=C1C(=O)N(C(=O)N2C)C", "CC(=O)[O-].[Na+]",
    "C[C@H](N)C(=O)O", "C[N+](C)(C)C.[Cl-]", "F/C=C/F", "F/C=C\\F", "[2H]C([2H])([2H])O",
    "O=[N+]([O-])c1ccccc1", "C1CC2(C1)CCNCC2", "C1CC2CCC1C2", "C#CC#N", "BrCCBr", "[H][H]",
    "CS(=O)(=O)N", "OP(=O)(O)O", "c1ccc2[nH]ccc2c1", "[Fe+2]", "C[Si](C)(C)C", "OB(O)c1ccccc1",
    "CN1CCC[C@H]1c1cccnc1",
    "CC1(C)S[C@@H]2[C@H](NC(=O)Cc3ccccc3)C(=O)N2[C@H]1C(=O)O",
    "C[C@]12CC[C@H]3[C@@H](CCC4=CC(=O)CC[C@]34C)[C@@H]1CC[C@@H]2O",
    "CC(C)(C)NCC(O)c1ccc(O)c(CO)c1", "O=C(O)CCCCCCCCCCCCCCCCC",
    "Clc1ccccc1C1=NCC(=O)Nc2ccc(cc12)[N+](=O)[O-]",
    "CN1CC[C@]23c4c5ccc(O)c4O[C@H]2[C@@H](O)C=C[C@H]3[C@H]1C5",
]
SMARTS = ["c1ccccc1", "c:c", "[OX2H]", "C=O", "[#7]", "*~*", "[C@H]", "[$(C(=O)O)]"]
REACTIONS = [
    ("[C:1](=[O:2])[OH].[N;!$(NC=O):3]>>[C:1](=[O:2])[N:3]", "CC(=O)O.NC"),
    ("[C:1](=[O:2])[OH].[N;!$(NC=O):3]>>[C:1](=[O:2])[N:3]", "OC(=O)c1ccccc1.NCCN"),
    ("[C:1][Br]>>[C:1]O.[Br]", "CCBr"),
    ("[c:1][Cl]>>[c:1]N", "Clc1ccncc1"),
    ("[N:1]>>[N:1]C", "CCO"),
    ("[C:1].[N:2]>>[C:1][N:2]", "C"),
    ("[C:1][OH:2]>>[C:1][O:2]C", "[2H]C([2H])([2H])O"),
    ("not a reaction", "C"),
]
BITS = ["0" * 16, "1" * 16, "1" * 8 + "0" * 8, "0" * 8 + "1" * 8, "01" * 8, "0001" * 4]


def ask(name, *args):
    return rdkit_worker.handle({"id": 0, "fn": "RDKit_" + name, "args": list(args)})


def main():
    with open(os.path.join(HERE, "..", "functions.json"), encoding="utf-8") as file:
        offered = {f["id"]: [p["name"] for p in f["parameters"]] for f in json.load(file)["functions"]}
    names = {f["name"][6:].upper(): f["name"][6:] for f in rdkit_worker.manifest()["functions"]}
    blocks = [ask("EmbedMolecule", smiles)["value"] for smiles in ("C[C@H](N)C(=O)O", "F/C=C\\F")]
    blocks.append(ask("MolBlock", "CN1CCC[C@H]1c1cccnc1")["value"])
    molecules = MOLECULES + blocks

    calls = []
    for function, parameters in offered.items():
        if function == "STRUCTURE":
            continue
        if parameters == ["molecule"]:
            calls += [(function, m) for m in molecules + ["c1ccc", "CC(C)(C)(C)C"]]
        elif parameters[0] == "fingerprint1":
            extra = [(), (0.9, 0.1), (1, 1)] if function == "TVERSKYSIMILARITY" else [()]
            calls += [(function, a, b, *e) for a in BITS for b in BITS + ["01"] for e in extra]
    for m in molecules:
        calls.append(("SMILES", m))
        for i, value in enumerate([False, True, 0, False, True, True]):
            options = [None] * 6
            options[i] = value
            calls.append(("SMILES", m, *options))
        calls += [("SMARTS", m), ("SMARTS", m, False), ("INCHI", m), ("INCHI", m, "/FixedH")]
        calls += [("MORGANFINGERPRINT", m), ("MORGANFINGERPRINT", m, 3, 1024)]
        for smarts in SMARTS:
            calls += [("HASSUBSTRUCTMATCH", m, smarts), ("COUNTSUBSTRUCTMATCHES", m, smarts),
                      ("COUNTSUBSTRUCTMATCHES", m, smarts, False)]
    calls.append(("HASSUBSTRUCTMATCH", "C", "c1cc("))
    calls += [("RUNREACTIONSMILES", *r) for r in REACTIONS]

    cases = []
    for function, *args in calls:
        answer = ask(names[function], *args)
        if not answer["ok"]:
            expected = {"refused": True}
        elif isinstance(answer["value"], str) and re.fullmatch("[01]{100,}", answer["value"]):
            expected = {"sha256": hashlib.sha256(answer["value"].encode()).hexdigest()}
        else:
            expected = {"value": answer["value"]}
        cases.append({"fn": function, "args": args, **expected})

    with open(os.path.join(HERE, "expected.json"), "w", encoding="utf-8", newline="\n") as file:
        file.write("[\n" + ",\n".join(json.dumps(c, ensure_ascii=False) for c in cases) + "\n]\n")
    print("%d answers" % len(cases), file=sys.__stdout__)


main()
