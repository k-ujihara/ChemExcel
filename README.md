ChemExcel: cheminformatics in an Excel worksheet
================================================

English | [日本語](README.ja.md)

Work with molecules in Excel formulas. Give a cell a SMILES, an InChI or a MOL block, and
work out logP, fingerprints or an InChIKey, search for substructures, or draw the structure.

![screenshot](image/Worksheet.png?raw=true)

Install
-------

There are three add-ins. If you are not sure which one you want, take **RDKit-Excel**.

| You have | Install |
| ---- | ---- |
| Excel for Windows, and can install programs as administrator | [RDKit-Excel or CDK-Excel, or both](#rdkit-excel-and-cdk-excel) |
| Excel for Windows with Microsoft 365, but are not an administrator | [RDKit-Web](#rdkit-web) |
| Excel for Mac | [RDKit-Web](#rdkit-web) |
| Excel on the web | [RDKit-Web](#rdkit-web) |

RDKit-Excel and CDK-Excel run in Excel for Windows only. None of the add-ins needs Java or
Python.

### RDKit-Excel and CDK-Excel

1. Open the **[download page](https://github.com/k-ujihara/ChemExcel/releases/latest)**.
2. Under **Assets**, click the `.msi` file you want:
   - `RDKit-Excel-….msi` for the functions of RDKit, and names from structures
   - `CDK-Excel-….msi` for the functions of CDK, and structures from names
3. Close Excel and double-click the downloaded file. If Windows shows a warning, choose
   **More info** and then **Run anyway**: the installers are not signed.
4. Start Excel and type a formula into a cell:
   - RDKit-Excel: `=RDKit_MolLogP("c1ccccc1C")` gives about 1.995
   - CDK-Excel: `=CDK_XLogP("c1ccccc1C")` gives 2.459

To **update**, install the new version in the same way. To **remove** one, use **Installed
apps** in Windows Settings. Windows has to be 64-bit; Excel can be 64-bit or 32-bit. If the
installer asks for the Visual Studio 2010 Tools for Office Runtime, see
[the manual](Manual.md#installing).

### RDKit-Web

Open the **[page of RDKit-Web](https://k-ujihara.github.io/ChemExcel/)** and follow the steps for
Excel for Windows, Excel for Mac or Excel on the web. It needs an Internet connection to start.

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

The three add-ins compared
--------------------------

ChemExcel is the name of this repository, and these are the add-ins in it:

| | CDK-Excel | RDKit-Excel | [RDKit-Web](RDKit-Web/README.md) |
| ---- | ---- | ---- | ---- |
| **Toolkit** | [CDK](https://cdk.github.io/) and [OPSIN](https://github.com/dan2097/opsin) | [RDKit](https://www.rdkit.org/) and [openclatura](https://github.com/lamalab-org/openclatura) | [RDKit.js](https://github.com/rdkit/rdkit-js) |
| **Formulas** | `CDK_…`, `OPSIN_…` | `RDKit_…`, `Openclatura_…` | `RDKIT.…` |
| **Functions** | About 100 | About 300 | 75 |
| **Only here** | Names into structures, CDK's descriptors | Structures into names, structural alerts, force fields, `fr_` and VSA descriptors | Structures as cell values |
| **Structures** | Pictures over the cells | Pictures over the cells | The value of the cell itself |
| **SD file import, 3D, clean-up** | Yes | Yes | No |
| **Reactions** | Yes | Yes | Yes |

Which one to choose:

- To use the features of RDKit, or to turn structures into names with openclatura: **RDKit-Excel**
- To use the features of CDK (Chemistry Development Kit), or to turn names into structures with OPSIN: **CDK-Excel**
- To try RDKit without installing it: **RDKit-Web**. Its pictures rely on a preview feature of Excel.

CDK-Excel and RDKit-Excel can be installed side by side; the screenshot shows both on one
sheet. All three calculate on your own machine. Earlier versions of these two, and what
changed, are on the [releases page](https://github.com/k-ujihara/ChemExcel/releases).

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
