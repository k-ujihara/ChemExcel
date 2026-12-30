# MIT License
#
# Copyright (c) 2018-2026 Kazuya Ujihara
#
# Permission is hereby granted, free of charge, to any person obtaining a copy
# of this software and associated documentation files (the "Software"), to deal
# in the Software without restriction, including without limitation the rights
# to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
# copies of the Software, and to permit persons to whom the Software is
# furnished to do so, subject to the following conditions:
#
# The above copyright notice and this permission notice shall be included in all
# copies or substantial portions of the Software.
#
# THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
# IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
# FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
# AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
# LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
# OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
# SOFTWARE.

"""The RDKit worker of RDKit-Excel.

Every RDKit function the add-in offers is defined here: its worksheet name, the text
Excel shows for it, and the RDKit call behind it. The add-in learns the list from the
manifest this file can dump, so nothing has to be declared twice.

It speaks line-delimited JSON on its standard input and output -- one request and one
response per line, the same protocol as the CDK worker (see ``Protocol.java``)::

    --> {"id": 7, "fn": "RDKit_MolLogP", "args": ["c1ccccc1C"]}
    <-- {"id": 7, "ok": true, "value": 2.6155}
    <-- {"id": 7, "ok": false, "error": "..."}

Run it with ``--manifest`` to print the function list instead of serving.
"""

import sys

# RDKit writes to standard output; that would corrupt the protocol, so the real
# stdout is taken away before RDKit is imported.
_PROTOCOL_OUT = sys.stdout
sys.stdout = sys.stderr

import json  # noqa: E402
import os  # noqa: E402
import re  # noqa: E402
from collections import OrderedDict  # noqa: E402

import rdkit  # noqa: E402
from rdkit import Chem, DataStructs, RDLogger  # noqa: E402
from rdkit.Chem import (  # noqa: E402
    AllChem,
    Crippen,
    Descriptors,
    FilterCatalog,
    QED,
    rdChemReactions,
    rdDistGeom,
    rdFingerprintGenerator,
    rdMolDescriptors,
    rdmolops,
)
from rdkit.Chem.Draw import rdMolDraw2D  # noqa: E402
from rdkit.Chem.MolStandardize import rdMolStandardize  # noqa: E402
from rdkit.Chem.Scaffolds import MurckoScaffold  # noqa: E402
from rdkit.Chem.SaltRemover import SaltRemover  # noqa: E402

#: Incompatible changes to the wire format bump this; the client refuses a mismatch.
PROTOCOL_VERSION = 1

#: How many parsed molecules to keep. A sheet of this many cells reparses nothing.
CACHE_SIZE = 20000

RDLogger.DisableLog("rdApp.info")


class WorkerError(Exception):
    """A refusal meant for the person at the worksheet, such as unreadable input.

    Its message is sent as it is; unexpected failures are reported with their type.
    """


# ----------------------------------------------------------------------
# The function table
# ----------------------------------------------------------------------

_FUNCTIONS = OrderedDict()


def _parameter(name, description, optional=False):
    return {"name": name, "description": description, "optional": optional}


def MOLECULE():
    return _parameter("molecule_ident", "SMILES, InChI or MOL block of the molecule.")


def worksheet(name, description, *parameters):
    """Registers a function the worksheet can call."""

    def register(function):
        if name in _FUNCTIONS:
            raise RuntimeError("Function '%s' is registered twice." % name)
        _FUNCTIONS[name] = {
            "name": name,
            "description": description,
            "parameters": list(parameters),
            "hidden": False,
            "call": function,
        }
        return function

    return register


def internal(name):
    """Registers a function the add-in calls but the worksheet does not see."""

    def register(function):
        _FUNCTIONS[name] = {
            "name": name,
            "description": "",
            "parameters": [],
            "hidden": True,
            "call": function,
        }
        return function

    return register


class Args(object):
    """The arguments of one call, with the conversions the functions need."""

    __slots__ = ("values",)

    def __init__(self, values):
        self.values = values

    def is_missing(self, index):
        if index >= len(self.values):
            return True
        value = self.values[index]
        return value is None or value == ""

    def text(self, index, fallback=None):
        if self.is_missing(index):
            if fallback is None:
                raise WorkerError("Argument %d is required." % (index + 1))
            return fallback
        value = self.values[index]
        return value if isinstance(value, str) else str(value)

    def number(self, index, fallback):
        if self.is_missing(index):
            return fallback
        try:
            return float(self.values[index])
        except (TypeError, ValueError):
            return fallback

    def integer(self, index, fallback):
        return int(self.number(index, fallback))

    def flag(self, index, fallback):
        if self.is_missing(index):
            return fallback
        value = self.values[index]
        if isinstance(value, str):
            return value.strip().lower() in ("true", "1", "yes")
        return bool(value)


# ----------------------------------------------------------------------
# Reading molecules
# ----------------------------------------------------------------------

_CACHE = OrderedDict()

#: Stands for "this text is not a molecule", so failures are cached too.
_NOT_A_MOLECULE = object()

#: Which notation a molecule was read from, kept so results can go back the same way.
_SOURCE = {}


def _read(text):
    """The molecule the text stands for, or None."""
    multiline = "\n" in text or "\r" in text

    if not multiline:
        molecule = Chem.MolFromSmiles(text)
        if molecule is not None:
            return molecule, "SMILES"
        if text.startswith("InChI="):
            molecule = Chem.MolFromInchi(text)
            if molecule is not None:
                return molecule, "InChI"

    molecule = Chem.MolFromMolBlock(text)
    if molecule is not None:
        try:
            Chem.AssignStereochemistryFrom3D(molecule)
        except Exception:
            # A 2D MOL block has nothing to assign from; the molecule is still good.
            pass
        return molecule, "MolBlock"
    return None, None


def parse_shared(text):
    """The molecule the text stands for, or None. Shared: do not modify the result."""
    if text is None:
        return None
    cached = _CACHE.get(text)
    if cached is None:
        molecule, notation = _read(text)
        cached = _NOT_A_MOLECULE if molecule is None else molecule
        if molecule is not None:
            molecule.SetProp("_source", notation)
        _CACHE[text] = cached
        if len(_CACHE) > CACHE_SIZE:
            _CACHE.popitem(last=False)
    else:
        _CACHE.move_to_end(text)
    return None if cached is _NOT_A_MOLECULE else cached


def parse_required(text):
    """A private copy of the molecule the text stands for."""
    molecule = parse_shared(text)
    if molecule is None:
        short = text.replace("\n", " ").replace("\r", " ")
        if len(short) > 40:
            short = short[:40] + "..."
        raise WorkerError("Cannot read '%s' as a molecule." % short)
    return Chem.Mol(molecule)


def parse_smarts(text):
    query = _SMARTS_CACHE.get(text)
    if query is None:
        query = Chem.MolFromSmarts(text)
        if query is None:
            raise WorkerError("Cannot read '%s' as SMARTS." % text)
        _SMARTS_CACHE[text] = query
    return query


_SMARTS_CACHE = {}


def to_ident(molecule, notation=None):
    """The text to put back in a cell, in the notation the molecule was read from."""
    if notation is None:
        notation = molecule.GetProp("_source") if molecule.HasProp("_source") else "SMILES"
    if notation == "InChI":
        return Chem.MolToInchi(molecule)
    if notation == "MolBlock":
        return Chem.MolToMolBlock(molecule)
    return Chem.MolToSmiles(molecule)


def is_reaction_smiles(text):
    return ">" in text.split(" ")[0]


# ----------------------------------------------------------------------
# Turning results into something a cell can hold
# ----------------------------------------------------------------------


def to_bit_string(fingerprint):
    """A fingerprint as the string of '0' and '1' that goes in a cell."""
    return DataStructs.BitVectToText(fingerprint)


def to_sparse_json(vector):
    """A count fingerprint, in the JSON the worksheet has always shown."""
    nonzero = vector.GetNonzeroElements()
    body = ",".join("%d:%d" % (key, value) for key, value in nonzero.items())
    return '{"size":%d,"nonzero":{%s}}' % (vector.GetLength(), body)


