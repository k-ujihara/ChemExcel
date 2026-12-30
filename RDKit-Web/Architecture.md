How RDKit-Web works
===================

English | [日本語](Architecture.ja.md)

RDKit-Web puts RDKit into worksheet functions without installing anything: it is a web
page that Excel loads, with RDKit compiled to WebAssembly. This describes how it is put
together and why. For what the functions do, see [README.md](README.md). CDK-Excel and
RDKit-Excel are built in another way, described in [Architecture.md](../Architecture.md).


The shape of it
---------------

```mermaid
flowchart LR
    server["Web server<br/>files only"]

    subgraph excel["Excel"]
        direction TB
        sheet["Worksheet<br/>=RDKIT.MOLLOGP A1"]
        subgraph page["taskpane.html, in the browser Excel carries"]
            direction TB
            functions["functions.js<br/>worksheet functions"]
            pane["taskpane.js<br/>task pane"]
            subgraph thread["Web Worker"]
                direction TB
                worker["worker.js<br/>similarity.js"]
                rdkit["RDKit.js<br/>WebAssembly"]
                worker --> rdkit
            end
        end
        sheet <--> functions
        pane --> functions
        functions <-->|"messages"| worker
    end

    server -.->|"HTTPS"| page

    style excel fill:#e8f0fe,stroke:#4169aa
    style page fill:#eef7e8,stroke:#6b9a4b
    style thread fill:#fdf0e3,stroke:#c78a3b
```

The server hands out files and nothing else. No formula, molecule or answer is sent to
it: everything is worked out in the page, on the machine Excel runs on. Any server that
offers files over HTTPS will do, and GitHub Pages is one.

Two things come from somewhere else. The published add-in loads RDKit.js from jsDelivr, a
public server of npm packages, in a fixed version whose hash the browser checks. `office.js`,
the library through which a page talks to Excel, is served by Microsoft. The page loads the beta version, because
`LocalImage` is a preview API.

### One page for everything

The manifest asks for a *shared runtime*: the worksheet functions and the task pane run in
the same page, `taskpane.html`, rather than in one each. They therefore share one worker and
one copy of RDKit, and the buttons of the task pane call the same functions as a cell does.
The runtime is declared with a long lifetime, so that closing the pane does not end the
functions.

### Why a Web Worker

RDKit.js holds the thread it runs on until it has an answer. In the page itself, a long
column would freeze the task pane. On a thread of its own it does not.

There is one worker, and it answers one question at a time. A sheet that asks for many
cells at once gets its answers one after another.


One call, start to finish
-------------------------

```mermaid
sequenceDiagram
    participant S as Worksheet
    participant F as functions.js
    participant W as worker.js
    participant R as RDKit.js

    S->>F: RDKIT.MOLLOGP(A1)
    F->>F: check the arguments, fill in defaults
    F->>W: id, function, arguments
    W->>R: read the molecule, compute
    R-->>W: answer
    W->>R: free the molecule
    W-->>F: id, ok, value
    F-->>S: the value, or an error
```

```
--> {id: 7, fn: "MolLogP", args: ["c1ccccc1C"]}
<-- {id: 7, ok: true, value: 1.99502}
<-- {id: 7, ok: false, error: "..."}
```

The work is divided so that each side has one concern. `functions.js` knows Excel: what
an argument left out looks like, and which error a cell should show. `worker.js` knows
RDKit.js, and gets arguments that are already checked.

| What happened | What the cell shows |
|---|---|
| An answer | The value |
| An argument that cannot be used, or a molecule that cannot be read | `#VALUE!`, with the reason |
| No answer for this molecule | `#N/A` |

Molecules live in WebAssembly memory, which JavaScript's garbage collector does not
look after. Every molecule, query and reaction is therefore freed as soon as its answer has
been taken, also when something fails on the way.


A structure as the value of a cell
----------------------------------

`RDKIT.STRUCTURE` does not lay a picture over the sheet. It returns one, as a
`LocalImage` cell value:

```mermaid
flowchart LR
    smiles["SMILES or<br/>MOL block"] --> canvas["RDKit.js draws on an<br/>OffscreenCanvas"]
    canvas --> png["PNG"]
    png --> cell["LocalImage<br/>picture and SMILES"]
    cell --> next["another function<br/>reads the SMILES"]

    style smiles fill:#e8f0fe,stroke:#4169aa
    style cell fill:#eef7e8,stroke:#6b9a4b
```

The SMILES goes along as the alternative text of the picture. That is what lets a structure
be the input of another formula: given a picture, `functions.js` takes the alternative text
and goes on as if the SMILES had been typed.


What is remembered
------------------

RDKit.js works out all its descriptors at once or none. A sheet usually asks for several
of the same molecule, so the worker keeps the whole set for the 5,000 molecules used most
recently. The second descriptor of a molecule is looked up, not calculated.

Nothing else is kept. The cache that CDK-Excel and RDKit-Excel have for every answer has no
counterpart here: a fingerprint or a picture is made again whenever its cell is
recalculated.


How a function gets into Excel
------------------------------

