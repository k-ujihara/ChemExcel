RDKit-Web: RDKit in Excel without installing it
===============================================

English | [日本語](README.ja.md)

An Office web add-in that runs [RDKit.js](https://github.com/rdkit/rdkit-js) in the browser
Excel carries. Molecules never leave the machine: the server only hands out the files.
[Architecture.md](Architecture.md) describes how it works.

| Formula | Answer |
| ---- | ---- |
| `=RDKIT.STRUCTURE(A1)` | The structure, as a picture that is the cell's value |
| `=RDKIT.STRUCTURE(A1, 400, 300, "c1ccccc1")` | 400 by 300 pixels, with benzene rings highlighted |
| `=RDKIT.MOLLOGP(A1)` | The Crippen logP |
| `=RDKIT.COUNTSUBSTRUCTMATCHES(A1, "[OH]")` | How many hydroxyl groups |
| `=RDKIT.TANIMOTOSIMILARITY(RDKIT.MORGANFINGERPRINT(A1), RDKIT.MORGANFINGERPRINT(A2))` | How alike two molecules are |

`A1` can hold SMILES or a MOL block. It can also hold a structure made by
`RDKIT.STRUCTURE`, which carries its SMILES as alternative text.

The picture is a `LocalImage` cell value. That is a **preview** API: Microsoft says not to
use it in production, and does not document returning one from a custom function.

What it offers
--------------

What RDKit.js can answer, and nothing it cannot. `RDKIT.X` answers as `RDKit_X` of
RDKit-Excel does.

| | Functions |
| ---- | ---- |
| Drawing | `STRUCTURE` |
| Writing | `SMILES` `CXSMILES` `SMARTS` `INCHI` `INCHIKEY` `MOLBLOCK` |
| Hydrogens | `ADDHS` `REMOVEHS` |
| Substructures and reactions | `HASSUBSTRUCTMATCH` `COUNTSUBSTRUCTMATCHES` `RUNREACTIONSMILES` |
| Properties | `MOLWT` `EXACTMOLWT` `MOLLOGP` `MOLMR` `TPSA` `LABUTEASA` `FRACTIONCSP3` |
| Shape indices | `CHI0N`-`CHI4N` `CHI0V`-`CHI4V` `KAPPA1`-`KAPPA3` `PHI` `HALLKIERALPHA` |
| Counts | `NUMATOMS` `NUMBONDS` `NUMHEAVYATOMS` `NUMHETEROATOMS` `NUMHBA` `NUMHBD` `NUMLIPINSKIHBA` `NUMLIPINSKIHBD` `NUMROTATABLEBONDS` `NUMAMIDEBONDS` `NUMRINGS` and the other kinds of ring, `NUMSPIROATOMS` `NUMBRIDGEHEADATOMS` `NUMATOMSTEREOCENTERS` `NUMUNSPECIFIEDATOMSTEREOCENTERS` |
| Fingerprints | `MORGANFINGERPRINT` `RDKFINGERPRINT` `PATTERNFINGERPRINT` `MACCSKEYSFINGERPRINT` `HASHEDATOMPAIRFINGERPRINT` `HASHEDTOPOLOGICALTORSIONFINGERPRINT` |
| Similarity | `TANIMOTO` `DICE` `COSINE` `SOKAL` `RUSSEL` `ALLBIT` `KULCZYNSKI` `MCCONNAUGHEY` `ASYMMETRIC` `BRAUNBLANQUET` `ONBIT` `ROGOTGOLDBERG` `TVERSKY`, each followed by `SIMILARITY` |

**Only in RDKit-Excel:** reading InChI, 3D coordinates and everything that reads or settles
a geometry, standardizing, partial charges, VSA descriptors, `fr_` fragment counts,
structural alerts, Murcko scaffolds, formulas from a mass, and the rest of its descriptors.

Trying it
---------

Needs PowerShell 7, and `RDKit-Worker\setup.ps1` run once, whose Python serves the files.

```
.\setup.ps1             # fetches RDKit.js, makes a certificate for localhost
.\dev.ps1 -Register     # trusts the certificate, tells Excel about manifest.xml
.\dev.ps1               # serves the add-in; leave it running, then start Excel
.\dev.ps1 -Unregister   # undoes -Register
```

Registering only offers the add-in to Excel. The first time, add it from **Home** >
**Add-ins**, where it is listed as **RDKit for Excel (prototype)** among the developer
add-ins. Until then its formulas read `#NAME?`.

**RDKit (web)** on the Home tab opens the task pane. Its two buttons tell a fault of the
custom function from a fault of `LocalImage`: one writes the structure of the molecule entered above it to
the selected cell without a formula, the other shows what the cell holds.

Giving it to other people
-------------------------

People install it from <https://k-ujihara.github.io/ChemExcel/>. In Excel for Windows,
`install.cmd` downloads `manifest.xml` and registers it for the current user, without an
administrator. It is the way Excel offers for add-ins under development. For everybody in an
organization, an administrator adds `manifest.xml` in the Microsoft 365 admin center, under
**Integrated apps**.

Nobody's add-in changes by itself. It stays at the installed version until another one is
installed in the same way. The page lists the older versions, each with an `install.cmd` and a
`manifest.xml` of its own. One part is out of our hands: `office.js`, which connects the page to
Excel, comes from Microsoft, and Microsoft updates it.

RDKit.js is not on our site either. The published add-in loads the official npm package,
[`@rdkit/rdkit`](https://www.npmjs.com/package/@rdkit/rdkit), from [jsDelivr](https://www.jsdelivr.com/),
always in the version it was published with. The browser refuses a file whose hash is not the
one written in the add-in. Where a network blocks `cdn.jsdelivr.net`, no function works.

### Publishing

To publish a new version, raise the version in `Shared/Versions.props`, which the desktop
add-ins share, and merge it into `master`. `.github/workflows/web-addin.yml` then runs the
tests and adds the version to GitHub Pages, as `https://k-ujihara.github.io/ChemExcel/<version>/`.
A version that is published never changes. If the version is not raised, only the front page
is updated, and the run shows a warning when the add-in has changes that were not published.

The `gh-pages` branch keeps the files of all versions. Do not delete it or anything in it:
installed add-ins load their files from there.

The front page is `index.html` in English and `ja.html` in Japanese, to be changed together. To
see what would be published, run `.\publish.ps1 -Site <an empty folder>`. It uploads nothing.
For another host, add `-BaseUrl` with its address, and upload the folder there. The host has to
serve files over HTTPS without asking for a sign-in.

### Excel for Mac

The add-in works in Excel for Mac too. `install.cmd` is for Windows; here the manifest goes
into a folder that Excel reads when it starts:

1. Download `manifest.xml` from <https://k-ujihara.github.io/ChemExcel/>.
2. Copy it into `~/Library/Containers/com.microsoft.Excel/Data/Documents/wef`. Create the
   folder `wef` if there is none.
3. Start Excel again and choose **Home** > **Add-ins** > **RDKit for Excel**.

Microsoft describes this under [Sideload Office Add-ins on Mac](https://learn.microsoft.com/en-us/office/dev/add-ins/testing/sideload-an-office-add-in-on-mac),
and removing an add-in under [Clear the Office cache](https://learn.microsoft.com/en-us/office/dev/add-ins/testing/clear-cache).

### Excel on the web

The add-in works in Excel on the web too, the pictures of `RDKIT.STRUCTURE` included.
`install.cmd` is for Excel for Windows and does nothing here. Each person uploads the
manifest instead:

1. Download `manifest.xml` from <https://k-ujihara.github.io/ChemExcel/>.
2. Open a workbook in Excel on the web and choose **Home** > **Add-ins** > **More Settings**.
3. Choose **Upload My Add-in**, select `manifest.xml`, and choose **Upload**.
4. Enter `=RDKIT.MOLLOGP("c1ccccc1C")`. The answer is about 1.995.
   `=RDKIT.STRUCTURE("c1ccccc1C")` shows a picture of toluene.

This has been tried with a personal Microsoft account and with one of an organization, and
so has deployment by an administrator, which is for organizations only.

The browser remembers the add-in, so it has to be uploaded again in another browser, or after
the browser's cache is cleared. Microsoft describes this under
[Manually sideload an add-in to Office on the web](https://learn.microsoft.com/en-us/office/dev/add-ins/testing/sideload-office-add-ins-for-testing).

### Together with the one under development

The published add-in and the one under development are two add-ins to Excel, with the same
function names. Use one at a time: `.\dev.ps1 -Unregister` puts this one away.

What to find out in Excel
-------------------------

- [x] `=RDKIT.STRUCTURE("c1ccccc1C")` shows a picture
- [x] `=RDKIT.TPSA(B1)`, where `B1` is that picture, gives a value
- [x] `=RDKIT.STRUCTURE("c1ccccc1CO",,,"[OH]")` highlights the hydroxyl group
- [x] The picture is still there after saving, closing and opening the workbook
- [x] The formulas and the picture work in Excel on the web as well
- [x] The add-in works in Excel for Mac as well
- [ ] The picture is still there with the server stopped
- [x] It follows sorting, filtering and resizing of its cell

Tests
-----

Run `.\checks\run.ps1`, or `.\checks\run.ps1 -Published` for the add-in as it would be
published. GitHub Actions runs both for every pull request. Or, to see the results
in a browser, open <https://localhost:3443/checks/index.html> with `dev.ps1` running. It runs the
functions as Excel would call them, in a browser and without Excel, and compares them with
`checks\expected.json`: what RDKit-Excel answers to the same questions. `checks\expect.py`
writes that file, and is to be run again when either side moves to another RDKit.

Adding a function takes an entry in `functions.json`, which is what Excel reads, a line in
`src\functions.js` and its work in `src\worker.js`. The tests fail if the first two disagree,
or if a function is not compared with RDKit-Excel.

Licences
--------

RDKit.js is RDKit compiled together with InChI, CoordGen, RingDecomposerLib, better-enums,
FreeType, Boost, zlib, the fonts Telex and Roboto, and the libraries of Emscripten. Its
package comes without their licences, so `licenses\THIRD-PARTY.txt` has them, `publish.ps1`
puts them on the site and the task pane links to them. Portions of this software are
copyright © 2024 The FreeType Project (www.freetype.org). All rights reserved.

When `setup.ps1` moves to another RDKit.js, go through that file again: `publish.ps1` stops
until its first line names the new version. What goes into RDKit.js is in
`Code/MinimalLib/docker` of the RDKit release, and in the `CMakeLists.txt` files of
`External`, which name the versions.
