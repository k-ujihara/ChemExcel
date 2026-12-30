# -*- coding: utf-8 -*-
"""Turns the gathered data into the two reference files."""
import json, io, sys

IBU = "CC(C)Cc1ccc(cc1)C(C)C(=O)O"

INTRO = {}

INTRO["CDK"] = u"""CDK-Excel functions
===================

Every worksheet function CDK-Excel offers, what it answers, and what it answers
for one molecule so you can see the shape of the result before you type it.

Unless a section says otherwise, the **Example answer** column is for ibuprofen,
`%s`, so the numbers can be compared down a column.
Where a function needs more than a molecule, the extra arguments used are given
under the table.

This list is generated from the worker's own manifest and from running every
function, so it cannot drift from what the add-in registers. `CDK` and
`CDK_Diagnostics` come from the add-in rather than the worker and are described
at the end.

Arguments in **bold** are required; the rest have defaults. Every function takes
the molecule as SMILES, InChI, CML or a MOL block, and works out which it was
given.

What the two toolkits can do that is not here yet is in [TODO.md](TODO.md). The
RDKit add-in's functions are in
[RDKit-Functions.md](RDKit-Functions.md).

""" % IBU

INTRO["RDKit"] = u"""RDKit-Excel functions
=====================

Every worksheet function RDKit-Excel offers, what it answers, and what it answers
for one molecule.

Unless a section says otherwise, the **Example answer** column is for ibuprofen,
`%s`. Where a function needs more than a molecule, the
extra arguments used are given under the table.

Most of these came from RDKit's own descriptor list rather than being written out
one by one, which is why there are 280 of them and why some descriptions are
RDKit's own terse wording. The list is generated from the worker's manifest and
from running every function.

Arguments in **bold** are required; the rest have defaults. Every function takes
the molecule as SMILES, InChI or a MOL block, and works out which it was given.

What is not implemented yet is in [TODO.md](TODO.md). The CDK add-in's functions
are in [CDK-Functions.md](CDK-Functions.md).

""" % IBU

