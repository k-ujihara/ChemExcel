ChemExcel: cheminformatics in an Excel worksheet
================================================

English | [日本語](README.ja.md)

Work with molecules in Excel formulas. Give a cell a SMILES, an InChI or a MOL block, and
work out logP, fingerprints or an InChIKey, search for substructures, or draw the structure.

![screenshot](image/Worksheet.png?raw=true)

What it can do
--------------

- **Calculate properties**: molecular weight, logP, TPSA and many other descriptors
- **Compare molecules**: fingerprints and similarity
- **Search and transform**: substructures by SMARTS, hydrogens, reactions
- **Convert**: SMILES, InChI, InChIKey and MOL blocks, names into structures, and structures into names
- **Clean up**: remove salts, neutralize, settle tautomers, extract scaffolds
- **Draw** structures in the sheet, and **import** SD files

Not every add-in does all of these; the table below shows which does what.

| Formula | Answer |
| ---- | ---- |
| `=CDK_XLogP("c1ccccc1C")` | 2.459 |
| `=OPSIN_ParseToSmiles("toluene")` | `CC1=CC=CC=C1` |
| `=RDKit_Smiles("c1c(C)cccc1")` | `Cc1ccccc1` |
| `=Openclatura_IUPACName("CC(=O)Nc1ccccc1")` | `N-phenylacetamide` |
| `=RDKIT.STRUCTURE("c1ccccc1C")` | The structure, as a picture in the cell |

Three add-ins
-------------

ChemExcel is the name of this repository. What you install is one or more of these:

| | CDK-Excel | RDKit-Excel | [RDKit-Web](RDKit-Web/README.md) |
| ---- | ---- | ---- | ---- |
| **Toolkit** | [CDK](https://cdk.github.io/) and [OPSIN](https://github.com/dan2097/opsin) | [RDKit](https://www.rdkit.org/) and [openclatura](https://github.com/lamalab-org/openclatura) | [RDKit.js](https://github.com/rdkit/rdkit-js) |
| **Formulas** | `CDK_…`, `OPSIN_…` | `RDKit_…`, `Openclatura_…` | `RDKIT.…` |
| **Functions** | About 100 | About 300 | 75 |
| **Only here** | Names into structures, CDK's descriptors | Structures into names, structural alerts, force fields, `fr_` and VSA descriptors | Structures as cell values |
| **Structures** | Pictures over the cells | Pictures over the cells | The value of the cell itself |
| **SD file import, 3D, clean-up** | Yes | Yes | No |
| **Reactions** | Yes | Yes | Yes |
| **Install** | Download the CDK-Excel installer from the [releases page](https://github.com/k-ujihara/ChemExcel/releases/latest), run as administrator | Download the RDKit-Excel installer from the [releases page](https://github.com/k-ujihara/ChemExcel/releases/latest), run as administrator | [From its site](https://k-ujihara.github.io/ChemExcel/), no administrator |
| **Needs** | Excel for Windows, 64-bit or 32-bit, on 64-bit Windows | Excel for Windows, 64-bit or 32-bit, on 64-bit Windows | Excel for Windows with Microsoft 365, or Excel on the web |

Which one to choose:

- To use the features of RDKit, or to turn structures into names with openclatura: **RDKit-Excel**
- To use the features of CDK (Chemistry Development Kit), or to turn names into structures with OPSIN: **CDK-Excel**
- To try RDKit without installing it: **RDKit-Web**. Its pictures rely on a preview feature of Excel.

CDK-Excel and RDKit-Excel can be installed side by side; the screenshot shows both on one
sheet. None of the three needs Java or Python installed first, and all of them calculate on
your own machine. The links in the table download the newest release; earlier ones and what
changed are on the [releases page](https://github.com/k-ujihara/ChemExcel/releases).

Documentation
-------------

| | |
| ---- | ---- |
| [RDKit for Excel](https://k-ujihara.github.io/ChemExcel/) | Installing the web add-in |
| [RDKit-Web/README.md](RDKit-Web/README.md) | The web add-in: its functions, development and publishing |
| [Manual.md](Manual.md) | Installing and using CDK-Excel and RDKit-Excel |
| [CDK-Functions.md](CDK-Functions.md), [RDKit-Functions.md](RDKit-Functions.md) | Every function, with an example answer |
| [Building.md](Building.md) | Building the desktop add-ins and their installers |
| [Architecture.md](Architecture.md) | How the desktop add-ins work, and why |
| [RDKit-Web/Architecture.md](RDKit-Web/Architecture.md) | How the web add-in works, and why |
| [TODO.md](TODO.md) | What is not implemented yet |

Licence
-------

ChemExcel is under the MIT licence; see [LICENSE](LICENSE). That is not the whole story for
anyone redistributing an installer, because each one carries a toolkit and the runtime
it needs with it, under their own terms: the Chemistry Development Kit is LGPL, OPSIN
is MIT, Gson is Apache 2.0, RDKit is BSD 3-clause, openclatura is MIT, and the Java and Python runtimes
come with licences of their own again. The licences of the parts are listed in a
`THIRD-PARTY.txt` for each add-in, which its installer also puts beside the worker:
[CDK-Excel](CDK-Worker/licenses/THIRD-PARTY.txt),
[RDKit-Excel](RDKit-Worker/licenses/THIRD-PARTY.txt) and
[RDKit-Web](RDKit-Web/licenses/THIRD-PARTY.txt).

Copyright (c) 2018-2026 Kazuya Ujihara