def from_sparse_json(text):
    """Reads back what :func:`to_sparse_json` wrote."""
    try:
        parsed = json.loads(text)
        size = int(parsed["size"])
        nonzero = parsed["nonzero"]
    except Exception:
        raise WorkerError("This is not a count fingerprint.")
    vector = DataStructs.LongSparseIntVect(size if size > 0 else (1 << 62))
    for key, value in nonzero.items():
        vector[int(key)] = int(value)
    return vector


def to_bit_vector(text):
    """Reads a fingerprint of '0' and '1' back into an RDKit bit vector."""
    if not text or any(c not in "01" for c in text):
        return None
    return DataStructs.CreateFromBitString(text)


# ----------------------------------------------------------------------
# Descriptors
# ----------------------------------------------------------------------


def descriptor(name, description, compute):
    """Registers a function of one molecule."""

    @worksheet("RDKit_" + name, description, MOLECULE())
    def call(args, _compute=compute):
        return _compute(parse_required(args.text(0)))

    return call


def _register_descriptors():
    numbers = [
        ("Chi0n", "Returns Chi0n.", rdMolDescriptors.CalcChi0n),
        ("Chi0v", "Returns Chi0v.", rdMolDescriptors.CalcChi0v),
        ("Chi1n", "Returns Chi1n.", rdMolDescriptors.CalcChi1n),
        ("Chi1v", "Returns Chi1v.", rdMolDescriptors.CalcChi1v),
        ("Chi2n", "Returns Chi2n.", rdMolDescriptors.CalcChi2n),
        ("Chi2v", "Returns Chi2v.", rdMolDescriptors.CalcChi2v),
        ("Chi3n", "Returns Chi3n.", rdMolDescriptors.CalcChi3n),
        ("Chi3v", "Returns Chi3v.", rdMolDescriptors.CalcChi3v),
        ("Chi4n", "Returns Chi4n.", rdMolDescriptors.CalcChi4n),
        ("Chi4v", "Returns Chi4v.", rdMolDescriptors.CalcChi4v),
        ("Kappa1", "Returns Kappa1.", rdMolDescriptors.CalcKappa1),
        ("Kappa2", "Returns Kappa2.", rdMolDescriptors.CalcKappa2),
        ("Kappa3", "Returns Kappa3.", rdMolDescriptors.CalcKappa3),
        ("LabuteASA", "Returns the Labute approximate surface area.",
         rdMolDescriptors.CalcLabuteASA),
        ("MolLogP", "Returns the Crippen logP.", Crippen.MolLogP),
        ("MolMR", "Returns the Crippen molar refractivity.", Crippen.MolMR),
        ("MolWt", "Returns the average molecular weight.", Descriptors.MolWt),
        ("ExactMolWt", "Returns the exact molecular weight.", rdMolDescriptors.CalcExactMolWt),
        ("FractionCSP3", "Returns the fraction of sp3 carbons.",
         rdMolDescriptors.CalcFractionCSP3),
        ("HallKierAlpha", "Returns the Hall-Kier alpha.", rdMolDescriptors.CalcHallKierAlpha),
        ("NumLipinskiHBA", "Returns the number of Lipinski hydrogen bond acceptors.",
         rdMolDescriptors.CalcNumLipinskiHBA),
        ("NumLipinskiHBD", "Returns the number of Lipinski hydrogen bond donors.",
         rdMolDescriptors.CalcNumLipinskiHBD),
        ("NumAliphaticCarbocycles", "Returns the number of aliphatic carbocycles.",
         rdMolDescriptors.CalcNumAliphaticCarbocycles),
        ("NumAliphaticHeterocycles", "Returns the number of aliphatic heterocycles.",
         rdMolDescriptors.CalcNumAliphaticHeterocycles),
        ("NumAliphaticRings", "Returns the number of aliphatic rings.",
         rdMolDescriptors.CalcNumAliphaticRings),
        ("NumAmideBonds", "Returns the number of amide bonds.",
         rdMolDescriptors.CalcNumAmideBonds),
        ("NumAromaticCarbocycles", "Returns the number of aromatic carbocycles.",
         rdMolDescriptors.CalcNumAromaticCarbocycles),
        ("NumAromaticHeterocycles", "Returns the number of aromatic heterocycles.",
         rdMolDescriptors.CalcNumAromaticHeterocycles),
        ("NumAromaticRings", "Returns the number of aromatic rings.",
         rdMolDescriptors.CalcNumAromaticRings),
        ("NumBridgeheadAtoms", "Returns the number of bridgehead atoms.",
         rdMolDescriptors.CalcNumBridgeheadAtoms),
        ("NumHBA", "Returns the number of hydrogen bond acceptors.",
         rdMolDescriptors.CalcNumHBA),
        ("NumHBD", "Returns the number of hydrogen bond donors.",
         rdMolDescriptors.CalcNumHBD),
        ("TPSA", "Returns the topological polar surface area.", rdMolDescriptors.CalcTPSA),
        ("NumRotatableBonds", "Returns the number of rotatable bonds.",
         rdMolDescriptors.CalcNumRotatableBonds),
        ("NumHeteroatoms", "Returns the number of heteroatoms.",
         rdMolDescriptors.CalcNumHeteroatoms),
        ("NumHeterocycles", "Returns the number of heterocycles.",
         rdMolDescriptors.CalcNumHeterocycles),
        ("NumRings", "Returns the number of rings.", rdMolDescriptors.CalcNumRings),
        ("NumSaturatedCarbocycles", "Returns the number of saturated carbocycles.",
         rdMolDescriptors.CalcNumSaturatedCarbocycles),
        ("NumSaturatedHeterocycles", "Returns the number of saturated heterocycles.",
         rdMolDescriptors.CalcNumSaturatedHeterocycles),
        ("NumSaturatedRings", "Returns the number of saturated rings.",
         rdMolDescriptors.CalcNumSaturatedRings),
        ("NumSpiroAtoms", "Returns the number of spiro atoms.",
         rdMolDescriptors.CalcNumSpiroAtoms),
        ("NumAtomStereoCenters", "Returns the number of atom stereocentres.",
         rdMolDescriptors.CalcNumAtomStereoCenters),
        ("NumUnspecifiedAtomStereoCenters",
         "Returns the number of unspecified atom stereocentres.",
         rdMolDescriptors.CalcNumUnspecifiedAtomStereoCenters),
        ("FormalCharge", "Returns the net formal charge.", Chem.GetFormalCharge),
        ("NumAtoms", "Returns the number of atoms.", lambda m: m.GetNumAtoms()),
        ("NumBonds", "Returns the number of bonds.", lambda m: m.GetNumBonds()),
        ("NumHeavyAtoms", "Returns the number of heavy atoms.", lambda m: m.GetNumHeavyAtoms()),
        ("QED", "Returns the quantitative estimate of drug-likeness.", QED.qed),
    ]
    for name, description, compute in numbers:
        descriptor(name, description, lambda m, f=compute: float(f(m)))

    texts = [
        ("MolFormula", "Returns the molecular formula.", rdMolDescriptors.CalcMolFormula),
        ("CXSmiles", "Returns the CXSMILES.", Chem.MolToCXSmiles),
        ("InchiKey", "Returns the InChIKey.", Chem.MolToInchiKey),
        ("MolBlock", "Returns the MOL block.", Chem.MolToMolBlock),
        ("PDBBlock", "Returns the PDB block.", Chem.MolToPDBBlock),
        ("TPLBlock", "Returns the TPL block.", Chem.MolToTPLBlock),
        ("XYZBlock", "Returns the XYZ block.", Chem.MolToXYZBlock),
    ]
    for name, description, compute in texts:
        descriptor(name, description, compute)


_register_descriptors()