# A sentence before each table, where the group deserves one.
NOTES = {
 ("CDK", "Three dimensions"): u"""These need coordinates, which a SMILES does not carry. Pass them a MOL block
that has them, or build one with `CDK_Generate3D`; given a flat structure they
answer `#N/A`. The examples below were run on
`CDK_Generate3D("%s")`.""" % IBU,
 ("CDK", "Fingerprints"): u"""Each returns a string of bits, or for the circular ones a sparse list. Feed two
of them to `CDK_Tanimoto` to compare molecules. The examples are truncated; the
real answers are hundreds of characters.""",
 ("CDK", "Similarity"): u"""Takes two fingerprints, not two molecules. The example compares ibuprofen with
aspirin, both as `CDK_ECFP4`.""",
 ("CDK", "Substructures"): u"""The pattern is SMARTS, read by CDK, which differs from RDKit's reading in
places. Symmetry is counted once unless the third argument says otherwise.""",
 ("CDK", "Reactions"): u"""A SMIRKS says what to look for and what to turn it into. `CDK_ApplySmirks`
changes every place it matches, all in one product; `CDK_SmirksProducts` changes one
place at a time and lists a product for each, which CDK_Spill spreads over the cells
beside it. Places that are equivalent by symmetry each give their own product, so the
same structure can be listed twice. Both answer #N/A where the SMIRKS matches nowhere.
Several reactants go in one cell, joined by a full stop.

Hydrogens are not adjusted to fit unless asked: write the new count on an atom that
gains or loses a bond, as the example does on the oxygen, or pass `"RDKIT"` as
`options` to have the SMIRKS read the way RDKit does, which works the hydrogens out
again. `"DAYLIGHT"` is the other preset, and CDK's own option names, such as
`"RECOMPUTE_HYDROGENS"`, can be given separated by commas.""",
 ("CDK", "Names (OPSIN)"): u"""These take an IUPAC name, not a structure. OPSIN is a separate library that the
CDK worker carries, which is why the names start differently. The example is
`"2-[4-(2-methylpropyl)phenyl]propanoic acid"`, which is ibuprofen written out.""",
 ("RDKit", "Three dimensions"): u"""These read a geometry, so a flat structure gets a refusal rather than a number.
Build coordinates with `RDKit_EmbedMolecule`, whose third argument settles them
with the MMFF force field; the examples were run on
`RDKit_EmbedMolecule("%s", , TRUE)`.

The five that answer with many values take an optional index, counted from 1, so
that one number can be had without cutting it out of a 273-element array:
`=RDKit_WHIM(A1, 2)`.

`RDKit_MMFFOptimize` and `RDKit_UFFOptimize` settle a geometry that already
exists; neither invents one. They keep the hydrogens, which the force field
pushes on and the descriptors measure. MMFF94 is the default, and "MMFF94s" asks
for the variant that holds a delocalized nitrogen flat -- the same for a molecule
with no such nitrogen, a few tenths of an angstrom apart for an amide.""" % IBU,
 ("RDKit", "Fragment counts"): u"""RDKit's built-in substructure counts, each one a named functional group. All 85
work the same way: they count how many times the group occurs.""",
 ("RDKit", "Surface-area contributions (VSA)"): u"""Surface area split into bins by some atomic property: `SlogP_VSA` by
lipophilicity, `SMR_VSA` by refractivity, `PEOE_VSA` by partial charge,
`EState_VSA` and `VSA_EState` by electrotopological state. Each bin is a
separate function, which is why there are 57.""",
 ("RDKit", "Structural alerts"): u"""Published lists of substructures that make a compound a poor thing to follow
up: dyes and redox cyclers that light up any assay they are in, groups that
react with the protein rather than bind it, things nobody wants in a screening
deck.

The example is a catechol chalcone, `"O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1"`, which
matches; ibuprofen matches nothing, which would show less. The optional second
argument picks the set -- PAINS by default, or PAINS_A, PAINS_B, PAINS_C, BRENK,
NIH, ZINC, CHEMBL, one of the CHEMBL_ sets, or ALL. Case does not matter.

A match is a reason to look harder, never a verdict. Plenty of sold drugs match
one of these, and the sets disagree with each other: which alert matched is the
part worth reading, which is why `RDKit_StructuralAlerts` gives the names.""",
 ("CDK", "Scaffolds"): u"""The core a series is built on, with everything hanging off the outside taken
away. A column of these groups a set of compounds. The generic form goes one step
coarser: every atom a carbon, every bond single, so only the shape is left. A
molecule with no ring has no scaffold and answers #N/A.

CDK writes the Kekule form and drops stereochemistry, and its framework drops double
bonds pointing out of a ring -- where the ring system needed them the result carries
atoms with unfilled valences, written in brackets. Still a usable key, but not a
structure you can draw.""",

 ("CDK", "Mass to composition"): u"""The question a mass spectrum leaves you with. The search counts atoms, so it
would offer C5H145 beside C13H18O2 -- both weigh 206.13 -- and every candidate is
weighed against the bonds its atoms can actually make before it is passed on. The
list comes back closest first, and CDK_Spill spreads it over the
cells beside it. Both add-ins answer identically.""",

 ("CDK", "Standardizing"): u"""Put molecules into one form so that a join or a lookup matches. Each answers in
the notation it was asked in, so a column of SMILES stays a column of SMILES.
**SuperParent** is all of them at once and is usually the one to join on.

The example is the sodium salt `"[Na+].CC(C)Cc1ccc(cc1)C(C)C(=O)[O-]"` rather
than ibuprofen itself, since a molecule already in standard form shows nothing.
The two tautomer functions use 2-hydroxypyridine, `"Oc1ccccn1"`, which has a
tautomer to choose between.

CDK has no single module for this and each one is built from parts, so two of
RDKit's have no counterpart: nothing in CDK rewrites an unusually drawn
functional group, which is why there is no `CDK_Normalize` and no `CDK_Cleanup`.
CDK's tautomer generator also goes through InChI, which refuses a mixture and
quietly wrecks a charged molecule, so `CDK_CanonicalTautomer` turns both away
rather than answer, and says which function to use instead.""",
 ("RDKit", "Names (openclatura)"): u"""openclatura is a separate library that the RDKit worker carries, which is why the
name starts differently. It builds a name from the structure by the IUPAC
recommendations of 2013 rather than looking one up, so a drug gets its systematic name
and not the one it is sold under. A `style` of `"TRADITIONAL"` writes 2-butene for
but-2-ene and mercapto for sulfanyl.

It answers `#VALUE!` for what it cannot name, which includes most metals, radicals and
isotope labels, and `RDKit_Diagnostics` then says why.

**Check a name before relying on it.** openclatura is in beta, and a wrong name looks
like any other. Of about 4,100 structures from PubChem, ZINC22 and QM9, five got the name
of another structure when OPSIN read it back: three had lost part of their
stereochemistry, and two, both with double bonds between nitrogens, had other bonds. OPSIN could
not read 25 more. With CDK-Excel installed,
`=CDK_InChIKey(OPSIN_ParseToSmiles(Openclatura_IUPACName(A1)))=CDK_InChIKey(A1)` makes
the same check.""",

 ("RDKit", "Scaffolds"): u"""The core a series is built on, with everything hanging off the outside taken
away. A column of these groups a set of compounds. The generic form goes one step
coarser: every atom a carbon, every bond single, so only the shape is left. A
molecule with no ring has no scaffold and answers #N/A.

RDKit keeps aromaticity and stereochemistry, and keeps double bonds pointing out of a
ring, so caffeine comes back as a structure rather than a skeleton with gaps.""",

 ("RDKit", "Mass to composition"): u"""The question a mass spectrum leaves you with. The search counts atoms, so it
would offer C5H145 beside C13H18O2 -- both weigh 206.13 -- and every candidate is
weighed against the bonds its atoms can actually make before it is passed on. The
list comes back closest first, and RDKit_Spill spreads it over the
cells beside it. Both add-ins answer identically.""",

 ("RDKit", "Standardizing"): u"""Put molecules into one form so that a join or a lookup matches. Each answers in
the notation it was asked in, so a column of SMILES stays a column of SMILES.
**SuperParent** is all of the parent functions at once and is usually the one to
use.

The example here is the sodium salt `"[Na+].CC(C)Cc1ccc(cc1)C(C)C(=O)[O-]"`
rather than ibuprofen itself, since a molecule already in standard form shows
nothing. Watch which functions drop the sodium and which neutralize the acid --
they are not the same ones. `Uncharge` leaves this one as it is, which is right:
the sodium already balances the charge. And a name is not a promise -- the
column says what each one actually did.""",
 ("RDKit", "Similarity"): u"""Takes two fingerprints, not two molecules. The example compares ibuprofen with
aspirin, both as `RDKit_MorganFingerprint`.""",
 ("RDKit", "Fingerprints"): u"""Feed two of them to one of the similarity functions. The examples are
truncated.""",
}

