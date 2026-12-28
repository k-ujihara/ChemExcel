ChemExcel: cheminformatics in an Excel worksheet
================================================

**ChemExcel** is this repository, not something to install. What it holds is two Excel
add-ins, **CDK-Excel** and **RDKit-Excel**, which put cheminformatics into worksheet
formulas. They are separate applications with separate installers, and either can be
installed without the other. Installed together they coexist: each has its own ribbon
tab, its own preferences, and its own pictures, and neither touches the other's.

| | Toolkit | Formulas | Installer |
| ---- | ---- | ---- | ---- |
| **CDK-Excel** | [Chemistry Development Kit](https://cdk.github.io/) 2.14.1, with [OPSIN](https://github.com/dan2097/opsin) 2.10.0 | `CDK_…`, `OPSIN_…` | `CDK-Excel.msi` |
| **RDKit-Excel** | [RDKit](https://www.rdkit.org/) 2026.09.3 | `RDKit_…` | `RDKit-Excel.msi` |

Neither needs Java, Python or anything else installed first. Each installer brings the
toolkit and the runtime it needs with it: CDK-Excel a Java 21 runtime trimmed to what
CDK uses, RDKit-Excel an embedded Python 3.13. Neither can see, or be disturbed by, a
Java or a Python already on the machine.

Screenshot
----------

![screenshot](image/Worksheet.png?raw=true)

One sheet with both add-ins at work. The structures in column B were drawn by
CDK-Excel over the SMILES in those cells; columns D and E are `=CDK_XLogP(...)` and
`=RDKit_MolLogP(...)` on the same molecules, which is the point of being able to
install both: the two toolkits do not always agree, and here you can see by how much.

Getting started
---------------

Type a formula beginning with `CDK_`, `OPSIN_` or `RDKit_` into a cell:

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

Wherever a formula takes a molecule it accepts SMILES, InChI, CML or a MOL block, so
the output of one formula can be the input of another. CDK-Excel and RDKit-Excel read
each other's output too.

A formula given something that is not a molecule gives `#VALUE!`. One that cannot be
answered for this molecule — a shape descriptor asked for a structure with no
coordinates, say — gives `#N/A`.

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

### When something is wrong

`=CDK_Diagnostics()` and `=RDKit_Diagnostics()` report how many functions are loaded,
which version of the toolkit is answering, and what went wrong if anything has.
**Status** on the ribbon says the same, and names the file each add-in keeps a record
in: `%LOCALAPPDATA%\CDK-Excel\log.txt` or `%LOCALAPPDATA%\RDKit-Excel\log.txt`. The
preferences sit beside them, in `%APPDATA%\CDK-Excel\settings.json` and its RDKit
counterpart; deleting one returns that add-in to its defaults.

### Putting molecules into one form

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

### Substructures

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

### Partial charges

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

### Three dimensions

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

### Reactions

- `=RDKit_RunReactionSmiles("[C:1]>>[C:1]C", "Cc1ccccc1")` → `CCc1ccccc1`
- `=RDKit_RunReactionSmiles("[c:1][Cl:2].[C:3]B>>[c:1][C:3]", "c1ccccc1Cl.BCCCC")` → `CCCCc1ccccc1`

### Drawing structures

Select the cells and press **Draw** on the add-in's ribbon tab. **Redraw** draws every
picture on the sheet again from what its cell says now, which is what to press after
editing the cells or changing the settings. **Hide** puts the pictures out of sight
and **Show** brings them back, neither of them deleting anything.

**Preferences** chooses the image format and the colours. There is no longer a toolkit
to choose: CDK-Excel draws with CDK and RDKit-Excel with RDKit, which is the point of
their being separate.

### From a macro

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

### Reading an SD file

Press **Import SD file** and choose one. It arrives on a new sheet, one row per record,
with a column for the title, a column for the MOL block, and a column for each data
field. Records are read one at a time, so a large file can be imported and a long
import can be stopped part way.

How to install
--------------

Run `CDK-Excel.msi` or `RDKit-Excel.msi`, or both, and start Excel. Installing is for
the whole machine, so it needs an administrator. Building the repository is what
produces the two installers; see below for where they land.

They need 64-bit Windows, 64-bit Excel, and the
[Microsoft Visual Studio 2010 Tools for Office Runtime](https://learn.microsoft.com/en-us/visualstudio/vsto/visual-studio-tools-for-office-runtime-installation-scenarios).
The installer checks the first two and stops with a message rather than installing
something that could not work; the Office runtime has to be installed from Microsoft
first, and then the installer run again. Excel's own bitness it cannot see: a 32-bit
Excel will simply not load the add-in, and **Status** on the ribbon will not be there
to say so.

To turn one off without uninstalling it, go to **File** → **Options** → **Add-ins** →
**Manage: COM Add-ins** → **Go…** and clear its box. To remove it, use **Installed
apps** in Windows Settings; the worksheet functions and the toolkit go with it.

How to build
------------

Open `CDK-Excel.slnx` or `RDKit-Excel.slnx` in **Visual Studio 2026** and build. Each
solution builds its add-in, its worksheet functions, its tests and its installer; the
`.msi` lands in `CDK-Setup\bin\x64\Release` or `RDKit-Setup\bin\x64\Release`.

The first build of each takes several minutes and needs an internet connection: it
downloads the toolkit and the runtime it runs on, and puts them in `CDK-Worker\dist` or
`RDKit-Worker\dist`. Later builds reuse what is there and only rebuild when the worker's
own sources change. Nothing is installed on the machine, and nothing outside the
repository is touched. To build a worker by itself, run its `setup.ps1`.

### What is downloaded, and what ends up in the installer

Every version is pinned, in three places: `setup.ps1` names the JDK, Maven, Python and
pip builds together with the SHA-256 each download is checked against;
`CDK-Worker\pom.xml` names the Java libraries; and `RDKit-Worker\requirements.txt`
names the Python ones. Change it there and rebuild.

| | Version | In the installer |
| ---- | ---- | ---- |
| [Eclipse Temurin JDK](https://adoptium.net/) | 21.0.13.1+2 (LTS), x64 | No: only the runtime `jlink` cuts from it, 50 MB |
| Apache Maven | 3.9.16 | No: it only builds the jar |
| [Chemistry Development Kit](https://cdk.github.io/) | 2.14.1 | Yes |
| [OPSIN](https://github.com/dan2097/opsin) | 2.10.0 | Yes |
| Gson | 2.15.0 | Yes |
| [Python](https://www.python.org/), the embeddable build | 3.13.14, amd64 | Yes, 153 MB with the packages below |
| [RDKit](https://www.rdkit.org/) | 2026.09.3, pinned as `rdkit==2026.9.3` | Yes |
| NumPy | 2.5.5 | Yes |
| Pillow | 13.0.0 | Yes |

The Java side ships a runtime trimmed with `jlink` to the thirteen modules CDK and
OPSIN actually use, rather than the whole JDK, which is the difference between 50 MB
and about 180 MB. The jar itself is compiled for Java 17, so the runtime it is given
can be a later one than the JDK that built it.

The Python side is the embeddable distribution with its `._pth` edited so that it
ignores `PYTHONPATH` and any Python already on the machine: the packages go in its own
`Lib\site-packages` and nothing else can reach them.

The tests talk to the worker a build has just produced, so they check the toolkit and
the protocol as well as the code. Run them from **Test** → **Run All Tests**, or:

```
dotnet test CDK-ExcelTests\CDK-ExcelTests.csproj -c Release
dotnet test RDKit-ExcelTests\RDKit-ExcelTests.csproj -c Release
```

The add-in projects are the one part that will not build from a plain command line:
being VSTO projects, they need the Office targets that come with Visual Studio, and
the import fails outside it. Build the solutions from Visual Studio.

Building needs:

- Visual Studio 2026, with the **Office/SharePoint development** workload
  (the add-ins are VSTO projects) and .NET Framework 4.8 targeting.
- PowerShell, which is used to fetch the runtimes. Every download is checked against a
  recorded hash.

The Office manifests are signed with a certificate the build makes on the machine, kept
out of version control. For an add-in people are to install themselves, replace it with
a real code-signing certificate: put the `.pfx` at the project's `ManifestKeyFile` path
before building.

How it is put together
----------------------

```
CDK-Worker/        The Chemistry Development Kit and OPSIN, on a trimmed Java 21 runtime
RDKit-Worker/      RDKit, on an embedded Python 3.13
CDK-Excel/         The CDK_ and OPSIN_ worksheet functions, as an Excel-DNA add-in
RDKit-Excel/       The RDKit_ worksheet functions
CDK-ExcelAddIn/    CDK-Excel's ribbon, drawing and SD file import, as an Office add-in
RDKit-ExcelAddIn/  The same for RDKit-Excel
CDK-ExcelTests/    Tests for CDK-Excel, run against the worker it ships with
RDKit-ExcelTests/  The same for RDKit-Excel
CDK-Setup/         CDK-Excel.msi
RDKit-Setup/       RDKit-Excel.msi
Shared/            What the two applications have in common
tools/             Fetching the runtimes, and the build steps that do it
```

How the pieces fit together -- the worker processes, the pipe between them and
Excel, and why it is built that way -- is in
[Architecture.md](Architecture.md), with diagrams.

Every function is described, with what it answers for one molecule, in
[CDK-Functions.md](CDK-Functions.md) and
[RDKit-Functions.md](RDKit-Functions.md). What the two toolkits can do that the
add-ins do not expose yet is in [TODO.md](TODO.md).

`Shared` is where the name ChemExcel lives: its namespaces are `ChemExcel.AddIn`,
`ChemExcel.Worker` and `ChemExcel.ExcelDna`, and the Java worker's package is
`chemexcel.worker`. Nothing a person installs or types into a cell is called that —
the two applications are CDK-Excel and RDKit-Excel throughout.

Each toolkit runs in its own process, which the add-in talks to over its standard input
and output in JSON. That is how the real Java CDK and the real Python RDKit can be used
from Excel at all, and it also means a toolkit that crashes takes nothing of the
workbook with it: the next formula starts it again. A worker starts when it is first
needed and never outlives the Excel that started it, even if that Excel crashes.

A worker declares the functions it offers, and the build writes that list to
`functions.json` and embeds it in the add-in, which registers exactly those. Adding a
worksheet function is therefore a change to the worker and nowhere else.

What changed, and what it means for existing workbooks
------------------------------------------------------

The toolkits are now the real CDK and the real RDKit, rather than ports of them, and
this is a different program from the single NCDK-Excel add-in that came before it.

**Formulas to rewrite.** `NCDK_` became `CDK_`: replace `NCDK_` with `CDK_` throughout
a workbook. `OPSIN_ParseToStdInChIKey` became `OPSIN_ParseToInChIKey`. The `RDKit_`
functions kept their names.

**Answers that are now right where they were wrong.**

- `CDK_InChI` and `CDK_InChIKey` work. The .NET port shipped no InChI library, so they
  failed on every molecule.
- `CDK_BondCount` counts the bonds. It used to return 0 for everything.
- `CDK_WienerNumbers` no longer overflows into a negative number on a large molecule.

**Answers that moved.**

- `CDK_LargestChain` counts differently: CDK 2.14 looks at ring systems by default
  where the port did not. Ibuprofen gives 4 rather than 10. The toolkit's own default
  is kept rather than restoring the old one.
- `CDK_MolecularWeight` and `CDK_AutocorrelationMass` moved in the fifth decimal place
  and beyond, following updated atomic weights.
- `RDKit_QED` moved in the fourth decimal place, following RDKit's own change.
- Numbers are written with more digits than before, and no longer in scientific
  notation.
- A descriptor with several values answers with a JSON array, `[42,5]`, where it used
  to join them with ", ". A workbook that split on the comma needs rewriting; one that
  only showed them will look slightly different.
- Fingerprint strings are as long as the fingerprint has bits: `CDK_MACCSFingerprint`
  is 166 characters rather than 192, `CDK_EStateFingerprint` 79 rather than 128, and
  `CDK_SubstructureFingerprint` 307 rather than 320. The bits themselves are unchanged.
- Two descriptors still refuse sodium salts in CDK 2.14: `CDK_AutocorrelationCharge`
  and `CDK_VABC` give `#VALUE!` for, say, `[Na+].CC(=O)[O-]`.

CDK functions
-------------

The worker declares these, and the add-in registers exactly them, so this list is the
one the build produced. `CDK`, which takes the name as its first argument, and
`CDK_Diagnostics` come from the add-in itself and are not in it.

`CDK_AcidicGroupCount`, `CDK_ALogP`, `CDK_AMolarRefractivity`, `CDK_APol`,
`CDK_AromaticAtomsCount`, `CDK_AromaticBondsCount`, `CDK_AtomCount`,
`CDK_AtomPairs2DFingerprint`, `CDK_AutocorrelationCharge`,
`CDK_AutocorrelationMass`, `CDK_AutocorrelationPolarizability`,
`CDK_BasicGroupCount`, `CDK_BCUT`, `CDK_BCUTWithIndex`, `CDK_BondCount`,
`CDK_BPol`, `CDK_CanonicalTautomer`, `CDK_CarbonTypes`, `CDK_CDKFingerprint`,
`CDK_ChargeParent`, `CDK_ChiChain`, `CDK_ChiCluster`, `CDK_ChiPath`,
`CDK_ChiPathCluster`, `CDK_CountSubstructMatches`, `CDK_CPSA`,
`CDK_EccentricConnectivityIndex`, `CDK_ECFP0`, `CDK_ECFP2`, `CDK_ECFP4`,
`CDK_ECFP6`, `CDK_EStateFingerprint`, `CDK_ExactMass`,
`CDK_ExtendedFingerprint`, `CDK_FCFP0`, `CDK_FCFP2`, `CDK_FCFP4`, `CDK_FCFP6`,
`CDK_FMF`, `CDK_FractionalCSP3`, `CDK_FractionalPSA`,
`CDK_FragmentComplexity`, `CDK_FSP3`, `CDK_Generate3D`,
`CDK_GravitationalIndex`, `CDK_HasSubstructMatch`, `CDK_HBondAcceptorCount`,
`CDK_HBondDonorCount`, `CDK_HybridizationRatio`, `CDK_InChI`, `CDK_InChIKey`,
`CDK_IsotopeParent`, `CDK_JPlogP`, `CDK_KappaShapeIndices`,
`CDK_KierHallSmarts`, `CDK_KlekotaRothFingerprint`, `CDK_LargestChain`,
`CDK_LargestFragment`, `CDK_LargestPiSystem`, `CDK_LengthOverBreadth`,
`CDK_LingoFingerprint`, `CDK_LongestAliphaticChain`, `CDK_MACCSFingerprint`,
`CDK_MannholdLogP`, `CDK_MDE`, `CDK_MolBlock`, `CDK_MolecularWeight`,
`CDK_MomentOfInertia`, `CDK_MonoIsotopicMass`, `CDK_PetitjeanNumber`,
`CDK_PetitjeanShapeIndex`, `CDK_PubchemFingerprint`,
`CDK_RotatableBondsCount`, `CDK_RuleOfFive`, `CDK_ShortestPathFingerprint`,
`CDK_SmallRing`, `CDK_SMILES`, `CDK_SpiroAtomCount`, `CDK_StereoParent`,
`CDK_SubstructureFingerprint`, `CDK_SuperParent`, `CDK_Tanimoto`,
`CDK_TautomerParent`, `CDK_TPSA`, `CDK_Uncharge`, `CDK_VABC`, `CDK_VAdjMa`,
`CDK_WeightedPath`, `CDK_WHIM`, `CDK_WienerNumbers`, `CDK_XLogP`,
`CDK_ZagrebIndex`

OPSIN functions
---------------

`OPSIN_ParseToCML`, `OPSIN_ParseToInChI`, `OPSIN_ParseToInChIKey`,
`OPSIN_ParseToSmiles`

RDKit functions
---------------

As above, `RDKit` and `RDKit_Diagnostics` come from the add-in and are not listed here.
Every descriptor in RDKit's own standard list is offered, which is where the `fr_`
counts of functional groups and the `PEOE_VSA`, `SlogP_VSA`, `SMR_VSA`, `EState_VSA`
and `VSA_EState` families come from. The descriptors that read a geometry are not
in that list and were added separately; they are gathered under **Three
dimensions** in [RDKit-Functions.md](RDKit-Functions.md).

`RDKit_AddHs`, `RDKit_AllBitSimilarity`, `RDKit_Asphericity`,
`RDKit_AsymmetricSimilarity`, `RDKit_AtomPairFingerprint`, `RDKit_AUTOCORR2D`,
`RDKit_AUTOCORR3D`, `RDKit_AvgIpc`, `RDKit_BalabanJ`, `RDKit_BCUT2D_CHGHI`,
`RDKit_BCUT2D_CHGLO`, `RDKit_BCUT2D_LOGPHI`, `RDKit_BCUT2D_LOGPLOW`,
`RDKit_BCUT2D_MRHI`, `RDKit_BCUT2D_MRLOW`, `RDKit_BCUT2D_MWHI`, `RDKit_BCUT2D_MWLOW`,
`RDKit_BertzCT`, `RDKit_BraunBlanquetSimilarity`, `RDKit_CanonicalTautomer`,
`RDKit_ChargeParent`, `RDKit_Chi0`, `RDKit_Chi0n`, `RDKit_Chi0v`, `RDKit_Chi1`,
`RDKit_Chi1n`, `RDKit_Chi1v`, `RDKit_Chi2n`, `RDKit_Chi2v`, `RDKit_Chi3n`,
`RDKit_Chi3v`, `RDKit_Chi4n`, `RDKit_Chi4v`, `RDKit_ChiNn`, `RDKit_ChiNv`,
`RDKit_Cleanup`, `RDKit_CosineSimilarity`, `RDKit_CountStructuralAlerts`,
`RDKit_CountSubstructMatches`, `RDKit_CXSmiles`, `RDKit_DiceSimilarity`,
`RDKit_DisconnectMetals`, `RDKit_Eccentricity`, `RDKit_EmbedMolecule`,
`RDKit_EState_VSA1`, `RDKit_EState_VSA10`, `RDKit_EState_VSA11`, `RDKit_EState_VSA2`,
`RDKit_EState_VSA3`, `RDKit_EState_VSA4`, `RDKit_EState_VSA5`, `RDKit_EState_VSA6`,
`RDKit_EState_VSA7`, `RDKit_EState_VSA8`, `RDKit_EState_VSA9`, `RDKit_ExactMolWt`,
`RDKit_FormalCharge`, `RDKit_FpDensityMorgan1`, `RDKit_FpDensityMorgan2`,
`RDKit_FpDensityMorgan3`, `RDKit_fr_Al_COO`, `RDKit_fr_Al_OH`,
`RDKit_fr_Al_OH_noTert`, `RDKit_fr_aldehyde`, `RDKit_fr_alkyl_carbamate`,
`RDKit_fr_alkyl_halide`, `RDKit_fr_allylic_oxid`, `RDKit_fr_amide`,
`RDKit_fr_amidine`, `RDKit_fr_aniline`, `RDKit_fr_Ar_COO`, `RDKit_fr_Ar_N`,
`RDKit_fr_Ar_NH`, `RDKit_fr_Ar_OH`, `RDKit_fr_ArN`, `RDKit_fr_aryl_methyl`,
`RDKit_fr_azide`, `RDKit_fr_azo`, `RDKit_fr_barbitur`, `RDKit_fr_benzene`,
`RDKit_fr_benzodiazepine`, `RDKit_fr_bicyclic`, `RDKit_fr_C_O`, `RDKit_fr_C_O_noCOO`,
`RDKit_fr_C_S`, `RDKit_fr_COO`, `RDKit_fr_COO2`, `RDKit_fr_diazo`,
`RDKit_fr_dihydropyridine`, `RDKit_fr_epoxide`, `RDKit_fr_ester`, `RDKit_fr_ether`,
`RDKit_fr_furan`, `RDKit_fr_guanido`, `RDKit_fr_halogen`, `RDKit_fr_hdrzine`,
`RDKit_fr_hdrzone`, `RDKit_fr_HOCCN`, `RDKit_fr_imidazole`, `RDKit_fr_imide`,
`RDKit_fr_Imine`, `RDKit_fr_isocyan`, `RDKit_fr_isothiocyan`, `RDKit_fr_ketone`,
`RDKit_fr_ketone_Topliss`, `RDKit_fr_lactam`, `RDKit_fr_lactone`, `RDKit_fr_methoxy`,
`RDKit_fr_morpholine`, `RDKit_fr_N_O`, `RDKit_fr_Ndealkylation1`,
`RDKit_fr_Ndealkylation2`, `RDKit_fr_NH0`, `RDKit_fr_NH1`, `RDKit_fr_NH2`,
`RDKit_fr_Nhpyrrole`, `RDKit_fr_nitrile`, `RDKit_fr_nitro`, `RDKit_fr_nitro_arom`,
`RDKit_fr_nitro_arom_nonortho`, `RDKit_fr_nitroso`, `RDKit_fr_oxazole`,
`RDKit_fr_oxime`, `RDKit_fr_para_hydroxylation`, `RDKit_fr_phenol`,
`RDKit_fr_phenol_noOrthoHbond`, `RDKit_fr_phos_acid`, `RDKit_fr_phos_ester`,
`RDKit_fr_piperdine`, `RDKit_fr_piperzine`, `RDKit_fr_priamide`,
`RDKit_fr_prisulfonamd`, `RDKit_fr_pyridine`, `RDKit_fr_quatN`, `RDKit_fr_SH`,
`RDKit_fr_sulfide`, `RDKit_fr_sulfonamd`, `RDKit_fr_sulfone`,
`RDKit_fr_term_acetylene`, `RDKit_fr_tetrazole`, `RDKit_fr_thiazole`,
`RDKit_fr_thiocyan`, `RDKit_fr_thiophene`, `RDKit_fr_unbrch_alkane`, `RDKit_fr_urea`,
`RDKit_FractionCSP3`, `RDKit_FragmentParent`, `RDKit_GETAWAY`, `RDKit_HallKierAlpha`,
`RDKit_HashedAtomPairFingerprint`, `RDKit_HashedTopologicalTorsionFingerprint`,
`RDKit_HasStructuralAlert`, `RDKit_HasSubstructMatch`, `RDKit_HeavyAtomCount`,
`RDKit_HeavyAtomMolWt`, `RDKit_InChI`, `RDKit_InchiKey`, `RDKit_InertialShapeFactor`,
`RDKit_Ipc`, `RDKit_IsotopeParent`, `RDKit_Kappa1`, `RDKit_Kappa2`, `RDKit_Kappa3`,
`RDKit_KulczynskiSimilarity`, `RDKit_LabuteASA`, `RDKit_LargestFragment`,
`RDKit_LayeredFingerprint`, `RDKit_MACCSKeysFingerprint`, `RDKit_MaxAbsEStateIndex`,
`RDKit_MaxAbsPartialCharge`, `RDKit_MaxEStateIndex`, `RDKit_MaxPartialCharge`,
`RDKit_McConnaugheySimilarity`, `RDKit_MinAbsEStateIndex`,
`RDKit_MinAbsPartialCharge`, `RDKit_MinEStateIndex`, `RDKit_MinPartialCharge`,
`RDKit_MMFFOptimize`, `RDKit_MolBlock`, `RDKit_MolFormula`, `RDKit_MolLogP`,
`RDKit_MolMR`, `RDKit_MolWt`, `RDKit_MorganFingerprint`, `RDKit_MORSE`,
`RDKit_NHOHCount`, `RDKit_NOCount`, `RDKit_Normalize`, `RDKit_NPR1`, `RDKit_NPR2`,
`RDKit_NumAliphaticCarbocycles`, `RDKit_NumAliphaticHeterocycles`,
`RDKit_NumAliphaticRings`, `RDKit_NumAmideBonds`, `RDKit_NumAromaticCarbocycles`,
`RDKit_NumAromaticHeterocycles`, `RDKit_NumAromaticRings`, `RDKit_NumAtoms`,
`RDKit_NumAtomStereoCenters`, `RDKit_NumBonds`, `RDKit_NumBridgeheadAtoms`,
`RDKit_NumHAcceptors`, `RDKit_NumHBA`, `RDKit_NumHBD`, `RDKit_NumHDonors`,
`RDKit_NumHeavyAtoms`, `RDKit_NumHeteroatoms`, `RDKit_NumHeterocycles`,
`RDKit_NumLipinskiHBA`, `RDKit_NumLipinskiHBD`, `RDKit_NumRadicalElectrons`,
`RDKit_NumRings`, `RDKit_NumRotatableBonds`, `RDKit_NumSaturatedCarbocycles`,
`RDKit_NumSaturatedHeterocycles`, `RDKit_NumSaturatedRings`, `RDKit_NumSpiroAtoms`,
`RDKit_NumUnspecifiedAtomStereoCenters`, `RDKit_NumValenceElectrons`,
`RDKit_OnBitSimilarity`, `RDKit_PatternFingerprint`, `RDKit_PBF`, `RDKit_PDBBlock`,
`RDKit_PEOE_VSA1`, `RDKit_PEOE_VSA10`, `RDKit_PEOE_VSA11`, `RDKit_PEOE_VSA12`,
`RDKit_PEOE_VSA13`, `RDKit_PEOE_VSA14`, `RDKit_PEOE_VSA2`, `RDKit_PEOE_VSA3`,
`RDKit_PEOE_VSA4`, `RDKit_PEOE_VSA5`, `RDKit_PEOE_VSA6`, `RDKit_PEOE_VSA7`,
`RDKit_PEOE_VSA8`, `RDKit_PEOE_VSA9`, `RDKit_Phi`, `RDKit_PMI1`, `RDKit_PMI2`,
`RDKit_PMI3`, `RDKit_QED`, `RDKit_RadiusOfGyration`, `RDKit_RDF`,
`RDKit_RDKFingerprint`, `RDKit_Reionize`, `RDKit_RemoveHs`, `RDKit_RingCount`,
`RDKit_RogotGoldbergSimilarity`, `RDKit_RunReactionSmiles`, `RDKit_RusselSimilarity`,
`RDKit_SlogP_VSA1`, `RDKit_SlogP_VSA10`, `RDKit_SlogP_VSA11`, `RDKit_SlogP_VSA12`,
`RDKit_SlogP_VSA2`, `RDKit_SlogP_VSA3`, `RDKit_SlogP_VSA4`, `RDKit_SlogP_VSA5`,
`RDKit_SlogP_VSA6`, `RDKit_SlogP_VSA7`, `RDKit_SlogP_VSA8`, `RDKit_SlogP_VSA9`,
`RDKit_Smarts`, `RDKit_Smiles`, `RDKit_SMR_VSA1`, `RDKit_SMR_VSA10`, `RDKit_SMR_VSA2`,
`RDKit_SMR_VSA3`, `RDKit_SMR_VSA4`, `RDKit_SMR_VSA5`, `RDKit_SMR_VSA6`,
`RDKit_SMR_VSA7`, `RDKit_SMR_VSA8`, `RDKit_SMR_VSA9`, `RDKit_SokalSimilarity`,
`RDKit_SpherocityIndex`, `RDKit_SPS`, `RDKit_StereoParent`, `RDKit_StripMol`,
`RDKit_StructuralAlerts`, `RDKit_SuperParent`, `RDKit_TanimotoSimilarity`,
`RDKit_TautomerParent`, `RDKit_TopologicalTorsionFingerprint`, `RDKit_TPLBlock`,
`RDKit_TPSA`, `RDKit_TverskySimilarity`, `RDKit_UFFOptimize`, `RDKit_Uncharge`,
`RDKit_VSA_EState1`, `RDKit_VSA_EState10`, `RDKit_VSA_EState2`, `RDKit_VSA_EState3`,
`RDKit_VSA_EState4`, `RDKit_VSA_EState5`, `RDKit_VSA_EState6`, `RDKit_VSA_EState7`,
`RDKit_VSA_EState8`, `RDKit_VSA_EState9`, `RDKit_WHIM`, `RDKit_XYZBlock`

Licence
-------

This add-in is under the MIT licence; see `LICENSE`. That is not the whole story for
anyone redistributing an installer, because each one carries a toolkit and the runtime
it needs with it, under their own terms: the Chemistry Development Kit is LGPL, OPSIN
is MIT, Gson is Apache 2.0, RDKit is BSD 3-clause, and the Java and Python runtimes
come with licences of their own again. Check them before you hand an `.msi` to anyone.

Copyright (c) 2018-2026 Kazuya Ujihara
