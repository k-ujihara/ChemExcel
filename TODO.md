What is not implemented yet
===========================

Both toolkits can do a good deal more than the add-ins expose. This is what was
found when CDK 2.14.1 and RDKit 2026.09.3 — the versions the installers bundle —
were gone through, and what each item would cost.

Everything here was checked against the bundled toolkit, not against its
documentation: where a line says something works, it was run. Nothing here is
promised, and the order inside each section is roughly the order worth doing them
in.

As it stands: **CDK-Excel offers 104 functions** plus four from OPSIN, and
**RDKit-Excel offers 307** plus one from openclatura.


Where the two add-ins differ
----------------------------

These are the gaps worth closing first, because a person who uses both will trip
over them. The rest of this file is about each toolkit on its own.

| | CDK-Excel | RDKit-Excel |
|---|---|---|
| Substructure search | yes | yes |
| 3D coordinates | `CDK_Generate3D` | `RDKit_EmbedMolecule` |
| Standardizing | 8 functions | 14 functions |
| Scaffolds | Murcko, generic | Murcko, generic |
| Reactions | `CDK_ApplySmirks`, `CDK_SmirksProducts` | `RDKit_RunReactionSmiles` |
| Similarity measures | Tanimoto only | 12 measures |
| Mass → formula | 3 functions | 3 functions |
| Partial charges | 4 functions | 4 functions |
| Force fields | **none** | MMFF94, MMFF94s, UFF |
| Conformers | one | one |

**Standardizing with CDK** is now eight functions, built from parts because CDK
has no equivalent of `rdMolStandardize`. Two of RDKit's have no counterpart and
will not get one: nothing in CDK rewrites an unusually drawn functional group, so
`Normalize` and `Cleanup` cannot be written honestly. CDK's tautomer generator
works through InChI, which refuses a mixture and wrecks a charged molecule, so
`CDK_CanonicalTautomer` turns both away rather than answer.

**Reactions** are not the same question in the two. `CDK_ApplySmirks` applies a SMIRKS
to one molecule, everywhere it matches, and `CDK_SmirksProducts` one place at a time;
`RDKit_RunReactionSmiles` hands reactants to a reaction's templates in order. Neither is meant to answer as the other does.


CDK
---

### Exhaustive fragments

`ExhaustiveFragmenter` is in the bundle and runs: ibuprofen gives eight fragments.
`MurckoFragmenter` is now used for `CDK_MurckoScaffold`, but only its framework.
The same object also offers ring systems, which would be one more function.

### Isotope patterns

`IsotopePatternGenerator` gives C13H18O2 two peaks above 1%, the first at m/z
206.130679816. Natural company for the above, and the same audience.

### Descriptors deliberately not offered

Two of CDK's 52 molecular descriptor classes are still unexposed, and both were
tried before being left out.

**`AminoAcidCount`** does not count residues. It counts overlapping substructure
matches, and every residue's backbone contains glycine's:

```
glycine        NCC(=O)O                   nG=1              total 1
alanine        CC(N)C(=O)O                nA=1 nG=1         total 2
phenylalanine  N[C@@H](Cc1ccccc1)C(=O)O   nA=1 nF=2 nG=1    total 4
Phe-Ala                                   nA=2 nF=2 nG=2    total 6
```

One phenylalanine is reported as four residues and a dipeptide as six. Offered
under a name anyone would read as a residue count, that is a wrong answer that
looks like a right one. There is no honest framing of these numbers that anybody
would want, so there is nothing to expose.

**`IPMolecularLearning`** is deprecated in CDK itself, returns 0 rather than
nothing for molecules its model does not cover, and is some way off where it does
answer:

| | CDK | Experimental |
|---|---|---|
| butane, methane, cyclohexane | 0.0 | 10.5, 12.6, 9.9 |
| water | 9.52 | 12.62 |
| ammonia | 11.37 | 10.07 |
| ethene | 9.54 | 10.51 |
| benzene | 8.88 | 9.24 |
| toluene | 8.62 | 8.83 |