def _description_of(name, compute):
    """A line of help for a descriptor RDKit names but does not explain well."""
    doc = (getattr(compute, "__doc__", "") or "").strip()
    first = doc.split("\n")[0].strip() if doc else ""
    # Some of these carry their C++ signature instead of a description, and some
    # carry nothing at all. Neither is worth showing in Excel's formula help.
    if not first or "->" in first or "(Mol)" in first:
        return "Returns %s." % name
    if len(first) > 160:
        first = first[:157].rstrip() + "..."
    return first if first.endswith(".") else first + "."


def _register_remaining_descriptors():
    """Registers every descriptor in RDKit's own list that is not offered already.

    RDKit keeps one list of the descriptors it considers standard, and the block
    above names only a fraction of it by hand. The rest -- the VSA families, the
    fr_ counts of functional groups, Balaban's J and the others -- are worth just
    as much in a worksheet, and there is no reason to retype them: the list is
    the specification, so it is read rather than copied.

    A descriptor that cannot answer for a molecule returns NaN, which reaches the
    cell as #N/A. That is the right answer, not a failure: BCUT2D wants partial
    charges, and there are none for the sodium in a sodium salt.
    """
    taken = set(name.lower() for name in _FUNCTIONS)
    for name, compute in Descriptors._descList:
        worksheet_name = "RDKit_" + name
        if worksheet_name.lower() in taken:
            continue
        taken.add(worksheet_name.lower())
        descriptor(name, _description_of(name, compute),
                   lambda m, f=compute: float(f(m)))


_register_remaining_descriptors()


# ----------------------------------------------------------------------
# Descriptors that need coordinates
# ----------------------------------------------------------------------
#
# These do not come from the sweep above, because Descriptors._descList holds
# only the two-dimensional ones. They live in rdMolDescriptors instead, and
# without this they were the one part of RDKit the add-in could not reach at
# all. Pass them a MOL block with coordinates -- RDKit_EmbedMolecule makes one
# -- and they answer; pass a flat structure and they say so.
#
# AUTOCORR2D is here only because it sits with them in rdMolDescriptors. It
# needs no coordinates and is registered as an ordinary descriptor.


def parse_geometry(text):
    """The molecule with its hydrogens kept, for whatever reads a geometry.

    The ordinary parser drops explicit hydrogens, which is right for counting
    atoms and wrong here. A force field pushes on the hydrogens, and a 3D
    descriptor measures a shape they are part of, so a structure stripped of
    them settles differently and measures differently. The hydrogens are in the
    MOL block RDKit_EmbedMolecule writes; this is what keeps them.
    """
    if text is not None and ("V2000" in text or "V3000" in text):
        molecule = Chem.MolFromMolBlock(text, removeHs=False)
        if molecule is not None:
            return molecule
    return parse_required(text)


def _conformer_required(molecule):
    """The molecule, refused unless it carries coordinates."""
    if molecule.GetNumConformers() == 0:
        raise WorkerError(
            "This needs 3D coordinates, and the molecule has none. "
            "Build them with RDKit_EmbedMolecule first.")
    return molecule


def _one_or_all(values, args, index_at):
    """Every value, or the one asked for, counted from 1 as a worksheet counts."""
    wanted = args.integer(index_at, 0)
    if wanted == 0:
        return [float(v) for v in values]
    if wanted < 1 or wanted > len(values):
        raise WorkerError("This descriptor has %d values, so there is no value "
                          "number %d." % (len(values), wanted))
    return float(values[wanted - 1])


def descriptor_3d(name, description, compute, count):
    """Registers a descriptor of several values that needs coordinates.

    GETAWAY alone is 273 numbers. They all fit in a cell as JSON, but reading
    one out of that is work, so the second argument takes just the one.
    """

    @worksheet("RDKit_" + name,
               "%s Needs 3D coordinates; %d values." % (description, count),
               MOLECULE(),
               _parameter("index", "Which value to return, counted from 1. "
                                   "Leave it out for all of them.", True))
    def call(args, _compute=compute):
        molecule = _conformer_required(parse_geometry(args.text(0)))
        return _one_or_all(_compute(molecule), args, 1)

    return call


def descriptor_shape(name, description, compute):
    """Registers a single-valued descriptor that needs coordinates."""

    @worksheet("RDKit_" + name, "%s Needs 3D coordinates." % description, MOLECULE())
    def call(args, _compute=compute):
        return float(_compute(_conformer_required(parse_geometry(args.text(0)))))

    return call


def _register_3d_descriptors():
    for name, description, compute, count in [
        ("WHIM", "Returns the WHIM descriptors: size, shape, symmetry and atom "
                 "distribution, from the molecule's own axes.",
         rdMolDescriptors.CalcWHIM, 114),
        ("GETAWAY", "Returns the GETAWAY descriptors, from the molecular influence "
                    "matrix.", rdMolDescriptors.CalcGETAWAY, 273),
        ("MORSE", "Returns the 3D-MoRSE descriptors, the molecule's scattering "
                  "curve.", rdMolDescriptors.CalcMORSE, 224),
        ("RDF", "Returns the radial distribution function descriptors.",
         rdMolDescriptors.CalcRDF, 210),
        ("AUTOCORR3D", "Returns the 3D autocorrelation descriptors.",
         rdMolDescriptors.CalcAUTOCORR3D, 80),
    ]:
        descriptor_3d(name, description, compute, count)

    for name, description, compute in [
        ("PMI1", "Returns the first principal moment of inertia, the smallest.",
         rdMolDescriptors.CalcPMI1),
        ("PMI2", "Returns the second principal moment of inertia.",
         rdMolDescriptors.CalcPMI2),
        ("PMI3", "Returns the third principal moment of inertia, the largest.",
         rdMolDescriptors.CalcPMI3),
        ("NPR1", "Returns the first normalized principal moments ratio, PMI1/PMI3.",
         rdMolDescriptors.CalcNPR1),
        ("NPR2", "Returns the second normalized principal moments ratio, PMI2/PMI3.",
         rdMolDescriptors.CalcNPR2),
        ("RadiusOfGyration", "Returns the radius of gyration: how far the mass "
                             "spreads from the centre.",
         rdMolDescriptors.CalcRadiusOfGyration),
        ("Asphericity", "Returns the asphericity: 0 for a sphere, 1 for a line.",
         rdMolDescriptors.CalcAsphericity),
        ("Eccentricity", "Returns the eccentricity: 0 for a sphere, 1 for a line.",
         rdMolDescriptors.CalcEccentricity),
        ("SpherocityIndex", "Returns the spherocity index: 1 for a sphere.",
         rdMolDescriptors.CalcSpherocityIndex),
        ("InertialShapeFactor", "Returns the inertial shape factor, "
                                "PMI2 over PMI1 times PMI3.",
         rdMolDescriptors.CalcInertialShapeFactor),
        ("PBF", "Returns the plane of best fit: how far, on average, the atoms "
                "lie from the plane that fits them best.",
         rdMolDescriptors.CalcPBF),
    ]:
        descriptor_shape(name, description, compute)

    # Two dimensions, despite the company it keeps.
    @worksheet("RDKit_AUTOCORR2D",
               "Returns the 2D autocorrelation descriptors; 192 values.",
               MOLECULE(),
               _parameter("index", "Which value to return, counted from 1. "
                                   "Leave it out for all of them.", True))
    def _autocorr2d(args):
        return _one_or_all(
            rdMolDescriptors.CalcAUTOCORR2D(parse_required(args.text(0))), args, 1)


_register_3d_descriptors()


@worksheet("RDKit_ChiNn", "Returns the order-n Chi index over the simple graph.",
           MOLECULE(), _parameter("n", "The order of the index."))
def _chi_nn(args):
    return float(rdMolDescriptors.CalcChiNn(parse_required(args.text(0)), args.integer(1, 0)))


@worksheet("RDKit_ChiNv", "Returns the order-n valence Chi index.",
           MOLECULE(), _parameter("n", "The order of the index."))
def _chi_nv(args):
    return float(rdMolDescriptors.CalcChiNv(parse_required(args.text(0)), args.integer(1, 0)))


# ----------------------------------------------------------------------
# Fingerprints
# ----------------------------------------------------------------------


