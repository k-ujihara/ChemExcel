How ChemExcel works
===================

English | [日本語](Architecture.ja.md)

Two Excel add-ins, CDK-Excel and RDKit-Excel, that put a chemistry toolkit into
worksheet functions. This describes how they are put together and why. For what
the functions do, see [CDK-Functions.md](CDK-Functions.md) and
[RDKit-Functions.md](RDKit-Functions.md). The web add-in is built in another way, described in
[RDKit-Web/Architecture.md](RDKit-Web/Architecture.md).


The shape of it
---------------

Neither toolkit can be called from .NET. CDK is a Java library and RDKit is a
Python one, and Excel add-ins are .NET. So each toolkit runs in its own process
and is spoken to over a pipe.

```mermaid
flowchart LR
    subgraph excel["EXCEL.EXE"]
        direction TB
        sheet["Worksheet<br/>=CDK_XLogP A1"]
        xll["CDK-Excel.xll<br/>worksheet functions"]
        vsto["CDK-ExcelAddIn<br/>ribbon, drawing, SD import"]
        sheet --> xll
        sheet -.-> vsto
    end

    subgraph w1["java.exe"]
        cdk1["CDK 2.14.1<br/>OPSIN"]
    end
    subgraph w2["java.exe"]
        cdk2["CDK 2.14.1<br/>OPSIN"]
    end

    xll <-->|"JSON over a pipe"| cdk1
    vsto <-->|"JSON over a pipe"| cdk2

    style excel fill:#e8f0fe,stroke:#4169aa
    style w1 fill:#fdf0e3,stroke:#c78a3b
    style w2 fill:#fdf0e3,stroke:#c78a3b
```

RDKit-Excel is the same picture with `python.exe` and RDKit in place of
`java.exe` and CDK. The two add-ins install and run side by side, each with its
own worker, so a sheet can use both.

### Why a separate process

Three reasons, in the order they mattered:

- **A crash stays in the worker.** Both toolkits reach native code — InChI, the
  RDKit C++ core. A fault there inside `EXCEL.EXE` takes the workbook with it.
  Out of process, the worker dies and the next call starts a new one.
- **Nothing is installed.** The add-in brings its own Java and its own Python.
  Nothing on the machine is touched, and nothing on the machine can break it.
- **.NET cannot load them anyway.** Bridging to a JVM or a CPython interpreter
  in-process is a dependency in itself, and a worse one than a pipe.

The cost is a process launch and a round trip per call. Both are small enough to
measure rather than argue about, and the numbers are at the end.


The two halves of one add-in
----------------------------

An add-in is two components that Excel loads differently:

| | What it is | What it does |
|---|---|---|
| `CDK-Excel.xll` | Excel-DNA add-in | The worksheet functions |
| `CDK-ExcelAddIn` | VSTO add-in | The ribbon, structure drawing, SD file import |

The VSTO half registers the XLL when it starts, so one entry in Excel's add-in
list turns both on and off together.

**Each half holds its own worker.** Using the ribbon and the worksheet functions
in one session therefore runs two `java.exe`, not one. That is measured, not
assumed. These are the workers of CDK-Excel that were running, leaving out any other
Java on the machine:

```
Excel open          0
after a formula     1    the XLL's worker
after drawing       2    the ribbon's worker as well
after Excel quits   0    both gone
```

That is a hundred megabytes or so spent to keep the two halves independent, so that
a worker dying under the ribbon does not disturb a column of formulas.


One call, start to finish
-------------------------

```mermaid
sequenceDiagram
    participant S as Worksheet
    participant X as CDK-Excel.xll
    participant C as ResultCache
    participant W as java.exe

    S->>X: CDK_XLogP("CCO")
    X->>C: seen this before?
    alt remembered
        C-->>X: -0.076
    else new
        X->>W: one line of JSON: id, function, arguments
        W->>W: parse the molecule, compute
        W-->>X: one line of JSON: id, ok, value
        X->>C: remember it
    end
    X-->>S: -0.076
```

```
-> {"id":7,"fn":"CDK_XLogP","args":["CCO"]}
<- {"id":7,"ok":true,"value":-0.07600000000000001}
```