The aromatics are respectable; water is out by three electronvolts and ammonia is
wrong in the wrong direction. A zero that means "no model for this" would have to
be turned into #N/A, and what is left is a deprecated class whose numbers should
not be relied on. Exposing it would mostly serve to make the function count
larger.

### Smaller things

- **Tautomers** — `InChITautomerGenerator`.
- **Aromaticity models** — CDK has several (Daylight, CDK Hückel, atom types) and
  they disagree. A function that reports the perception under a named model would
  explain results that otherwise look wrong.
- **Ring analysis** — `AllRingsFinder`, ring sizes and counts beyond `SmallRing`.
- **Signature fingerprints** — `SignatureFingerprinter`, which no other function
  here covers.
- **More similarity measures** — CDK has only `CDK_Tanimoto` against RDKit's
  twelve.


RDKit
-----

The bulk of these came from registering RDKit's own descriptor list wholesale.
That list, `Descriptors._descList`, holds only the two-dimensional descriptors,
so the sweep walked straight past the ones in `rdMolDescriptors` that read a
geometry. Those have since been added by hand — WHIM, GETAWAY, MORSE, RDF, the
3D autocorrelation, and eleven single-valued shape descriptors — along with
`AUTOCORR2D`, which needs no coordinates and had been missed for the same
reason.

What remains missing is not descriptors but everything that is not one. All of
the modules below are present in the bundled RDKit and were run.

### Maximum common substructure

`rdFMCS.FindMCS` between ibuprofen and aspirin returns a 9-atom, 8-bond common
fragment as SMARTS. There is no MCS in either add-in. Note that it takes two
molecules rather than one, so it does not fit the shape every function here has;
worth deciding whether it takes two cells or a range.

`rdRascalMCES` is also present and is much faster on large pairs.

### Fragmentation

`BRICS` gives ibuprofen 3 fragments, `Recap` 2 leaves. Retrosynthetic
fragmentation for building a fragment library.

### Stereochemistry

- `EnumerateStereoisomers` — `CC(F)C(Cl)Br` gives 4. Useful when a supplier's
  structure leaves centres unspecified. (Note: the old import path is deprecated
  in this version; use `rdEnumerateStereoisomers`.)
- `rdCIPLabeler` — proper CIP labels, R/S per centre. Alanine gives S.
  `RDKit_NumAtomStereoCenters` exists but nothing says which configuration.

### Three dimensions, properly

The descriptors that read a geometry are now there, and `RDKit_MMFFOptimize` and
`RDKit_UFFOptimize` will settle one. What is still missing is everything that
compares two geometries, or looks at more than one:

- `rdMolAlign` — align two molecules, RMSD between them.
- `rdShapeHelpers` — shape Tanimoto and protrude distance.
- Multiple conformers from one molecule. There is still only ever one, so nothing
  here can tell a likely shape from an unlikely one, and the descriptors above
  describe whichever conformer the seed happened to give.

### Smaller things

- **`rdRGroupDecomposition`** — R-group tables from a series and a core. A natural
  fit for a spreadsheet, and awkward to express as one cell.
- **`rdDetermineBonds`** — bonds and orders from XYZ coordinates alone.
- **`rdAbbreviations`** — condense common groups for display.
- **`rdTautomerQuery`** — substructure search that ignores tautomer differences.
- **`rdMHFPFingerprint`** and the rest of `rdFingerprintGenerator`.
- **`Pharm2D`** — pharmacophore fingerprints.
- **`rdDeprotect`** — strip protecting groups.
- **`rdMolEnumerator`** — enumerate Markush and link nodes.


Not about either toolkit
------------------------

### OPSIN

Four functions, which is all OPSIN really offers. Nothing missing.

### Upgrades

- The bundled JDK is Temurin 21. A later LTS exists.
- GitHub reports one high-severity Dependabot finding on `develop`, which has not
  been looked at:
  https://github.com/k-ujihara/ChemExcel/security/dependabot/3
