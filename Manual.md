Using CDK-Excel and RDKit-Excel
===============================

English | [日本語](Manual.ja.md)

How to install the two desktop add-ins and what to do with them. Every function is
listed in [CDK-Functions.md](CDK-Functions.md) and
[RDKit-Functions.md](RDKit-Functions.md). The web add-in has
[a page of its own](RDKit-Web/README.md).

- [Installing](#installing)
- [Getting started](#getting-started)
- [When something is wrong](#when-something-is-wrong)
- [Putting molecules into one form](#putting-molecules-into-one-form)
- [Substructures](#substructures)
- [Partial charges](#partial-charges)
- [Where the weight sits](#where-the-weight-sits)
- [What a measured mass could be](#what-a-measured-mass-could-be)
- [The core a series is built on](#the-core-a-series-is-built-on)
- [Compounds not worth following up](#compounds-not-worth-following-up)
- [Three dimensions](#three-dimensions)
- [Reactions](#reactions)
- [Drawing structures](#drawing-structures)
- [From a macro](#from-a-macro)
- [Reading an SD file](#reading-an-sd-file)

## Installing

Run the installer of CDK-Excel or RDKit-Excel, or both, and start Excel. The version is in
the name of the file, such as `CDK-Excel-1.0.1.msi`, and in the title of the installer's
window. Installing is for
the whole machine, so it needs an administrator. Both installers are on the
[releases page](https://github.com/k-ujihara/ChemExcel/releases/latest);
[Building.md](Building.md) says how to build them yourself.

They need 64-bit Windows, Excel in its 64-bit or its 32-bit version, and the
[Microsoft Visual Studio 2010 Tools for Office Runtime](https://learn.microsoft.com/en-us/visualstudio/vsto/visual-studio-tools-for-office-runtime-installation-scenarios).
The installer checks for 64-bit Windows and the Office runtime, and stops with a message rather than installing
something that could not work; the Office runtime has to be installed from Microsoft
first, and then the installer run again. The same installer serves both versions of
Excel.

To turn one off without uninstalling it, go to **File** → **Options** → **Add-ins** →
**Manage: COM Add-ins** → **Go…** and clear its box. To remove it, use **Installed
apps** in Windows Settings; the worksheet functions and the toolkit go with it.

## Getting started

Type a formula beginning with `CDK_`, `OPSIN_`, `RDKit_` or `Openclatura_` into a cell:

| Formula | Output | |
| ---- | ---- | ---- |
| `=CDK_XLogP("c1ccccc1C")` | 2.459 | XLogP of toluene |
| `=CDK_ECFP4("c1ccccc1C")` | 0000…0000 | ECFP4 of toluene |
| `=CDK_InChI("c1ccccc1C")` | `InChI=1S/C7H8/c1-7-5-3-2-4-6-7/h2-6H,1H3` | InChI of toluene |
| `=CDK_Tanimoto(CDK_ECFP4("c1ccccc1"), CDK_ECFP4("c1(Cl)ccc(C)cc1"))` | 0.067 | How alike benzene and 4-chlorotoluene are |
| `=OPSIN_ParseToSmiles("toluene")` | `CC1=CC=CC=C1` | A name turned into a structure |
| `=OPSIN_ParseToInChIKey("benzene")` | UHOVQNZJYSORNB-UHFFFAOYSA-N | InChIKey of benzene |
| `=RDKit_MACCSKeysFingerprint("c1ccccc1C")` | 0000…1010 | MACCS fingerprint of toluene |
| `=RDKit_Smiles("c1c(C)cccc1")` | `Cc1ccccc1` | Canonical SMILES of toluene |
| `=RDKit_Smiles("c1ccccc1", , TRUE)` | `C1=CC=CC=C1` | Kekulé SMILES of benzene |
| `=RDKit_MolBlock("c1ccccc1C")` | `RDKit … M  END` | MOL block of toluene |
| `=Openclatura_IUPACName("CC(=O)Nc1ccccc1")` | `N-phenylacetamide` | A structure turned into its IUPAC name |

Wherever a formula takes a molecule it accepts SMILES, InChI, CML or a MOL block, so
the output of one formula can be the input of another. CDK-Excel and RDKit-Excel read
each other's output too.

`Openclatura_IUPACName`, in RDKit-Excel, is now and then wrong: check a name before
relying on it. [RDKit-Functions.md](RDKit-Functions.md#names-openclatura) says how, and
what it cannot name.

A formula given something that is not a molecule gives `#VALUE!`. One that cannot be
answered for this molecule — a shape descriptor asked for a structure with no
coordinates, say — gives `#N/A`.

A cell holds 32,767 characters, and Excel would cut a longer answer short without saying
so. The cell shows a warning in its place, such as
`#TOO LONG: 40,123 characters; a cell holds 32,767`. A function of the add-in given that
cell answers with the same warning, so the reason follows through to the last cell. The
warning is text and not one of Excel's errors, so `ISERROR` does not find it, and
`AVERAGE` and `SUM` over a range leave it out; `=LEFT(A1,9)="#TOO LONG"` finds it.

A descriptor with several values answers with a JSON array in the one cell:

```
=CDK_KappaShapeIndices("c1ccccc1C")  →  [5.14285714285714,2.34375,1.5]
=CDK_WienerNumbers("c1ccccc1C")      →  [42,5]
```

To spread the values over the cells beside it, hand it to `CDK_Spill` or
`RDKit_Spill`:

```
=CDK_Spill(CDK_WienerNumbers("c1ccccc1C"))     →  42  5          two cells
=CDK_Spill(CDK_WHIM(B2), TRUE)                 →  a column, not a row
```

The second argument turns a plain list on its side, which is what 114 WHIM values
want: a row that wide is not something anyone can read.

A list of lists becomes a table, one inner list to a row. A range has to be a
rectangle, so the short rows are filled out with blanks — blanks and not zeros, which
would be counted and averaged along with the real numbers:

```
=CDK_Spill("[[1,2],[3,4,5,6]]")      1 | 2 |   |
                                     3 | 4 | 5 | 6
```

Spilling needs Excel 365. On an older Excel, or to pick one value out of the array,
split the text instead:

```
=INDEX(TEXTSPLIT(SUBSTITUTE(SUBSTITUTE(A1,"[",""),"]",""),","),1,2)
```

A value the toolkit could not work out is `null` in the array, and `CDK_BCUTWithIndex`
asks for one BCUT value directly rather than making you cut it out of the list.

Every function can also be called by name, which is what to use when the name itself
comes from a cell: `=CDK("XLogP", "c1ccccc1C")` and `=CDK_XLogP("c1ccccc1C")` are the
same question, and `=RDKit(A1, B1)` asks whichever one A1 holds.

## When something is wrong

`=CDK_Diagnostics()` and `=RDKit_Diagnostics()` report how many functions are loaded,
which version of the toolkit is answering, and what went wrong if anything has.
**Status** on the ribbon says the same, and names the file each add-in keeps a record
in: `%LOCALAPPDATA%\CDK-Excel\log.txt` or `%LOCALAPPDATA%\RDKit-Excel\log.txt`. At 1 MB
it is renamed `log.old.txt`, replacing the one before, and a new one is started. The
preferences sit beside them, in `%APPDATA%\CDK-Excel\settings.json` and its RDKit
counterpart; deleting one returns that add-in to its defaults.

A function that has not answered after 10 seconds is stopped, and its cell says so:
`#ERROR: RDKit_EmbedMolecule was stopped after 10 seconds.` The other cells are calculated
as usual. To allow more or less time, press **Preferences** on the ribbon and change
**Seconds allowed per function**; 0 means no limit. It takes effect at once, and the
add-in offers to calculate the cells of the sheet that ran out of time again. CDK-Excel and
RDKit-Excel each have their own limit. Until the limit is changed or Excel is closed, the
answer is remembered, so recalculating the sheet neither waits nor tries again.

## Putting molecules into one form

Two cells can hold the same substance drawn unalike — as a salt or as its acid,
charged or neutral, one tautomer or another — and a lookup that joins two lists on
structure will miss every such pair. These put a molecule into one agreed form first:

| Formula | Output |
| ---- | ---- |
| `=RDKit_LargestFragment("[Na+].CC(=O)[O-]")` | `CC(=O)[O-]` |
| `=RDKit_Uncharge("CC[NH3+]")` | `CCN` |
| `=RDKit_ChargeParent("[Na+].CC(=O)[O-]")` | `CC(=O)O` |
| `=RDKit_CanonicalTautomer("CC(=O)CC(=O)C")` | `CC(=O)CC(C)=O` |
| `=RDKit_IsotopeParent("[13CH4]")` | `C` |
| `=RDKit_StereoParent("C[C@H](F)Cl")` | `CC(F)Cl` |
| `=RDKit_SuperParent("[Na+].CC(=O)[O-]")` | `CC(=O)O` |

`RDKit_Cleanup`, `RDKit_Normalize`, `RDKit_Reionize`, `RDKit_DisconnectMetals`,
`RDKit_FragmentParent` and `RDKit_TautomerParent` are there too. **SuperParent** is
all of them at once, and is usually the one to join on. Each answers in the notation
it was asked in, so a column of SMILES stays a column of SMILES.

CDK offers eight of the same: `CDK_LargestFragment`, `CDK_Uncharge`,
`CDK_IsotopeParent`, `CDK_StereoParent`, `CDK_CanonicalTautomer`,
`CDK_ChargeParent`, `CDK_TautomerParent` and `CDK_SuperParent`. They answer in the
notation they were asked in as well.

Two of RDKit's have no CDK counterpart, and it is not an oversight: nothing in CDK
rewrites a functional group drawn in an unusual way, so there is no `CDK_Normalize`
and no `CDK_Cleanup`. CDK's tautomer generator also works through InChI, which will
not take a mixture and which makes nonsense of a charged molecule, so
`CDK_CanonicalTautomer` refuses both outright rather than answer — the message names
the function to use instead, usually `CDK_SuperParent`, which neutralizes first.

Where the two toolkits both answer they mostly agree, `CDK_Uncharge` deliberately so:
acetate on its own becomes acetic acid, and sodium acetate stays as it is, because the
sodium has no hydrogen to lose and neutralizing only the acetate would leave a charge
with nothing to balance it. The canonical tautomer is the one to expect disagreement
on, since each toolkit picks its own.

## Substructures

- `=RDKit_HasSubstructMatch("CC(C)CCCC(C)C1CCC2C1(CCC3C2CC=C4C3(CCC(C4)O)C)C", "C1CCCCC1")` → TRUE
- `=RDKit_HasSubstructMatch("CC(C)CCCC(C)C1CCC2C1(CCC3C2CC=C4C3(CCC(C4)O)C)C", "c1ccccc1")` → FALSE

CDK answers the same two questions, and reads SMARTS its own way, so where the two
toolkits disagree you can ask both:

- `=CDK_HasSubstructMatch("CC(C)Cc1ccc(cc1)C(C)C(=O)O", "c1ccccc1")` → TRUE
- `=CDK_CountSubstructMatches("CC(C)Cc1ccc(cc1)C(C)C(=O)O", "[CH3]")` → 3

Symmetry is counted once unless you say otherwise. Benzene's ring maps onto itself
twelve times, once for every rotation and reflection:

- `=CDK_CountSubstructMatches("c1ccccc1", "c1ccccc1")` → 1
- `=CDK_CountSubstructMatches("c1ccccc1", "c1ccccc1", FALSE)` → 12

## Partial charges

Gasteiger-Marsili charges, reduced to the four numbers a column usually wants:

```
=CDK_MaxPartialCharge("CC(=O)O")      →   0.25572     the carbonyl carbon
=CDK_MinPartialCharge("CC(=O)O")      →  -0.33174     the carbonyl oxygen
=CDK_MaxAbsPartialCharge("CC(=O)O")   →   0.33174     ignoring sign
=CDK_MinAbsPartialCharge("CC(=O)O")   →   0.02158
```

RDKit-Excel has the same four names. **The numbers are not comparable between
them.** CDK charges the hydrogens and RDKit does not, and the two
implementations differ besides:

| acetic acid | CDK | RDKit |
|---|---|---|
| `MaxPartialCharge` | +0.25572 | +0.29968 |
| `MinPartialCharge` | -0.33174 | -0.48143 |

Each is consistent with itself, so either works for ranking a set; do not put
the two columns side by side.

The hydrogens have to be made explicit on the CDK side, because charge flows
along bonds and a hydrogen that is only a count on its neighbour has nowhere to
flow to. Left implicit, benzene comes out as six carbons of exactly zero.

The method covers the organic elements. A sodium salt is refused by name rather
than given a zero that reads as a measurement.

## Where the weight sits

`CDK_WeightOfElement` splits the molecular weight among the elements:

```
=CDK_WeightOfElement(A1, "C")   →  156.13962      ibuprofen, C13H18O2
=CDK_WeightOfElement(A1, "H")   →   18.14292
=CDK_WeightOfElement(A1, "O")   →   31.99880
=CDK_WeightOfElement(A1, "N")   →    0           simply absent
```

The parts add up to `CDK_MolecularWeight` exactly, which is worth saying because
the obvious shortcut — a literal 1.008 for hydrogen — does not: over eighteen
hydrogens it drifts far enough to show.

## What a measured mass could be

A mass spectrum gives a number. These give back the compositions that number
could have come from, closest first.

```
=CDK_FormulaFromMass(206.1307, "5ppm")            →  C13H18O2
=CDK_FormulasFromMass(206.1307, "0.005")          →  ["C13H18O2","C6H18N6S", …]
=CDK_FormulasFromMass(206.1307, 0.01, "C20H30O5") →  ["C13H18O2"]
=CDK_MassOfFormula("C13H18O2")                    →  206.1307
```

The tolerance is in daltons, or written the way an instrument's accuracy is
quoted: `"5ppm"`. It defaults to 0.005.

The third argument says which elements may appear, with an optional count each.
`"CHNOPS"` is the default and lets each element go as high as the mass allows;
`"C20H30O5"` caps them, which is what turns a list into an answer. Narrowing the
elements does more to shorten the list than tightening the tolerance.

The list is JSON, so `CDK_Spill` spreads it over the cells beside it:

```
=CDK_Spill(CDK_FormulasFromMass(206.1307, "0.005"), TRUE)   →  nine rows
```

Both add-ins give the same answers in the same order. CDK has a generator of its
own and RDKit does not, so the RDKit side does the enumeration itself — but the
masses and valences it works from come out of RDKit's periodic table, not a table
copied into the add-in.

### Why the list is shorter than the arithmetic

A search that only counts atoms offers `C5H145` beside `C13H18O2`: both weigh
206.13. Five carbons cannot hold 145 hydrogens, so every candidate is checked
against the bonds its atoms can make — the ring and double bond equivalents —
before it is passed on. Below zero there are more hydrogens than the rest of the
molecule can hold; a half number means an unpaired electron. Neither is something
you could have had in a vial. At ±0.005 over CHNOPS this takes 60 candidates down
to 9.

One consequence worth expecting: a single bromine atom at 78.9183 gets no answer,
because a lone atom with one unpaired electron is a radical rather than a
compound. HBr at 79.9262 is found.

## The core a series is built on

A Murcko scaffold is a molecule with everything hanging off the outside taken away:
the rings, and the chains that join them. A column of scaffolds groups a series.

```
=CDK_MurckoScaffold("CC(C)Cc1ccc(cc1)C(C)C(=O)O")   →  C1=CC=CC=C1
=CDK_MurckoScaffold("CC(=O)Nc1ccc(O)cc1")           →  C1=CC=CC=C1    the same core
=RDKit_MurckoScaffold("CC(C)Cc1ccc(cc1)C(C)C(=O)O") →  c1ccccc1
```

`CDK_GenericScaffold` and `RDKit_GenericScaffold` go one step coarser: every atom
becomes a carbon and every bond single, so what is left is the shape alone. A
pyridine and a benzene come out as the same string, which is sometimes the grouping
that shows the pattern.

A molecule with no ring has no scaffold, and the answer is `#N/A` rather than a
blank — an absence, not a failure.

Two differences between the toolkits are worth knowing before you pick one:

- RDKit writes aromatic rings as `c1ccccc1` and keeps stereochemistry; CDK writes
  the Kekulé form `C1=CC=CC=C1` and drops it. Both are consistent with themselves,
  so either works as a grouping key — but do not compare the two columns directly.
- CDK's framework drops double bonds that point out of a ring. For most molecules
  this changes nothing, but where the ring system needed them the result has atoms
  with unfilled valences, written in brackets: caffeine gives
  `[N]1C=NC2=C1[CH][N][CH][N]2`. It is still a usable key, but it is not a structure
  you can draw. RDKit keeps them and gives `O=c1[nH]c(=O)c2[nH]cnc2[nH]1`.

The generic scaffolds agree between the toolkits more often, since flattening
removes what they disagree about.

## Compounds not worth following up

Published lists of substructures that make a hit a poor thing to chase: dyes and
redox cyclers that light up any assay they are in, groups that react with the protein
rather than bind it, things nobody wants in a screening deck.

```
=RDKit_HasStructuralAlert("O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1")           →  TRUE
=RDKit_StructuralAlerts("O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1")             →  ["catechol_A(92)"]
=RDKit_StructuralAlerts("O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1", "BRENK")    →  ["catechol","Michael_acceptor_1"]
=RDKit_HasStructuralAlert("CC(C)Cc1ccc(cc1)C(C)C(=O)O")               →  FALSE
=RDKit_CountStructuralAlerts("O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1", "ALL") →  11
```

PAINS is the default. The other sets are `PAINS_A`, `PAINS_B`, `PAINS_C`, `BRENK`,
`NIH`, `ZINC`, `CHEMBL`, the nine `CHEMBL_` sets, and `ALL`, which is every one of
them at once. Case does not matter, and a name that is not a set gives `#VALUE!` with
the list of names that are.

A match is a reason to look harder, not a verdict: plenty of compounds on the market
match one of these, and the sets disagree with each other, as the catechol above
shows. That is why `RDKit_StructuralAlerts` gives the names rather than a yes or no --
"catechol" is a different conversation from "alkyl halide".

## Three dimensions

Five of CDK's descriptors need coordinates, and a SMILES has none, so they give `#N/A`
until something builds them. `CDK_Generate3D` does, and returns a MOL block to pass on:

```
=CDK_WHIM("CC(C)Cc1ccc(cc1)C(C)C(=O)O")                   →  #N/A
=CDK_WHIM(CDK_Generate3D("CC(C)Cc1ccc(cc1)C(C)C(=O)O"))   →  [1.02411248488565,1.59591930821695,…]
```

The others are `CDK_CPSA`, `CDK_GravitationalIndex`, `CDK_MomentOfInertia` and
`CDK_LengthOverBreadth`. Building the coordinates takes a few tenths of a second for a
molecule of ordinary size, which is why it is a function of its own rather than
something the descriptors do unasked. For a whole column, put the MOL block in a cell
of its own and point the descriptors at that cell, so it is built once.

RDKit works the same way, with `RDKit_EmbedMolecule` in place of `CDK_Generate3D`:

```
=RDKit_EmbedMolecule("CC(C)Cc1ccc(cc1)C(C)C(=O)O")   the MOL block, in B1
=RDKit_MMFFOptimize(B1)         →  a settled geometry, in B2
=RDKit_WHIM(B2)                 →  [9.691,1.563,1.421,…]     114 values
=RDKit_WHIM(B2, 2)              →  1.563                     just the second
=RDKit_RadiusOfGyration(B2)     →  3.19
```

What distance geometry produces is a starting point, so settle it before measuring
anything off it. `RDKit_MMFFOptimize` uses MMFF and `RDKit_UFFOptimize` uses UFF;
MMFF is the better field for organic molecules and UFF covers more of the periodic
table, so a molecule MMFF refuses is usually one to hand to UFF. Both take an
optional step count and say so rather than returning a geometry that is still moving.
`RDKit_EmbedMolecule` can also settle its own result, with `TRUE` as its third
argument, which saves a cell.

A large molecule often fails at first, and `RDKit_EmbedMolecule` then tries again from
random coordinates, which takes about twice as long: some seconds for a few hundred atoms,
and far longer beyond that. That can be more than the ten seconds a function is given,
which [can be changed](#when-something-is-wrong). If the second try fails too, the cell says
`#ERROR: No 3D coordinates could be generated for this molecule.`, and a function given
that cell answers with the same text. Like `#TOO LONG`, it is text that `ISERROR` does not
find; `=LEFT(A1,7)="#ERROR:"` does.

Either MMFF variant can be asked for, as the third argument:

```
=RDKit_MMFFOptimize(B1)                   →  MMFF94, the default
=RDKit_MMFFOptimize(B1, 500, "MMFF94s")   →  MMFF94s
=RDKit_EmbedMolecule(A1, , TRUE, "MMFF94s")  settling it in one cell
```

MMFF94s is the "static" variant: its parameters hold a delocalized trigonal
nitrogen flat, where plain MMFF94 lets it pyramidalize. For a molecule with no such
nitrogen the two agree exactly; for an amide or an aniline the atoms end up two to
five tenths of an angstrom apart, which anything measuring the geometry will notice.

| | MMFF94 against MMFF94s |
|---|---|
| ibuprofen | identical |
| acetanilide | 0.42 Å apart |
| aniline | 0.35 Å apart |
| N,N-dimethylaniline | 0.33 Å apart |

MMFF94 stays the default, so a sheet built before this argument existed keeps the
numbers it had.

RDKit answers with far more numbers than CDK does — `RDKit_GETAWAY` alone is 273 — so
those five take an optional index, counted from 1, rather than making you cut one
value out of the array. The single-valued ones are `RDKit_PMI1` to `RDKit_PMI3`,
`RDKit_NPR1`, `RDKit_NPR2`, `RDKit_RadiusOfGyration`, `RDKit_Asphericity`,
`RDKit_Eccentricity`, `RDKit_SpherocityIndex`, `RDKit_InertialShapeFactor` and
`RDKit_PBF`.

## Reactions

- `=RDKit_RunReactionSmiles("[C:1]>>[C:1]C", "Cc1ccccc1")` → `CCc1ccccc1`
- `=RDKit_RunReactionSmiles("[c:1][Cl:2].[C:3]B>>[c:1][C:3]", "c1ccccc1Cl.BCCCC")` → `CCCCc1ccccc1`

CDK applies a SMIRKS to a molecule. It changes every place that matches, all in one
product:

- `=CDK_ApplySmirks("BrCCBr", "[Br:1]>>[Cl:1]")` → `ClCCCl`
- `=CDK_ApplySmirks("Cc1ccccc1", "[C;H3:1]>>[C;H2:1]C")` → `C(C1=CC=CC=C1)C`
- `=CDK_ApplySmirks("CC", "[Br:1]>>[Cl:1]")` → #N/A

`CDK_SmirksProducts` changes one place at a time instead, and lists a product for each.
The list is JSON, so `CDK_Spill` spreads it over the cells beside it:

- `=CDK_SmirksProducts("BrCC(C)Br", "[Br:1]>>[Cl:1]")` → `["ClCC(C)Br","BrCC(C)Cl"]`

Places that are equivalent by symmetry each give their own product, so the same
structure can be listed twice.

Hydrogens stay as the SMIRKS leaves them, so write the new count on an atom that gains
or loses a bond. `[C:1]>>[C:1]C` on toluene leaves three hydrogens on a carbon that now
has two neighbours, `[CH3](C1=CC=CC=C1)C`; `[C;H3:1]>>[C;H2:1]C` gives ethylbenzene.

Or have the SMIRKS read the way RDKit does, which works the hydrogens out again. Both
functions take that as an optional third argument:

- `=CDK_ApplySmirks("Cc1ccccc1", "[C:1]>>[C:1]C", "RDKIT")` → `C(C1=CC=CC=C1)C`

`"DAYLIGHT"` is the other preset. CDK's own option names work too, separated by commas,
such as `"RECOMPUTE_HYDROGENS"` to change only the hydrogens.

## Drawing structures

Select the cells and press **Draw** on the add-in's ribbon tab. **Redraw** draws every
picture on the sheet again from what its cell says now, which is what to press after
editing the cells or changing the settings. **Hide** puts the pictures out of sight
and **Show** brings them back, neither of them deleting anything.

**Preferences** chooses the image format and the colours, and how long a function may take. There is no longer a toolkit
to choose: CDK-Excel draws with CDK and RDKit-Excel with RDKit, which is the point of
their being separate.

## From a macro

Everything the ribbon does can also be done from VBA, so a workbook that fills a
column by formula can go on to draw it:

```vba
With Application.COMAddIns("CDK-ExcelAddIn").Object
    Range("A1:A100").Select
    .DrawStructures
    .ImportSdf "C:\data\library.sdf"
End With
```

The methods are `DrawStructures`, `RedrawStructures`, `ShowStructures`,
`HideStructures` and `ImportSdf`, and there are two properties worth reading before
any of them: `FunctionsLoaded` and `ToolkitIsRunning`. Use `RDKit-ExcelAddIn` for the
other add-in. The name is the same whether it was installed from the `.msi` or built
here.

## Reading an SD file

Press **Import SD file** and choose one. It arrives on a new sheet, one row per record,
with a column for the title, a column for the MOL block, a column for the CXSMILES, and a
column for each data field. Records are read one at a time, so a large file can be
imported and a long import can be stopped part way.

The CXSMILES is of the structure as the file has it: hydrogens drawn in the file stay in
it, and nothing is sanitized, so charges, bonds and unusual valences are left
alone. It can therefore differ from what `RDKit_Smiles` or `CDK_SMILES` gives for the
same molecule. What plain SMILES cannot say, such as which centres are racemic, follows
between bars, as in `C[C@H](N)C(=O)O |&1:1|`; the coordinates are left out. The cell is
empty when no CXSMILES can be written.

A MOL block, a CXSMILES or a data field too long for a cell is replaced by the same `#TOO LONG`
warning that a function gives. The rest of the record is read as usual.