EXTRA_SHOWN = {
 "CDK_HasSubstructMatch": u'`"c1ccccc1"`',
 "CDK_CountSubstructMatches": u'`"[CH3]"`',
 "CDK_ApplySmirks": u'`"[C:1](=[O:2])[O;H1:3]>>[C:1](=[O:2])[O;H0:3]C"`',
 "CDK_SmirksProducts": u'`"[c;H1:1]>>[c;H0:1]F"`',
 "CDK_BCUTWithIndex": u'`1`',
 "RDKit_HasSubstructMatch": u'`"c1ccccc1"`',
 "RDKit_CountSubstructMatches": u'`"[CH3]"`',
 "RDKit_ChiNn": u'`2`',
 "RDKit_ChiNv": u'`2`',
 "RDKit_RunReactionSmiles": u'reaction `"[C:1]>>[C:1]C"`, reactants `"Cc1ccccc1"`',
 "RDKit_TverskySimilarity": u'a `0.5`, b `0.5`',
}


def arguments(params):
    if len(params) <= 1:
        return u"\u2014"
    bits = []
    for q in params[1:]:
        bits.append(q["name"] if q.get("optional") else "**%s**" % q["name"])
    return ", ".join(bits)


def emit(toolkit, data, path):
    out = [INTRO[toolkit]]
    total = sum(len(rows) for _, rows in data)
    out.append(u"There are **%d** of them.\n\n" % total)
    out.append(u"Contents\n--------\n\n")
    for title, rows in data:
        anchor = title.lower().replace(" ", "-").replace("(", "").replace(")", "")
        out.append(u"- [%s](#%s) \u2014 %d\n" % (title, anchor, len(rows)))
    out.append(u"\n")
    for title, rows in data:
        out.append(u"\n%s\n%s\n\n" % (title, "-" * len(title)))
        note = NOTES.get((toolkit, title))
        if note:
            out.append(note + u"\n\n")
        out.append(u"| Function | Other arguments | What it answers | Example answer |\n")
        out.append(u"|---|---|---|---|\n")
        notes_needed = []
        for name, description, params, example in rows:
            out.append(u"| `%s` | %s | %s | %s |\n"
                       % (name, arguments(params), description.replace("|", "\\|"), example))
            if name in EXTRA_SHOWN:
                notes_needed.append((name, EXTRA_SHOWN[name]))
        if notes_needed:
            out.append(u"\nThe example used ")
            out.append(u"; ".join(u"%s for `%s`" % (v, n) for n, v in notes_needed))
            out.append(u".\n")
    out.append(u"""

From the add-in rather than the toolkit
---------------------------------------

| Function | What it answers |
|---|---|
| `%(p)s(name, molecule, ...)` | Calls any function above by name, so the name can come from a cell. `=%(p)s("XLogP", A1)` is the same question as `=%(p)s_XLogP(A1)`. |
| `%(p)s_Diagnostics()` | How many functions are registered, which toolkit version answers them, whether it is running, and the last problem it reported. The first thing to look at when something is wrong. |
| `%(p)s_Spill(value, [down])` | Spreads a JSON list over the cells beside it. A list of lists becomes a table, one row each, squared off with blanks. `down` turns a plain list on its side. Needs Excel 365. |
""" % {"p": toolkit})
    io.open(path, "w", encoding="utf-8", newline="\n").write(u"".join(out))
    print("wrote %s: %d functions" % (path, total))


S = sys.argv[1]
emit("CDK", json.load(io.open(S + "/cdk.json", encoding="utf-8")), "CDK-Functions.md")
emit("RDKit", json.load(io.open(S + "/rdkit.json", encoding="utf-8")), "RDKit-Functions.md")
