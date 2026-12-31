Building CDK-Excel and RDKit-Excel
==================================

English | [日本語](Building.ja.md)

The web add-in is built and published by itself: see
[RDKit-Web/README.md](RDKit-Web/README.md).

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

The installers pass all of this on, so its licences go with it, in the `licenses\THIRD-PARTY.txt` of each worker. Bring that file up to date whenever a version changes. The build checks it, and stops at a Java library, a Python package or a version of Python that the file does not name. It does not look for the libraries inside a Python package, such as FreeType in Pillow, so go through those as well when raising a version.

| | Version | In the installer |
| ---- | ---- | ---- |
| [Eclipse Temurin JDK](https://adoptium.net/) | 21.0.13.1+2 (LTS), x64 | No: only the runtime `jlink` cuts from it, 50 MB |
| Apache Maven | 3.9.16 | No: it only builds the jar |
| [Chemistry Development Kit](https://cdk.github.io/) | 2.14.1 | Yes |
| [OPSIN](https://github.com/dan2097/opsin) | 2.10.0 | Yes |
| Gson | 2.15.0 | Yes |
| [Python](https://www.python.org/), the embeddable build | 3.13.14, amd64 | Yes, 160 MB with the packages below |
| [RDKit](https://www.rdkit.org/) | 2026.09.3, pinned as `rdkit==2026.9.3` | Yes |
| NumPy | 2.5.5 | Yes |
| Pillow | 13.0.0 | Yes |
| [openclatura](https://github.com/lamalab-org/openclatura) | 0.4.6 | Yes |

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

That runs them as 64-bit. To run them as a 32-bit Excel would, add
`-- RunConfiguration.TargetPlatform=x86`.

The add-in projects are the one part that will not build from a plain command line:
being VSTO projects, they need the Office targets that come with Visual Studio, and
the import fails outside it. Build the solutions from Visual Studio.

Building needs:

- Visual Studio 2026, with the **Office/SharePoint development** workload
  (the add-ins are VSTO projects) and .NET Framework 4.8 targeting.
- The [HeatWave](https://docs.firegiant.com/wix/tutorial/sprint1/install-heatwave/)
  extension for Visual Studio (the Community Edition is free). Without it, Visual Studio
  cannot open the installer projects, `CDK-Setup` and `RDKit-Setup`. Leave them on WiX 5
  if an upgrade is offered: later versions need a paid license.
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
RDKit-Worker/      RDKit and openclatura, on an embedded Python 3.13
CDK-Excel/         The CDK_ and OPSIN_ worksheet functions, as an Excel-DNA add-in
RDKit-Excel/       The RDKit_ and Openclatura_ worksheet functions
CDK-ExcelAddIn/    CDK-Excel's ribbon, drawing and SD file import, as an Office add-in
RDKit-ExcelAddIn/  The same for RDKit-Excel
CDK-ExcelTests/    Tests for CDK-Excel, run against the worker it ships with
RDKit-ExcelTests/  The same for RDKit-Excel
CDK-Setup/         CDK-Excel-<version>.msi
RDKit-Setup/       RDKit-Excel-<version>.msi
RDKit-Web/         The web add-in, which shares no code with the other two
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