def _register_fingerprints():
    bit_vectors = [
        ("MACCSKeysFingerprint", "Returns the MACCS keys fingerprint.",
         rdMolDescriptors.GetMACCSKeysFingerprint),
        ("LayeredFingerprint", "Returns the layered fingerprint.", Chem.LayeredFingerprint),
        ("HashedAtomPairFingerprint", "Returns the hashed atom pair fingerprint.",
         rdMolDescriptors.GetHashedAtomPairFingerprintAsBitVect),
        ("HashedTopologicalTorsionFingerprint",
         "Returns the hashed topological torsion fingerprint.",
         rdMolDescriptors.GetHashedTopologicalTorsionFingerprintAsBitVect),
        ("PatternFingerprint", "Returns the pattern fingerprint.", Chem.PatternFingerprint),
        ("RDKFingerprint", "Returns the RDKit fingerprint.", Chem.RDKFingerprint),
    ]
    for name, description, compute in bit_vectors:
        descriptor(name, description, lambda m, f=compute: to_bit_string(f(m)))

    sparse = [
        ("AtomPairFingerprint", "Returns the atom pair fingerprint, as counts.",
         rdMolDescriptors.GetAtomPairFingerprint),
        ("TopologicalTorsionFingerprint",
         "Returns the topological torsion fingerprint, as counts.",
         rdMolDescriptors.GetTopologicalTorsionFingerprint),
    ]
    for name, description, compute in sparse:
        descriptor(name, description, lambda m, f=compute: to_sparse_json(f(m)))


_register_fingerprints()


@worksheet("RDKit_MorganFingerprint", "Returns the Morgan (circular) fingerprint.",
           MOLECULE(),
           _parameter("radius", "How far from each atom to look. Default 2.", True),
           _parameter("nBits", "The length of the fingerprint. Default 2048.", True))
def _morgan(args):
    molecule = parse_required(args.text(0))
    radius = args.integer(1, 2)
    bits = args.integer(2, 2048)
    if bits <= 0:
        bits = 2048
    generator = rdFingerprintGenerator.GetMorganGenerator(radius=radius, fpSize=bits)
    return to_bit_string(generator.GetFingerprint(molecule))


# ----------------------------------------------------------------------
# Similarity
# ----------------------------------------------------------------------


def _similarity(name, description, metric, sparse_metric=None):
    parameters = [
        _parameter("fingerprint1", "The first fingerprint, as RDKit_RDKFingerprint"
                                   " and the like return it."),
        _parameter("fingerprint2", "The second fingerprint."),
    ]

    @worksheet("RDKit_" + name, description, *parameters)
    def call(args, _metric=metric, _sparse=sparse_metric):
        first = to_bit_vector(args.text(0))
        second = to_bit_vector(args.text(1))
        if first is not None and second is not None:
            if first.GetNumBits() != second.GetNumBits():
                raise WorkerError("The two fingerprints have different lengths.")
            return float(_metric(first, second))
        if _sparse is None:
            raise WorkerError("Both arguments must be fingerprints of '0' and '1'.")
        return float(_sparse(from_sparse_json(args.text(0)), from_sparse_json(args.text(1))))

    return call


def _register_similarities():
    both = [
        ("TanimotoSimilarity", "Returns the Tanimoto similarity.",
         DataStructs.TanimotoSimilarity),
        ("DiceSimilarity", "Returns the Dice similarity.", DataStructs.DiceSimilarity),
    ]
    for name, description, metric in both:
        _similarity(name, description, metric, metric)

    bits_only = [
        ("CosineSimilarity", "Returns the cosine similarity.", DataStructs.CosineSimilarity),
        ("SokalSimilarity", "Returns the Sokal similarity.", DataStructs.SokalSimilarity),
        ("RusselSimilarity", "Returns the Russel similarity.", DataStructs.RusselSimilarity),
        ("AllBitSimilarity", "Returns the all-bit similarity.", DataStructs.AllBitSimilarity),
        ("KulczynskiSimilarity", "Returns the Kulczynski similarity.",
         DataStructs.KulczynskiSimilarity),
        ("McConnaugheySimilarity", "Returns the McConnaughey similarity.",
         DataStructs.McConnaugheySimilarity),
        ("AsymmetricSimilarity", "Returns the asymmetric similarity.",
         DataStructs.AsymmetricSimilarity),
        ("BraunBlanquetSimilarity", "Returns the Braun-Blanquet similarity.",
         DataStructs.BraunBlanquetSimilarity),
        ("OnBitSimilarity", "Returns the on-bit similarity.", DataStructs.OnBitSimilarity),
        ("RogotGoldbergSimilarity", "Returns the Rogot-Goldberg similarity.",
         DataStructs.RogotGoldbergSimilarity),
    ]
    for name, description, metric in bits_only:
        _similarity(name, description, metric)


_register_similarities()


@worksheet("RDKit_TverskySimilarity", "Returns the Tversky similarity.",
           _parameter("fingerprint1", "The first fingerprint."),
           _parameter("fingerprint2", "The second fingerprint."),
           _parameter("a", "The weight of the first fingerprint."),
           _parameter("b", "The weight of the second fingerprint."))
def _tversky(args):
    a = args.number(2, 0.5)
    b = args.number(3, 0.5)
    first = to_bit_vector(args.text(0))
    second = to_bit_vector(args.text(1))
    if first is not None and second is not None:
        if first.GetNumBits() != second.GetNumBits():
            raise WorkerError("The two fingerprints have different lengths.")
        return float(DataStructs.TverskySimilarity(first, second, a, b))
    return float(DataStructs.TverskySimilarity(
        from_sparse_json(args.text(0)), from_sparse_json(args.text(1)), a, b))


# ----------------------------------------------------------------------
# Writing molecules out
# ----------------------------------------------------------------------


@worksheet("RDKit_Smiles", "Returns the SMILES.",
           MOLECULE(),
           _parameter("isomericSmiles", "Keep stereochemistry. Default TRUE.", True),
           _parameter("kekuleSmiles", "Write Kekule form. Default FALSE.", True),
           _parameter("rootedAtAtom", "Start at this atom. Default -1, meaning anywhere.", True),
           _parameter("canonical", "Write the canonical SMILES. Default TRUE.", True),
           _parameter("allBondsExplicit", "Write every bond. Default FALSE.", True),
           _parameter("allHsExplicit", "Write every hydrogen count. Default FALSE.", True))
def _smiles(args):
    molecule = parse_required(args.text(0))
    kekulize = args.flag(2, False)
    if kekulize:
        Chem.Kekulize(molecule, clearAromaticFlags=True)
    return Chem.MolToSmiles(
        molecule,
        isomericSmiles=args.flag(1, True),
        kekuleSmiles=kekulize,
        rootedAtAtom=args.integer(3, -1),
        canonical=args.flag(4, True),
        allBondsExplicit=args.flag(5, False),
        allHsExplicit=args.flag(6, False),
    )


@worksheet("RDKit_Smarts", "Returns the SMARTS.",
           MOLECULE(),
           _parameter("isomericSmarts", "Keep stereochemistry. Default TRUE.", True))
def _smarts(args):
    return Chem.MolToSmarts(parse_required(args.text(0)), args.flag(1, True))


@worksheet("RDKit_InChI", "Returns the InChI.",
           MOLECULE(),
           _parameter("options", "InChI options, such as /FixedH.", True))
def _inchi(args):
    return Chem.MolToInchi(parse_required(args.text(0)), options=args.text(1, ""))


#: The ways a name may be spelled, by openclatura's own names for them.
_NAME_STYLES = ("iupac2013", "traditional")


@worksheet("Openclatura_IUPACName", "Returns the IUPAC name.",
           MOLECULE(),
           _parameter("style", "How to spell it: IUPAC2013 (the default) or TRADITIONAL, "
                               "which writes 2-butene for but-2-ene and mercapto for "
                               "sulfanyl.", True))