One line of JSON per request, one per reply, over standard input and output.
The protocol has a version number, checked when the worker starts; a worker that
answers with a different one is refused rather than half-understood.

A reply is either `{"ok":true,"value":...}` or `{"ok":false,"error":"..."}`.
`value` may be `null`, which means *this function has no answer for this input* —
the cell shows `#N/A`, not zero. An error becomes `#VALUE!`, and the message is
kept for `CDK_Diagnostics`.

### The cache earns its keep

Excel recalculates a whole column when anything it depends on changes. A
descriptor over a few thousand molecules is far too slow to repeat, so every
answer is remembered against its function and arguments. The second calculation
of a sheet costs nothing.

Not every answer stays useful. When a molecule in a cell is edited, or a formula
is changed or deleted, no cell asks for the old answer any more, but nothing tells
the cache so. What it can see is when each answer was last used. The answers a
sheet still needs are used again whenever their cells are recalculated; one that
has not been used for a long time is less likely to be needed. So when room has to
be made, the oldest answers are the ones to give up first.

How much it keeps is counted in bytes, because answers differ in size:

| What is remembered | Key | Value | One entry |
|---|---|---|---|
| `CDK_MolecularWeight` of a SMILES | 118 B | 38 B | 156 B |
| `CDK_Generate3D` of a SMILES | 108 B | 6.2 KB | 6.4 KB |
| `RDKit_WHIM` of a MOL block | 5.7 KB | 1.6 KB | 7.3 KB |
| `RDKit_MMFFOptimize` of a MOL block | 5.7 KB | 5.6 KB | 11.3 KB |

The budget is **128 MB** — about 800,000 plain descriptor answers, or about 11,000
geometries.

When it is reached, the answers used longest ago go, one at a time, until it
fits again:

```mermaid
flowchart LR
    new["a new answer"] --> front

    subgraph lru["newest on the left, used longest ago on the right"]
        direction LR
        front["kept"] --- mid["kept"] --- back["kept"] --- edge["over budget"]
    end

    edge --> gone["dropped"]

    style new fill:#e8f0fe,stroke:#4169aa
    style gone fill:#fce8e6,stroke:#c5534a
    style lru fill:#eef7e8,stroke:#6b9a4b
```

Using an answer makes it recent again, so what a sheet is working with stays and
what it has left behind goes. An answer larger than the whole budget is not kept
at all: it would push out everything else and then itself.

`CDK_Diagnostics()` says where it stands — how many answers, how much of the
budget, and how many have been dropped to stay inside it.

The worker call happens with the lock released. It takes a round trip at best
and seconds at worst, and no other cell should wait behind it; two threads may
therefore work out the same answer at once, which costs one calculation where
holding the lock would cost the whole recalculation.

### Why 128 MB

The budget has to hold the answers in use now, not every answer there has ever
been. A column of 10,000 cells fits in 128 MB even when every cell is a geometry,
and what is dropped beyond that is what has gone unused the longest. Whether a
dropped answer will be asked for again cannot be known; if it is, it is calculated
again. More room might avoid some of that, at the price of more memory.

It is also in proportion to what is already being spent, all measured on one
machine with both add-ins loaded:

| | |
|---|---|
| EXCEL.EXE, empty workbook | 326 MB |
| EXCEL.EXE, 40,000 formulas calculated | 355 MB |
| CDK worker, freshly started | 60 MB |
| CDK worker, after 2,000 calls | 121 MB |
| RDKit worker | 52 MB |
| **Cache budget, per add-in** | **128 MB** |

With both add-ins and both their halves in use, that is 326 MB of Excel, some
290 MB of workers, and at most 256 MB of cache. Sixteen megabytes would be too
little: it holds 1,400 geometries, so a longer column would lose answers it still
needs.

It is a ceiling, not a reservation. It starts at nothing and grows only as it is
used: the 40,000-formula sheet above was holding 10.7 KB.

That 64-bit Excel has room is permission, not a reason. The budget is the same in a
32-bit Excel, which has only a few gigabytes of addresses for everything it does:
with both add-ins in use, the caches may take up to 256 MB of them.

