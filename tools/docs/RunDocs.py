import json, io, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from GenDocs import IBU, EXTRA, group_of, ORDER, ask, shown

TOOLKIT = sys.argv[1]

if TOOLKIT == "CDK":
    manifest = "CDK-Worker/dist/functions.json"
    cmd = [r"CDK-Worker\dist\jre\bin\java.exe", "-cp",
           r"CDK-Worker\dist\cdk-worker.jar;CDK-Worker\dist\lib\*",
           "chemexcel.worker.Main"]
else:
    manifest = "RDKit-Worker/dist/functions.json"
    cmd = [r"RDKit-Worker\dist\python\python.exe", "-I",
           r"RDKit-Worker\rdkit_worker.py"]

funcs = [f for f in json.load(io.open(manifest, encoding="utf-8"))["functions"]
         if not f.get("hidden")]

# A fingerprint to compare against, for the similarity functions.
fp_fn = "CDK_ECFP4" if TOOLKIT == "CDK" else "RDKit_MorganFingerprint"
prep = ask(cmd, [(fp_fn, [IBU]), (fp_fn, ["CC(=O)Oc1ccccc1C(=O)O"]),
                 ((TOOLKIT + "_Generate3D") if TOOLKIT == "CDK" else "RDKit_EmbedMolecule",
                  [IBU] if TOOLKIT == "CDK" else [IBU, "", "TRUE"])])
fp1 = prep[0].get("value")
fp2 = prep[1].get("value")
mol3d = prep[2].get("value") if prep[2].get("ok") else IBU

calls = []
for f in funcs:
    name = f["name"]
    params = f.get("parameters", [])
    group = group_of(name, f["description"], TOOLKIT)
    if group == "Similarity":
        args = [fp1] + [a if a is not None else fp2 for a in EXTRA.get(name, [fp2])]
    elif group == "Structural alerts":
        # Ibuprofen matches nothing, which shows the functions working
        # and teaches nothing. This catechol chalcone matches.
        args = ["O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1"]
    elif group == "Mass to composition":
        # These take a mass, not a molecule. 206.1307 is ibuprofen's.
        args = ["C13H18O2"] if name.endswith("MassOfFormula") else [206.1307, "5ppm"]
    elif group == "Standardizing":
        # 2-hydroxypyridine for the tautomer functions: the salt is charged, and
        # CDK rightly refuses to guess the tautomers of a charged molecule.
        args = ["Oc1ccccn1"] if "Tautomer" in name \
            else ["[Na+].CC(C)Cc1ccc(cc1)C(C)C(=O)[O-]"]
    elif name == "RDKit_RunReactionSmiles":
        args = ["[C:1]>>[C:1]C", "Cc1ccccc1"]
    elif group == "Names (OPSIN)":
        args = ["2-[4-(2-methylpropyl)phenyl]propanoic acid"]
    elif group == "Three dimensions":
        args = [mol3d]
    else:
        args = [IBU] + [a for a in EXTRA.get(name, [])]
    calls.append((name, args))

answers = ask(cmd, calls)

by_group = {}
for f, (name, args), answer in zip(funcs, calls, answers):
    by_group.setdefault(group_of(name, f["description"], TOOLKIT), []).append((f, args, answer))

out = []
for title in ORDER:
    rows = by_group.pop(title, None)
    if not rows:
        continue
    out.append((title, sorted(rows, key=lambda r: r[0]["name"].lower())))
for title in sorted(by_group):
    out.append((title, sorted(by_group[title], key=lambda r: r[0]["name"].lower())))

io.open("doc.part.json", "w", encoding="utf-8").write(json.dumps(
    [[t, [[f["name"], f["description"], f.get("parameters", []), shown(a)]
          for f, _, a in rows]] for t, rows in out], ensure_ascii=False))
print(TOOLKIT, "groups:")
for t, rows in out:
    print("  %-38s %d" % (t, len(rows)))