def _iupac_name(args):
    style = args.text(1, _NAME_STYLES[0]).strip().lower()
    if style not in _NAME_STYLES:
        raise WorkerError("'%s' is not a style of name. Use IUPAC2013 or TRADITIONAL."
                          % args.text(1))
    molecule = parse_required(args.text(0))

    # openclatura leaves these out of the name without a word, and the name would then
    # be that of another compound.
    for atom in molecule.GetAtoms():
        if atom.GetIsotope():
            raise WorkerError("The name would leave out the isotope labels. "
                              "RDKit_IsotopeParent removes them.")
        if atom.GetNumRadicalElectrons():
            raise WorkerError("A radical cannot be named.")

    # Loaded by the first name asked for: a sheet without one need not wait for it.
    import openclatura

    result = openclatura.name_mol(molecule, style=style)
    if result.error:
        raise WorkerError("This molecule cannot be named. %s" % result.error)
    return result.name or None


@worksheet("RDKit_AddHs", "Adds explicit hydrogens.", MOLECULE())
def _add_hs(args):
    molecule = parse_required(args.text(0))
    # Hydrogens left without places all sit at the origin, and a wedged bond drawn to
    # there turns the stereocentre over when the MOL block is read back.
    placed = Chem.AddHs(molecule, addCoords=molecule.GetNumConformers() > 0)
    return to_ident(placed, _notation_of(molecule))


@worksheet("RDKit_RemoveHs", "Removes explicit hydrogens.", MOLECULE())
def _remove_hs(args):
    molecule = parse_required(args.text(0))
    return to_ident(Chem.RemoveHs(molecule), _notation_of(molecule))


def _notation_of(molecule):
    return molecule.GetProp("_source") if molecule.HasProp("_source") else "SMILES"


@worksheet("RDKit_EmbedMolecule", "Generates 3D coordinates and returns the MOL block.",
           MOLECULE(),
           _parameter("randomSeed", "A seed, so the same input gives the same coordinates.", True),
           _parameter("optimize", "Settle the geometry with the MMFF force field "
                                  "afterwards. Default FALSE.", True),
           _parameter("variant", "Which MMFF to settle it with: \"MMFF94\" or "
                                 "\"MMFF94s\". Default \"MMFF94\".", True))
def _embed(args):
    molecule = Chem.AddHs(parse_required(args.text(0)))
    parameters = rdDistGeom.ETKDGv3()
    parameters.randomSeed = args.integer(1, 0xF00D)
    if rdDistGeom.EmbedMolecule(molecule, parameters) != 0:
        # Starting from random places is what works for a large molecule. It is the second
        # try and not the first, so that whatever embedded before keeps its coordinates.
        parameters.useRandomCoords = True
        if rdDistGeom.EmbedMolecule(molecule, parameters) != 0:
            # An answer and not an error, because a cell shows an error as #VALUE! with no
            # reason. The add-ins know the mark: see CellText.cs.
            return "#ERROR: No 3D coordinates could be generated for this molecule."
    # Off by default, so that a sheet built before this argument existed keeps
    # its numbers. Worth turning on for the descriptors that read the geometry:
    # what the distance geometry produces is a starting point, not a structure.
    if args.flag(2, False):
        # The same choice as RDKit_MMFFOptimize offers, so that settling a
        # geometry here and settling it there cannot quietly disagree.
        AllChem.MMFFOptimizeMolecule(molecule, mmffVariant=_mmff_variant(args, 3))
    return Chem.MolToMolBlock(molecule)


#: MMFF94s is the "static" variant: its parameters hold a delocalized trigonal
#: nitrogen flat, where plain MMFF94 lets it pyramidalize. For a molecule with
#: no such nitrogen the two agree exactly; for an amide or an aniline the atoms
#: end up two to five tenths of an angstrom apart, which a descriptor that reads
#: the geometry will notice.
_MMFF_VARIANTS = {"mmff94": "MMFF94", "mmff94s": "MMFF94s"}


def _mmff_variant(args, index):
    given = args.text(index, "MMFF94").strip()
    variant = _MMFF_VARIANTS.get(given.lower())
    if variant is None:
        raise WorkerError(
            "'%s' is not an MMFF variant. Use \"MMFF94\" or \"MMFF94s\"." % given)
    return variant


def _optimize(args, name, has_parameters, minimize, instead):
    """Settles a geometry with one of the force fields.

    The molecule must already have coordinates: a force field moves atoms that
    are somewhere, it does not decide where they go to begin with.
    """
    molecule = _conformer_required(parse_geometry(args.text(0)))
    if not has_parameters(molecule):
        raise WorkerError(
            "%s has no parameters for this molecule. %s" % (name, instead))
    iterations = args.integer(1, 500)
    if iterations < 1:
        raise WorkerError("The number of steps must be 1 or more.")
    # 0 means it settled, 1 means it ran out of steps. Returning a geometry that
    # is still moving as though it were finished would be a wrong answer that
    # looks like a right one, so say so and name the way out.
    if minimize(molecule, maxIters=iterations) != 0:
        raise WorkerError(
            "%s did not settle within %d steps. Pass a larger number as the "
            "second argument." % (name, iterations))
    return Chem.MolToMolBlock(molecule)


@worksheet("RDKit_MMFFOptimize",
           "Settles 3D coordinates with the MMFF force field, MMFF94 unless "
           "asked otherwise, and returns the MOL block.",
           MOLECULE(),
           _parameter("maxIterations", "How many steps to allow. Default 500.", True),
           _parameter("variant", "\"MMFF94\", or \"MMFF94s\" to hold a "
                                 "delocalized nitrogen flat. Default \"MMFF94\".",
                      True))
def _mmff_optimize(args):
    variant = _mmff_variant(args, 2)
    return _optimize(args, variant, AllChem.MMFFHasAllMoleculeParams,
                     lambda molecule, maxIters: AllChem.MMFFOptimizeMolecule(
                         molecule, mmffVariant=variant, maxIters=maxIters),
                     "MMFF covers organic molecules; try RDKit_UFFOptimize, "
                     "which covers more of the periodic table.")


@worksheet("RDKit_UFFOptimize",
           "Settles 3D coordinates with the UFF force field and returns the "
           "MOL block.",
           MOLECULE(),
           _parameter("maxIterations", "How many steps to allow. Default 500.", True))
def _uff_optimize(args):
    return _optimize(args, "UFF", AllChem.UFFHasAllMoleculeParams,
                     AllChem.UFFOptimizeMolecule,
                     "UFF covers most elements, so this molecule is an unusual one.")


@worksheet("RDKit_StripMol", "Removes the salts and returns the SMILES of what is left.",
           MOLECULE())
def _strip(args):
    stripped = _SALT_REMOVER.StripMol(parse_required(args.text(0)))
    return Chem.MolToSmiles(stripped)


_SALT_REMOVER = SaltRemover()


# ----------------------------------------------------------------------
# A composition from a measured mass
# ----------------------------------------------------------------------
#
# A mass spectrum gives a number; what the chemist wants is the handful of
# compositions that could have produced it. RDKit has no search of its own, so
# the enumeration is here, but every mass and valence it uses comes from
# RDKit's periodic table rather than from a table copied into this file.


_ELEMENT_BUDGET = re.compile(r"([A-Z][a-z]?)(\d*)")

#: Without this the answer is pages of arithmetic rather than a short list.
_MOST_FORMULAS = 200


def _parse_budget(text):
    """Reads "CHNOPS", or "C20H30O5" where a count caps that element."""
    budget = []
    seen = set()
    rest = text.replace(",", " ").replace("-", " ")
    for symbol, count in _ELEMENT_BUDGET.findall(rest):
        if symbol in seen:
            raise WorkerError("'%s' is named twice in the elements." % symbol)
        seen.add(symbol)
        budget.append((symbol, int(count) if count else None))
    if not budget:
        raise WorkerError("No elements were given. Write them as symbols, "
                          "'CHNOPS', with an optional count each, 'C20H30O5'.")
    # Anything left once the symbols are removed was not an element symbol, and
    # saying so beats searching for a composition the caller did not ask for.
    leftover = _ELEMENT_BUDGET.sub("", rest).strip()
    if leftover:
        raise WorkerError("'%s' is not an element symbol." % leftover)
    return budget