### What the cache saves a cell

What a person waits for is cells. A cell whose answer is remembered saves one
whole call to the worker each time it is recalculated, so the saving is the time
that call takes:

| | Saved per cell | Over 10,000 cells | One entry | Cells that fit in 128 MB |
|---|---|---|---|---|
| `CDK_Generate3D` | **97.7 ms** | 16 min | 6.4 KB | 20,000 |
| `RDKit_MMFFOptimize` | 24.1 ms | 4 min | 11.3 KB | 11,000 |
| `CDK_InChI` | 5.8 ms | 58 s | 300 B | 450,000 |
| `CDK_XLogP` | 3.4 ms | 34 s | 160 B | 840,000 |
| `RDKit_WHIM` | 3.3 ms | 33 s | 7.3 KB | 18,000 |
| `CDK_MolecularWeight` | 0.9 ms | 9 s | 156 B | 860,000 |

The time of one call is measured; the rest is worked out from it and from the
size of an entry, for cells that all hold different molecules and are calculated
one after another.

The geometries are what the cache is for. Recalculating a column of 10,000 of
them would take minutes, and remembered they cost nothing. Even the cheapest
function in the table saves nine seconds over such a column.

These savings are for answers that are asked for again. An old answer that no cell
uses saves nothing, however long it took to work out, which is why the cache goes
by when an answer was last used and not by what it cost.

That is a likelihood, not a certainty. A sheet that uses more than 128 MB of
answers at once drops some it still needs, and those cells are calculated again
the next time. The sheet is still correct, only slower, and `CDK_Diagnostics()`
shows how many answers have been dropped.


How a function gets into Excel
------------------------------

No worksheet function is written out in C#. The worker is the only place a
function is declared, and the rest follows from that at build time.

```mermaid
flowchart TB
    src["CdkFunctions.java<br/><i>registry.add CDK_XLogP ...</i>"]
    build["setup.ps1<br/>builds the worker, then asks it:<br/>what do you offer?"]
    json["functions.json<br/><i>name, description,<br/>argument names</i>"]
    dll["CDK-Excel.xll<br/><i>functions.json embedded</i>"]
    reg["FunctionRegistrar<br/>at startup"]
    cell["=CDK_XLogP A1<br/>with its tooltip"]

    src --> build --> json --> dll --> reg --> cell

    style src fill:#fdf0e3,stroke:#c78a3b
    style json fill:#eef7e8,stroke:#6b9a4b
    style cell fill:#e8f0fe,stroke:#4169aa
```

Adding a function to the worker is all it takes to get it into Excel, with its
description and the names of its arguments. Nothing can drift out of step,
because there is only one list and everything else is generated from it. The
same manifest is what [CDK-Functions.md](CDK-Functions.md) is generated from, so
the documentation cannot claim a function that is not registered either.

The ceiling is eight arguments; a function declaring more is skipped with a note
rather than registered wrongly.


When things go wrong
--------------------

```mermaid
flowchart TB
    request["a call arrives"]
    running{"worker<br/>running?"}
    start["start it<br/>~1 s"]
    ask["ask it"]
    ok{"did it<br/>answer?"}
    value["the value"]
    dead["note what happened,<br/>drop the process"]
    na["an error in the cell"]

    request --> running
    running -->|no| start --> ask
    running -->|yes| ask
    ask --> ok
    ok -->|yes| value
    ok -->|no| dead --> na

    style value fill:#eef7e8,stroke:#6b9a4b
    style na fill:#fce8e6,stroke:#c5534a
```

A worker that dies is not restarted eagerly; the next call starts a new one. The same
happens to one that is ended because a worksheet function ran out of time. A
worksheet recovers by recalculating, which is a thing people already know how to
do.

`CDK_Diagnostics()` and `RDKit_Diagnostics()` report how many functions are
registered, which toolkit version is answering, whether it is running, and the
last thing that went wrong. It is the first thing to look at.

### Nothing is left behind