```mermaid
flowchart TB
    manifest["manifest.xml<br/><i>where everything is</i>"]
    json["functions.json<br/><i>name, description,<br/>parameters</i>"]
    script["functions.js<br/><i>associates a name<br/>with a function</i>"]
    excel["Excel<br/>RDKIT.MOLLOGP"]
    worker["worker.js<br/><i>does the work</i>"]

    manifest --> json --> excel
    manifest --> script --> excel
    script --> worker

    style manifest fill:#fdf0e3,stroke:#c78a3b
    style json fill:#eef7e8,stroke:#6b9a4b
    style excel fill:#e8f0fe,stroke:#4169aa
```

The manifest is all that a person's Excel is given. It holds addresses, and Excel fetches
the rest from them. The addresses are different for each version, so when a new one is
published, Excel goes on using the earlier one until the person installs the new one.

Unlike in the desktop add-ins, `functions.json` is written by hand and not generated by the
worker. Nothing but the tests keeps it in step with `functions.js`: they fail when a function
is in one of the two and not in the other.


Agreeing with RDKit-Excel
-------------------------

`RDKIT.X` is meant to answer as `RDKit_X` does, although one runs RDKit.js and the other
RDKit for Python. Where RDKit.js behaves differently, `worker.js` makes up for it:

- The hydrogens of a MOL block are removed when it is read. RDKit.js would keep them.
- Removing hydrogens leaves deuterium alone.
- `NUMATOMS` does not count implicit hydrogens.
- The similarities are written in JavaScript in `similarity.js`, because RDKit.js has none.

What holds the two together is a test rather than shared code:

```mermaid
flowchart LR
    expect["checks/expect.py"] -->|"asks"| desktop["RDKit-Worker<br/>RDKit for Python"]
    expect -->|"writes"| expected["checks/expected.json"]
    expected --> checks["checks/index.html<br/>compares"]
    web["functions.js<br/>worker.js"] --> checks

    style expected fill:#eef7e8,stroke:#6b9a4b
```

`checks/index.html` stands in for Excel, so the comparison runs in an ordinary browser.
What only Excel can show, such as whether a picture appears in a cell, has to be tried by
hand; [README.md](README.md) has the list.


When things go wrong
--------------------

An error in one call is an answer like any other: the cell shows it and the worker goes on.
When the worker itself breaks, every call still waiting is refused with the reason, and the
next call starts a new worker, which loads RDKit.js again.

The task pane is the first thing to look at. It shows the versions of RDKit and Excel once
RDKit.js has loaded, or the error if it has not.


Without a connection
--------------------

Once the page and RDKit.js are loaded, the server is not needed any more. To load them,
it is. Nothing in the add-in keeps its files for use offline, so after that it depends on
what the browser still has in its cache:

| The connection is lost | |
|---|---|
| After RDKit.js has loaded | Functions and pictures work |
| Before starting, with the cached files still fresh | Works |
| Before starting, with the cached files expired | The page does not load, and no function works |

GitHub Pages lets its files be kept for ten minutes, and jsDelivr for a year, so an Excel started without a
connection should be expected to have no RDKIT functions.

This was tried with the page in Microsoft Edge, not in Excel, which may add something of
its own.


Development and publishing
--------------------------

The same files serve both. What differs is where they are, and which manifest points to
them:

| | Development | Published |
|---|---|---|
| Made by | `setup.ps1` | `publish.ps1` |
| Served by | `serve.py`, at `https://localhost:3443` | Any HTTPS server |
| RDKit.js | From `lib` | From jsDelivr |
| Certificate | Made on the machine, trusted by `dev.ps1 -Register` | The server's own |
| Manifest | `manifest.xml` | A copy, with other addresses and another ID |
| Changes reach Excel | When the page is loaded again | Only when another version is installed: each version has a folder of its own |

The two IDs differ so that Excel takes them for two add-ins. RDKit.js is not in the
repository: `setup.ps1` downloads a fixed version and checks its hash.


Compared with the desktop add-ins
---------------------------------

| | RDKit-Web | CDK-Excel and RDKit-Excel |
|---|---|---|
| Toolkit runs in | A Web Worker, as WebAssembly | A process of its own |
| Talks to it by | Messages between threads | JSON over a pipe |
| Installed | A manifest | The toolkit and its runtime |
| Function list | Written by hand, tested | Generated from the worker |
| Remembers | Descriptors of 5,000 molecules | Every answer, up to 128 MB |
| Structures | Cell values | Pictures over the cells |
| Without a connection | Works once loaded; starting it needs the server | Works |


Where things are
----------------

| To understand | Read |
|---|---|
| Arguments, errors, starting the worker | `src/functions.js` |
| What is asked of RDKit.js | `src/worker.js` |
| The similarities | `src/similarity.js` |
| The task pane | `taskpane.html`, `src/taskpane.js` |
| What Excel is told | `manifest.xml`, `functions.json` |
| The comparison with RDKit-Excel | `checks/expect.py`, `checks/checks.js` |
| What is uploaded and handed out | `publish.ps1`, `.github/workflows/web-addin.yml`, `handout/` |