def _element_masses(symbols):
    table = Chem.GetPeriodicTable()
    masses = {}
    for symbol in symbols:
        try:
            mass = table.GetMostCommonIsotopeMass(symbol)
        except RuntimeError:
            mass = 0.0
        if not mass:
            raise WorkerError("'%s' is not an element RDKit knows." % symbol)
        masses[symbol] = mass
    return masses


def _dbe_twice(symbols):
    """Twice each element's share of the ring and double bond equivalents.

    Doubling keeps whole numbers, so the parity test stays exact. An element
    with no settled valence means there is nothing sound to test, and None
    turns the test off rather than inventing a rule for it.
    """
    table = Chem.GetPeriodicTable()
    shares = {}
    for symbol in symbols:
        valence = table.GetDefaultValence(symbol)
        if valence < 0:
            return None
        shares[symbol] = valence - 2
    return shares


def _hill(counts):
    """Hill order: carbon, then hydrogen, then the rest alphabetically.

    With no carbon the whole formula is alphabetical, which is why the zero
    counts have to go first -- a carbon the search tried and rejected is not a
    carbon in the answer, and leaving it in writes HBr where Hill says BrH.
    """
    present = {s: n for s, n in counts.items() if n}
    if "C" in present:
        order = ["C"] + (["H"] if "H" in present else [])
        order += sorted(s for s in present if s not in ("C", "H"))
    else:
        order = sorted(present)
    return "".join(s + (str(present[s]) if present[s] > 1 else "") for s in order)


def _search(mass, tolerance, budget):
    masses = _element_masses([s for s, _ in budget])
    shares = _dbe_twice([s for s, _ in budget])
    highest = mass + tolerance

    # Hydrogen is not enumerated. Once the heavy atoms are chosen the rest of
    # the mass can only be hydrogen, so its count is a division rather than
    # another loop -- which is the difference between a wait and an answer.
    hydrogen = None
    for symbol, cap in budget:
        if symbol == "H":
            hydrogen = highest / masses["H"] if cap is None else cap
    heavy = [(s, c) for s, c in budget if s != "H"]
    caps = [int(highest / masses[s]) if c is None else min(c, int(highest / masses[s]))
            for s, c in heavy]

    found = []
    counts = [0] * len(heavy)

    def walk(index, used):
        if index == len(heavy):
            left = mass - used
            if hydrogen is None:
                if abs(left) <= tolerance:
                    _collect(found, heavy, counts, 0, used, mass, shares)
                return
            number = int(round(left / masses["H"]))
            if number < 0 or number > hydrogen:
                return
            total = used + number * masses["H"]
            if abs(total - mass) <= tolerance:
                _collect(found, heavy, counts, number, total, mass, shares)
            return
        symbol, _ = heavy[index]
        step = masses[symbol]
        for number in range(caps[index] + 1):
            weight = used + number * step
            if weight > highest:
                break
            counts[index] = number
            walk(index + 1, weight)
        counts[index] = 0

    walk(0, 0.0)
    found.sort(key=lambda row: row[0])
    return found


def _collect(found, heavy, counts, hydrogens, total, mass, shares):
    composition = {symbol: counts[i] for i, (symbol, _) in enumerate(heavy)}
    if hydrogens:
        composition["H"] = hydrogens
    if shares is not None:
        # Twice the equivalents: below zero there are more bonds than the atoms
        # can make, and an odd number means a radical. Neither is a compound.
        twice = 2 + sum(number * shares[symbol]
                        for symbol, number in composition.items())
        if twice < 0 or twice % 2:
            return
    found.append((abs(total - mass), _hill(composition), total))


def _mass_arguments(args):
    mass = args.number(0, None)
    if mass is None or mass <= 0:
        raise WorkerError("A mass above zero is needed.")
    # Daltons, or parts per million read against the mass: a mass
    # spectrometrist quotes an instrument's accuracy the second way, and
    # converting it by hand is easy to get wrong.
    given = args.text(1, "0.005").strip().lower()
    relative = given.endswith("ppm")
    try:
        value = float(given[:-3].strip() if relative else given)
    except ValueError:
        raise WorkerError("'%s' is not a tolerance. Give daltons, 0.005, or "
                          "parts per million, \"5ppm\"." % args.text(1))
    tolerance = mass * value / 1e6 if relative else value
    if tolerance <= 0:
        raise WorkerError("A tolerance above zero is needed.")
    return mass, tolerance, _parse_budget(args.text(2, "CHNOPS"))


MASS = _parameter("mass", "The measured monoisotopic mass.")
TOLERANCE = _parameter(
    "tolerance", "How far off it may be, in daltons, or as \"5ppm\". "
    "Default 0.005.", optional=True)
ELEMENTS = _parameter(
    "elements", "Which elements may appear, with an optional count each: "
    "\"CHNOPS\" or \"C20H30O5\". Default \"CHNOPS\".", optional=True)


@worksheet("RDKit_FormulasFromMass",
           "Returns the compositions that match a measured mass, closest first.",
           MASS, TOLERANCE, ELEMENTS)
def _formulas_from_mass(args):
    mass, tolerance, budget = _mass_arguments(args)
    found = _search(mass, tolerance, budget)
    if not found:
        return None
    return [row[1] for row in found[:_MOST_FORMULAS]]


@worksheet("RDKit_FormulaFromMass",
           "Returns the one composition closest to a measured mass.",
           MASS, TOLERANCE, ELEMENTS)
def _formula_from_mass(args):
    mass, tolerance, budget = _mass_arguments(args)
    found = _search(mass, tolerance, budget)
    return found[0][1] if found else None


@worksheet("RDKit_MassOfFormula",
           "Returns the monoisotopic mass of a composition such as \"C13H18O2\".",
           _parameter("formula", "A composition such as \"C13H18O2\"."))
def _exact_mass_of_formula(args):
    budget = _parse_budget(args.text(0))
    masses = _element_masses([s for s, _ in budget])
    return sum(masses[s] * (c if c else 1) for s, c in budget)


# ----------------------------------------------------------------------
# Scaffolds
# ----------------------------------------------------------------------


@worksheet("RDKit_MurckoScaffold",
           "Returns the Bemis-Murcko framework: the rings and what joins them.",
           MOLECULE())
def _murcko_scaffold(args):
    # Everything hanging off the outside goes, so that compounds built on one
    # core group together. Nothing cyclic means no framework, and None is how
    # the rest of this says there is no answer rather than an empty one.
    molecule = parse_required(args.text(0))
    scaffold = MurckoScaffold.GetScaffoldForMol(molecule)
    if scaffold.GetNumAtoms() == 0:
        return None
    return to_ident(scaffold, _notation_of(molecule))


@worksheet("RDKit_GenericScaffold",
           "Returns the framework with every atom a carbon and every bond single.",
           MOLECULE())
def _generic_scaffold(args):
    # The shape alone. Two scaffolds differing only in which heteroatom sits
    # where become one string: the coarser grouping, and sometimes the one that
    # shows the pattern.
    molecule = parse_required(args.text(0))
    scaffold = MurckoScaffold.GetScaffoldForMol(molecule)
    if scaffold.GetNumAtoms() == 0:
        return None
    return to_ident(MurckoScaffold.MakeScaffoldGeneric(scaffold),
                    _notation_of(molecule))


# ----------------------------------------------------------------------
# Structural alerts
# ----------------------------------------------------------------------
#
# Published lists of substructures that make a compound a poor thing to follow
# up: dyes and redox cyclers that light up any assay they are in, groups that
# react with the protein rather than bind it, things nobody wants in a
# screening deck. A hit is a reason to look harder, never a verdict: plenty of
# sold drugs match one of these.