A worker holds fifty to a hundred megabytes. Asking it to stop when the add-in unloads is
not enough: Excel does not always unload an add-in before exiting, and an Excel
that crashes unloads nothing. Every worker is put in a Windows **job object**
tied to Excel's own process, so when Excel ends — however it ends — the workers
end with it. Asking politely still comes first; the job object catches the rest.


What ships
----------

Each add-in carries its own runtime, built by the worker's `setup.ps1`. Visual
Studio runs that script when the worker is missing or out of date.

```mermaid
flowchart LR
    subgraph cdkw["CDK-Worker/dist - 78 MB"]
        direction TB
        a["jre/ - 50 MB<br/><i>trimmed with jlink</i>"]
        b["lib/ - 28 MB<br/><i>CDK, OPSIN, Gson</i>"]
        c["cdk-worker.jar"]
        d["functions.json"]
    end
    subgraph rdkw["RDKit-Worker/dist - 160 MB"]
        direction TB
        e["python/ - 160 MB<br/><i>embeddable Python,<br/>RDKit, openclatura,<br/>NumPy, Pillow</i>"]
        f["rdkit_worker.py"]
        g["functions.json"]
    end

    style cdkw fill:#fdf0e3,stroke:#c78a3b
    style rdkw fill:#eef7e8,stroke:#6b9a4b
```

The Java runtime is cut down with `jlink` to the modules CDK, OPSIN and
jna-inchi actually use. The Python is the embeddable distribution with its
`._pth` edited so it cannot see any other Python on the machine. Neither is
installed: both are downloaded into the worker project and copied beside the
add-in.

Two MSIs are built with WiX, and can be installed together. Each serves a 64-bit
and a 32-bit Excel: it holds an `.xll` for each, of which the add-in loads the one
that fits, and it registers the add-in where each of them looks. The worker is a
process of its own, so it is 64-bit either way, which is why Windows has to be.

The same code finds the worker whether it was installed or built: next to the
add-in when installed, in the worker project's `dist` when running from a
working copy.


Where things are
----------------

```
CDK-Worker/        Java: the toolkit, the function list, the trimmed JRE
RDKit-Worker/      Python: the same for RDKit
CDK-Excel/         the XLL: worksheet functions
CDK-ExcelAddIn/    the VSTO add-in: ribbon, drawing, SD import
CDK-Setup/         the MSI
Shared/            everything both add-ins use
  Worker/            talking to a worker, the cache, the job object
  ExcelDna/          registration, value conversion, spilling
  AddIn/             the ribbon's behaviour, settings, drawing
tools/             downloads, build targets, the documentation generator
```

`Shared/` is where to start. Both add-ins are the same program with a different
worker behind them, so the halves that differ are a few dozen lines each.

| To understand | Read |
|---|---|
| The pipe, and the protocol | `Shared/Worker/WorkerClient.cs` |
| How functions are registered | `Shared/ExcelDna/FunctionRegistrar.cs` |
| What a worker returns, and how a cell shows it | `Shared/ExcelDna/ToolkitAddIn.cs` |
| Why nothing is left running | `Shared/Worker/WorkerJob.cs` |
| Spreading a JSON list over cells | `Shared/ExcelDna/Spill.cs` |
| The function list itself | `CDK-Worker/src/main/java/chemexcel/worker/CdkFunctions.java`, `RDKit-Worker/rdkit_worker.py` |


What it costs
-------------

Measured on this machine, worker side only — Excel's own overhead is on top.

| | CDK | RDKit |
|---|---|---|
| Start, to the point of answering | 1.1 s | 0.7 s |
| Simple descriptor, one molecule | ~3,000/s | ~5,600/s |
| Memory, freshly started | 60 MB | 52 MB |
| Memory, after 2,000 calls | 121 MB | 53 MB |
| Bundle on disk | 78 MB | 153 MB |

The JVM growing to 121 MB is its heap taking the room it is allowed rather than
a leak; Python stays where it started.

The start happens once per worker per Excel session, on the first call. After
that a round trip is a fraction of a millisecond and the cache removes most of
them anyway. What is slow is the chemistry, not the pipe: a 3D embedding is
hundreds of milliseconds and a force field optimisation more, and those are
reported as such in the function reference.
