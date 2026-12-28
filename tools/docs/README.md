Generating the function reference
=================================

`CDK-Functions.md` and `RDKit-Functions.md` are generated, not written. They come
from each worker's own manifest and from calling every function it declares, so
they cannot claim a function that is not registered or describe one wrongly.

Run both workers' `setup.ps1` first, so that `dist/` is current, then from the
repository root:

```
RDKit-Worker\dist\python\python.exe -I tools\docs\RunDocs.py CDK
move doc.part.json tools\docs\cdk.json
RDKit-Worker\dist\python\python.exe -I tools\docs\RunDocs.py RDKit
move doc.part.json tools\docs\rdkit.json
RDKit-Worker\dist\python\python.exe -I tools\docs\Emit.py tools\docs
```

The embedded Python is used for all three because it is the one Python the
repository is sure to have.

- `RunDocs.py` asks one worker every question and saves the answers.
- `GenDocs.py` holds the grouping rules and the sample arguments.
- `Emit.py` writes the two markdown files.

A new function appears in the tables on its own. It lands in **Everything else**
unless a rule in `GenDocs.py` claims it, and a function that needs more than a
molecule needs an entry in that file's `EXTRA` or it will show `#VALUE!`. Both
generated files should have no `#VALUE!` in them.