def _alert_set_names():
    """What RDKit calls its catalogs, keyed so that case does not matter.

    Some are spelled CHEMBL_Dundee and some PAINS_A, which nobody should have to
    remember exactly.
    """
    catalogs = FilterCatalog.FilterCatalogParams.FilterCatalogs
    names = {}
    for name in dir(catalogs):
        if name.startswith("_") or not name[0].isupper():
            continue
        if isinstance(getattr(catalogs, name), int):
            names[name.upper()] = name
    return names


_ALERT_SET_NAMES = _alert_set_names()
_ALERT_CATALOGS = {}


def _catalog(name):
    """One of RDKit's filter catalogs, built once and kept.

    Building PAINS reads 480 patterns and takes a tenth of a second, which is
    nothing once and far too much per row of a column.
    """
    key = (name or "PAINS").strip().upper().replace("-", "_") or "PAINS"
    if key not in _ALERT_SET_NAMES:
        raise WorkerError(
            "There is no alert set called '%s'. The sets are: %s."
            % (name, ", ".join(sorted(_ALERT_SET_NAMES.values()))))
    if key not in _ALERT_CATALOGS:
        parameters = FilterCatalog.FilterCatalogParams()
        parameters.AddCatalog(getattr(FilterCatalog.FilterCatalogParams.FilterCatalogs,
                                      _ALERT_SET_NAMES[key]))
        _ALERT_CATALOGS[key] = FilterCatalog.FilterCatalog(parameters)
    return _ALERT_CATALOGS[key]


_ALERT_SETS = ("Which published set to use. PAINS (the default), PAINS_A, "
               "PAINS_B, PAINS_C, BRENK, NIH, ZINC, CHEMBL, or one of the "
               "CHEMBL_ sets.")


@worksheet("RDKit_HasStructuralAlert",
           "Says whether the molecule matches a published structural alert.",
           MOLECULE(),
           _parameter("alertSet", _ALERT_SETS, True))
def _has_alert(args):
    return bool(_catalog(args.text(1, "PAINS")).HasMatch(parse_required(args.text(0))))


@worksheet("RDKit_CountStructuralAlerts",
           "Returns how many structural alerts the molecule matches.",
           MOLECULE(),
           _parameter("alertSet", _ALERT_SETS, True))
def _count_alerts(args):
    return float(len(_catalog(args.text(1, "PAINS"))
                     .GetMatches(parse_required(args.text(0)))))


@worksheet("RDKit_StructuralAlerts",
           "Returns the names of the structural alerts the molecule matches.",
           MOLECULE(),
           _parameter("alertSet", _ALERT_SETS, True))
def _alerts(args):
    # The names, not a yes or no: which alert matched is what tells you whether
    # to care, and "catechol" is a different conversation from "alkyl halide".
    return [match.GetDescription()
            for match in _catalog(args.text(1, "PAINS"))
            .GetMatches(parse_required(args.text(0)))]


# ----------------------------------------------------------------------
# Standardizing
# ----------------------------------------------------------------------
#
# Two molecules that are the same substance can be drawn differently -- as a salt
# or as its acid, charged or neutral, one tautomer or another -- and a worksheet
# that joins two lists on structure will miss every pair drawn unlike. These put
# a molecule into one agreed form so that such a comparison means something.
#
# Each answers in the notation its molecule arrived in, as the rest of the add-in
# does, so a column of SMILES stays a column of SMILES.


def standardizer(name, description, standardize):
    """Registers a function that rewrites a molecule and returns it."""

    @worksheet("RDKit_" + name, description, MOLECULE())
    def call(args, _standardize=standardize):
        molecule = parse_required(args.text(0))
        notation = _notation_of(molecule)
        result = _standardize(molecule)
        if result is None:
            raise WorkerError("This molecule could not be standardized.")
        return to_ident(result, notation)

    return call


def _register_standardizers():
    # Built once: an Uncharger or a tautomer enumerator carries its rules with it,
    # and building one per cell would be the slowest thing in the sheet.
    uncharger = rdMolStandardize.Uncharger()
    largest = rdMolStandardize.LargestFragmentChooser()
    metals = rdMolStandardize.MetalDisconnector()

    for name, description, standardize in [
        ("Cleanup",
         "Returns the molecule in RDKit's standard form: sanitized, normalized, "
         "reionized, with metals disconnected.",
         rdMolStandardize.Cleanup),
        ("Normalize",
         "Rewrites functional groups drawn in an unusual way into the usual one.",
         rdMolStandardize.Normalize),
        ("Reionize",
         "Moves the charges to the atoms that should carry them.",
         rdMolStandardize.Reionize),
        ("DisconnectMetals",
         "Breaks the bonds between metals and organic atoms.",
         metals.Disconnect),
        ("LargestFragment",
         "Returns the largest fragment, discarding salts and solvents.",
         largest.choose),
        ("Uncharge",
         "Neutralizes the molecule by adding or removing protons.",
         uncharger.uncharge),
        ("CanonicalTautomer",
         "Returns the one tautomer RDKit chooses to stand for all of them.",
         rdMolStandardize.CanonicalTautomer),
        ("FragmentParent",
         "Returns the largest fragment of the cleaned-up molecule.",
         rdMolStandardize.FragmentParent),
        ("ChargeParent",
         "Returns the neutral form of the largest fragment.",
         rdMolStandardize.ChargeParent),
        ("TautomerParent",
         "Returns the canonical tautomer of the largest fragment.",
         rdMolStandardize.TautomerParent),
        ("IsotopeParent",
         "Returns the molecule with its isotope labels removed.",
         rdMolStandardize.IsotopeParent),
        ("StereoParent",
         "Returns the molecule with its stereochemistry removed.",
         rdMolStandardize.StereoParent),
        ("SuperParent",
         "Returns the neutral, isotope-free, stereochemistry-free canonical "
         "tautomer of the largest fragment: every normalization at once.",
         rdMolStandardize.SuperParent),
    ]:
        standardizer(name, description, standardize)


_register_standardizers()


# ----------------------------------------------------------------------
# Substructures and reactions
# ----------------------------------------------------------------------


@worksheet("RDKit_HasSubstructMatch",
           "Says whether the molecule contains the substructure.",
           MOLECULE(),
           _parameter("smarts", "SMARTS of the substructure to look for."))
def _has_substruct(args):
    return bool(parse_required(args.text(0)).HasSubstructMatch(parse_smarts(args.text(1))))


@worksheet("RDKit_CountSubstructMatches",
           "Returns how many times the substructure occurs in the molecule.",
           MOLECULE(),
           _parameter("smarts", "SMARTS of the substructure to look for."),
           _parameter("uniquify", "Count symmetry-equivalent matches once. Default TRUE.", True))
def _count_substruct(args):
    matches = parse_required(args.text(0)).GetSubstructMatches(
        parse_smarts(args.text(1)), uniquify=args.flag(2, True))
    return float(len(matches))


@worksheet("RDKit_RunReactionSmiles", "Applies a reaction SMARTS to the reactants.",
           _parameter("reaction", "The reaction SMARTS, such as [C:1]>>[C:1]C."),
           _parameter("reactants", "The reactants as SMILES, joined by a full stop."))
def _run_reaction(args):
    reaction = _reaction(args.text(0))
    reactants = []
    for smiles in args.text(1).split("."):
        molecule = parse_shared(smiles)
        if molecule is None:
            raise WorkerError("Cannot read '%s' as a molecule." % smiles)
        reactants.append(Chem.AddHs(molecule))

    if reaction.GetNumReactantTemplates() != len(reactants):
        raise WorkerError("The reaction takes %d reactants but %d were given."
                          % (reaction.GetNumReactantTemplates(), len(reactants)))

    products = reaction.RunReactants(tuple(reactants))
    if not products:
        return None
    return ".".join(Chem.MolToSmiles(Chem.RemoveHs(product)) for product in products[0])


_REACTION_CACHE = {}


def _reaction(smarts):
    reaction = _REACTION_CACHE.get(smarts)
    if reaction is None:
        try:
            reaction = rdChemReactions.ReactionFromSmarts(smarts)
        except Exception:
            reaction = None
        if reaction is None:
            raise WorkerError("Cannot read '%s' as a reaction." % smarts)
        _REACTION_CACHE[smarts] = reaction
    return reaction


