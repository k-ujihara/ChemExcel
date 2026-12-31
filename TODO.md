What is not implemented yet
===========================

The toolkits can do a good deal more than the add-ins expose. This is what was found when CDK 2.14.1 and RDKit 2026.09.3 — the versions the installers bundle — were gone through, and later openclatura 0.4.6 and the RDKit.js 2026.9.3 of the web add-in, and what each item would cost.

What a toolkit is said to do here was checked against the bundled one, not against its documentation: where a line says something works, it was run. Nothing here is promised, and the order inside each section is roughly the order worth doing them in.

As it stands: **CDK-Excel offers 104 functions** plus four from OPSIN, and **RDKit-Excel offers 307** plus one from openclatura. **RDKit-Web offers 75.**


Where the add-ins differ
------------------------

These are the gaps worth closing first, because a person who uses more than one will trip over them. What RDKit-Web lacks is mostly missing from RDKit.js itself; see [RDKit-Web](#rdkit-web). The rest of this file is about each toolkit on its own.

| | CDK-Excel | RDKit-Excel | RDKit-Web |
|---|---|---|---|
| Reading InChI | yes | yes | **none** |
| Substructure search | yes | yes | yes |
| 3D coordinates | `CDK_Generate3D` | `RDKit_EmbedMolecule` | **none** |
| Standardizing | 8 functions | 14 functions | **none** |
| Scaffolds | Murcko, generic | Murcko, generic | **none** |
| Reactions | `CDK_ApplySmirks`, `CDK_SmirksProducts` | `RDKit_RunReactionSmiles` | `RDKIT.RUNREACTIONSMILES` |
| Similarity measures | Tanimoto only | 13 measures | 13 measures |
| Mass → formula | 3 functions | 3 functions | **none** |
| Partial charges | 4 functions | 4 functions | **none** |
| Force fields | **none** | MMFF94, MMFF94s, UFF | **none** |
| Conformers | one | one | **none** |
| Name → structure | OPSIN | **none** | **none** |
| Structure → name | **none** | openclatura | **none** |

**Standardizing with CDK** is now eight functions, built from parts because CDK has no equivalent of `rdMolStandardize`. Two of RDKit's have no counterpart and will not get one: nothing in CDK rewrites an unusually drawn functional group, so `Normalize` and `Cleanup` cannot be written honestly. CDK's tautomer generator works through InChI, which refuses a mixture and wrecks a charged molecule, so `CDK_CanonicalTautomer` turns both away rather than answer.

**Reactions** are not the same question in CDK and RDKit. `CDK_ApplySmirks` applies a SMIRKS to one molecule, everywhere it matches, and `CDK_SmirksProducts` one place at a time; `RDKit_RunReactionSmiles` and `RDKIT.RUNREACTIONSMILES` hand reactants to a reaction's templates in order. Neither is meant to answer as the other does.


CDK
---

### Exhaustive fragments

`ExhaustiveFragmenter` is in the bundle and runs: ibuprofen gives eight fragments. `MurckoFragmenter` is now used for `CDK_MurckoScaffold`, but only its framework. The same object also offers ring systems, which would be one more function.

### Isotope patterns

`IsotopePatternGenerator` gives C13H18O2 two peaks above 1%, the first at m/z 206.130679816. Natural company for the above, and the same audience.

### Descriptors deliberately not offered

Two of CDK's 52 molecular descriptor classes are still unexposed, and both were tried before being left out.

**`AminoAcidCount`** does not count residues. It counts overlapping substructure matches, and every residue's backbone contains glycine's:

```
glycine        NCC(=O)O                   nG=1              total 1
alanine        CC(N)C(=O)O                nA=1 nG=1         total 2
phenylalanine  N[C@@H](Cc1ccccc1)C(=O)O   nA=1 nF=2 nG=1    total 4
Phe-Ala                                   nA=2 nF=2 nG=2    total 6
```

One phenylalanine is reported as four residues and a dipeptide as six. Offered under a name anyone would read as a residue count, that is a wrong answer that looks like a right one. There is no honest framing of these numbers that anybody would want, so there is nothing to expose.

**`IPMolecularLearning`** is deprecated in CDK itself, returns 0 rather than nothing for molecules its model does not cover, and is some way off where it does answer:

| | CDK | Experimental |
|---|---|---|
| butane, methane, cyclohexane | 0.0 | 10.5, 12.6, 9.9 |
| water | 9.52 | 12.62 |
| ammonia | 11.37 | 10.07 |
| ethene | 9.54 | 10.51 |
| benzene | 8.88 | 9.24 |
| toluene | 8.62 | 8.83 |

The aromatics are respectable; water is out by three electronvolts and ammonia is wrong in the wrong direction. A zero that means "no model for this" would have to be turned into #N/A, and what is left is a deprecated class whose numbers should not be relied on. Exposing it would mostly serve to make the function count larger.

### Smaller things

- **Tautomers** — `InChITautomerGenerator`.
- **Aromaticity models** — CDK has several (Daylight, CDK Hückel, atom types) and they disagree. A function that reports the perception under a named model would explain results that otherwise look wrong.
- **Ring analysis** — `AllRingsFinder`, ring sizes and counts beyond `SmallRing`.
- **Signature fingerprints** — `SignatureFingerprinter`, which no other function here covers.
- **More similarity measures** — CDK has only `CDK_Tanimoto` against RDKit's thirteen.


RDKit
-----

The bulk of these came from registering RDKit's own descriptor list wholesale. That list, `Descriptors._descList`, holds only the two-dimensional descriptors, so the sweep walked straight past the ones in `rdMolDescriptors` that read a geometry. Those have since been added by hand — WHIM, GETAWAY, MORSE, RDF, the 3D autocorrelation, and eleven single-valued shape descriptors — along with `AUTOCORR2D`, which needs no coordinates and had been missed for the same reason.

What remains missing is not descriptors but everything that is not one. All of the modules below are present in the bundled RDKit and were run.

### Maximum common substructure

`rdFMCS.FindMCS` between ibuprofen and aspirin returns a 9-atom, 8-bond common fragment as SMARTS. There is no MCS in either add-in. Note that it takes two molecules rather than one, so it does not fit the shape every function here has; worth deciding whether it takes two cells or a range.

`rdRascalMCES` is also present and is much faster on large pairs.

### Fragmentation

`BRICS` gives ibuprofen 3 fragments, `Recap` 2 leaves. Retrosynthetic fragmentation for building a fragment library.

### Stereochemistry

- `EnumerateStereoisomers` — `CC(F)C(Cl)Br` gives 4. Useful when a supplier's structure leaves centres unspecified. (Note: the old import path is deprecated in this version; use `rdEnumerateStereoisomers`.)
- `rdCIPLabeler` — proper CIP labels, R/S per centre. Alanine gives S. `RDKit_NumAtomStereoCenters` exists but nothing says which configuration.

### Three dimensions, properly

The descriptors that read a geometry are now there, and `RDKit_MMFFOptimize` and `RDKit_UFFOptimize` will settle one. What is still missing is everything that compares two geometries, or looks at more than one:

- `rdMolAlign` — align two molecules, RMSD between them.
- `rdShapeHelpers` — shape Tanimoto and protrude distance.
- Multiple conformers from one molecule. There is still only ever one, so nothing here can tell a likely shape from an unlikely one, and the descriptors above describe whichever conformer the seed happened to give.

### Smaller things

- **`rdRGroupDecomposition`** — R-group tables from a series and a core. A natural fit for a spreadsheet, and awkward to express as one cell.
- **`rdDetermineBonds`** — bonds and orders from XYZ coordinates alone.
- **`rdAbbreviations`** — condense common groups for display.
- **`rdTautomerQuery`** — substructure search that ignores tautomer differences.
- **`rdMHFPFingerprint`** and the rest of `rdFingerprintGenerator`.
- **`Pharm2D`** — pharmacophore fingerprints.
- **`rdDeprotect`** — strip protecting groups.
- **`rdMolEnumerator`** — enumerate Markush and link nodes.


Names
-----

### OPSIN

Four functions, which is all OPSIN really offers. Nothing missing.

### openclatura

One function, `Openclatura_IUPACName`. The bundled openclatura, 0.4.6, is a beta version, so a newer one is the first thing to look for.

- **Saying whether a name was checked** — `name_mol` takes `verify_self` and then reports whether the name passed its own check: yes for `CC/C=C/C` and for acetanilide, no for `CN=NC=NN`. No is not the same as wrong. A function that reports it would save the detour through CDK-Excel and OPSIN. First run it over the structures known to get a wrong name, listed by kind in [RDKit-Functions.md](RDKit-Functions.md#names-openclatura): if it passes those, it is not worth having.
- **Isotope labels and radicals** — openclatura leaves both out without a word: `[2H]C` and `[CH3]` are both "methane" to it. The worker turns them away for that reason, and can stop doing so once openclatura names them.
- **What it cannot name** — ferrocene, cisplatin, phenylmagnesium bromide, hexafluorophosphate and anything with a `*` atom give `#VALUE!`. That is for openclatura to solve, not for the add-in.
- **More ways to spell a name** — besides the style there are settings for the thiol prefix, where locants go, the names of heterocycles and the brackets. Only the style is offered.


RDKit-Web
---------

### What RDKit.js can do and the add-in does not offer

All of these were run in the bundled RDKit.js.

- **Reading InChI** — `get_mol` does not read one, and there is no other way in. `get_inchikey_for_inchi` does turn an InChI into its InChIKey, which would be a small function of its own.
- **CIP labels** — `get_stereo_tags` gives S for L-alanine and E for `F/C=C/Cl`. RDKit-Excel does not say this either.
- **Maximum common substructure** — `get_mcs_as_smarts`, for ibuprofen and aspirin. The same question as for RDKit-Excel: two cells or a range.
- **R-group tables** — `get_rgd` splits toluene and chlorobenzene into a core and an R1. Its answer is a table, which a formula of a web add-in could spill over cells.
- **Drawings that line up** — `generate_aligned_coords` lays a molecule over a template. `STRUCTURE` could take one, so that a column of a series all faces the same way.
- **Abbreviated groups** — `condense_abbreviations` writes CO2H and CF3 as such in a drawing.
- **Fragments and other forms** — `get_mmpa_frags`, `get_kekule_form`, `get_v3Kmolblock`.

### What RDKit.js cannot do

It has no functions for standardizing, 3D coordinates, partial charges, scaffolds or structural alerts, and its descriptors are the ones already offered. These need a build of RDKit.js of our own, which would give up loading the official package. Names in either direction are not in it at all.

### The add-in itself

- **A time limit** — a desktop function is stopped after 10 seconds. Here nothing stops one, and since there is a single worker, a slow molecule holds up every other formula.
- **Working offline** — nothing keeps the files for later, so Excel started without a connection should be expected to have no RDKIT functions. See [RDKit-Web/Architecture.md](RDKit-Web/Architecture.md#without-a-connection).
- **Leaving the preview API** — a picture as a cell value, `LocalImage`, is a preview feature, and the page has to load the beta `office.js` for it. Microsoft can change either. Move to the released one when `LocalImage` is in it.
- **An SD file, and the ribbon's other work** — the task pane has only two buttons for finding faults.


Not about any toolkit
---------------------

### Building and releasing

- **The tests of the desktop add-ins** run only by hand. GitHub Actions runs those of the web add-in.
- **Signing** — neither the installers nor `install.cmd` are signed, so Windows may warn.

### Upgrades

- The bundled JDK is Temurin 21. A later LTS exists.
- Pillow 13.0.0, bundled with RDKit-Excel, has a medium-severity finding in `ImageMath`, and no fixed version yet. The worker does not use `ImageMath`. Raise the version when there is one: https://github.com/k-ujihara/ChemExcel/security/dependabot/4