# ----------------------------------------------------------------------
# Drawing
# ----------------------------------------------------------------------


def _apply_palette(options, foreground):
    foreground = foreground.lower()
    if foreground == "color":
        options.useDefaultAtomPalette()
        return
    if foreground == "black":
        options.useBWAtomPalette()
        return
    if foreground == "white":
        options.updateAtomPalette({-1: (1.0, 1.0, 1.0)})
        return

    # "cob" and "nob": the usual element colours, except that the atoms drawn in black
    # take a colour that can be read on a dark background.
    replacement = (1.0, 1.0, 1.0) if foreground == "cob" else (0.0, 1.0, 0x0E / 255.0)
    options.useDefaultAtomPalette()
    palette = dict(options.getAtomPalette())
    for number, colour in list(palette.items()):
        if tuple(colour[:3]) == (0.0, 0.0, 0.0):
            palette[number] = replacement
    options.setAtomPalette(palette)


def _background(name):
    name = name.lower()
    if name == "transparent":
        return (1.0, 1.0, 1.0, 0.0)
    if name == "black":
        return (0.0, 0.0, 0.0, 1.0)
    return (1.0, 1.0, 1.0, 1.0)


@internal("$depict")
def _depict(args):
    text = args.text(0)
    path = args.text(1)
    image_type = args.text(2, "svg").lower()
    foreground = args.text(3, "color")
    background = args.text(4, "white")
    width = args.integer(5, 300)
    height = args.integer(6, 300)

    if image_type == "png":
        drawer = rdMolDraw2D.MolDraw2DCairo(width, height)
    elif image_type == "svg":
        drawer = rdMolDraw2D.MolDraw2DSVG(width, height)
    else:
        raise WorkerError("'%s' is not an image type this add-in can write." % image_type)

    options = drawer.drawOptions()
    _apply_palette(options, foreground)
    options.setBackgroundColour(_background(background))
    options.clearBackground = background.lower() != "transparent"

    if is_reaction_smiles(text):
        drawer.DrawReaction(_reaction(text))
    else:
        molecule = parse_shared(text)
        if molecule is None:
            molecule = Chem.MolFromSmarts(text)
        if molecule is None:
            raise WorkerError("Cannot read this cell as a molecule.")
        rdMolDraw2D.PrepareAndDrawMolecule(drawer, molecule)
    drawer.FinishDrawing()

    data = drawer.GetDrawingText()
    mode = "w" if isinstance(data, str) else "wb"
    with open(path, mode, **({"encoding": "utf-8", "newline": ""} if mode == "w" else {})) as out:
        out.write(data)
    return path


# ----------------------------------------------------------------------
# SD files
# ----------------------------------------------------------------------

_SDF_SESSIONS = {}
_NEXT_SDF_HANDLE = [1]


def _as_drawn(molecule):
    """Works out the stereochemistry of an unsanitized molecule, and changes nothing else.

    The hydrogens, the charges and the bonds stay as the file has them. The rings and the
    stereochemistry have to be known before the molecule can be written out properly.
    """
    molecule.UpdatePropertyCache(strict=False)
    Chem.FastFindRings(molecule)
    for bond in molecule.GetBonds():
        # A bond the file calls aromatic makes its atoms aromatic too. Without that the
        # SMILES has capital letters joined by colons.
        if bond.GetIsAromatic() or bond.GetBondType() == Chem.BondType.AROMATIC:
            bond.SetIsAromatic(True)
            bond.GetBeginAtom().SetIsAromatic(True)
            bond.GetEndAtom().SetIsAromatic(True)
    Chem.AssignStereochemistry(molecule, cleanIt=True, force=True)


def _sdf_mol_block(molecule):
    try:
        return Chem.MolToMolBlock(molecule)
    except Exception:
        # Aromatic bonds that no Kekule form fits are written as they are.
        return Chem.MolToMolBlock(molecule, kekulize=False)


def _sdf_cxsmiles(molecule):
    """The CXSMILES, without the coordinates: the MOL block beside it has those."""
    try:
        return Chem.MolToCXSmiles(molecule, Chem.SmilesWriteParams(),
                                  int(Chem.CXSmilesFields.CX_ALL_BUT_COORDS))
    except Exception:
        # The rest of the record is still worth having.
        return ""


@internal("$sdf_open")
def _sdf_open(args):
    # Read as it stands: hydrogens kept, nothing sanitized.
    supplier = Chem.SDMolSupplier(args.text(0), sanitize=False, removeHs=False)
    handle = _NEXT_SDF_HANDLE[0]
    _NEXT_SDF_HANDLE[0] += 1
    _SDF_SESSIONS[handle] = iter(supplier)
    return float(handle)


@internal("$sdf_next")
def _sdf_next(args):
    records = _SDF_SESSIONS.get(args.integer(0, -1))
    if records is None:
        raise WorkerError("The SD file is no longer open.")
    while True:
        try:
            molecule = next(records)
        except StopIteration:
            return None
        if molecule is None:
            # A record RDKit cannot read: report it in place of the molecule, so that
            # one bad record does not end the import.
            return {"title": "This record could not be read.",
                    "molblock": "", "cxsmiles": "", "fields": []}

        title = molecule.GetProp("_Name") if molecule.HasProp("_Name") else ""
        fields = [{"name": name, "value": molecule.GetProp(name)}
                  for name in molecule.GetPropNames()]
        _as_drawn(molecule)
        return {"title": title,
                "molblock": _sdf_mol_block(molecule),
                "cxsmiles": _sdf_cxsmiles(molecule),
                "fields": fields}


@internal("$sdf_close")
def _sdf_close(args):
    _SDF_SESSIONS.pop(args.integer(0, -1), None)
    return None


# ----------------------------------------------------------------------
# Serving
# ----------------------------------------------------------------------


def manifest():
    return {
        "version": PROTOCOL_VERSION,
        "toolkit": "RDKit",
        "toolkitVersion": rdkit.__version__,
        "functions": [
            {"name": entry["name"],
             "description": entry["description"],
             "parameters": entry["parameters"]}
            for entry in _FUNCTIONS.values() if not entry["hidden"]
        ],
    }


def handle(request):
    identifier = request.get("id")
    name = request.get("fn")
    if not name:
        return {"id": identifier, "ok": False, "error": "Request has no function name."}
    if name == "$ping":
        return {"id": identifier, "ok": True, "value": PROTOCOL_VERSION}

    entry = _FUNCTIONS.get(name)
    if entry is None:
        return {"id": identifier, "ok": False, "error": "Unknown function '%s'." % name}

    try:
        value = entry["call"](Args(request.get("args") or []))
    except WorkerError as refusal:
        return {"id": identifier, "ok": False, "error": str(refusal)}
    except Exception as failure:  # noqa: BLE001 - anything RDKit raises is reported
        return {"id": identifier, "ok": False,
                "error": "%s: %s" % (type(failure).__name__, failure)}

    if isinstance(value, float) and (value != value or value in (float("inf"), float("-inf"))):
        # Excel has no way to show these, and JSON has no way to carry them.
        value = None
    return {"id": identifier, "ok": True, "value": value}


def serve():
    out = _PROTOCOL_OUT
    for line in sys.stdin:
        line = line.strip()
        if not line:
            continue
        try:
            request = json.loads(line)
        except ValueError as malformed:
            response = {"id": None, "ok": False, "error": "Malformed request: %s" % malformed}
        else:
            response = handle(request)
        out.write(json.dumps(response, ensure_ascii=False))
        out.write("\n")
        out.flush()


def main(argv):
    if len(argv) > 1 and argv[1] == "--manifest":
        _PROTOCOL_OUT.write(json.dumps(manifest(), ensure_ascii=False, indent=1))
        _PROTOCOL_OUT.write("\n")
        _PROTOCOL_OUT.flush()
        return 0
    serve()
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
