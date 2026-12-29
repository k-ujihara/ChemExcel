CDK-Excel functions
===================

Every worksheet function CDK-Excel offers, what it answers, and what it answers
for one molecule so you can see the shape of the result before you type it.

Unless a section says otherwise, the **Example answer** column is for ibuprofen,
`CC(C)Cc1ccc(cc1)C(C)C(=O)O`, so the numbers can be compared down a column.
Where a function needs more than a molecule, the extra arguments used are given
under the table.

This list is generated from the worker's own manifest and from running every
function, so it cannot drift from what the add-in registers. `CDK` and
`CDK_Diagnostics` come from the add-in rather than the worker and are described
at the end.

Arguments in **bold** are required; the rest have defaults. Every function takes
the molecule as SMILES, InChI, CML or a MOL block, and works out which it was
given.

What the two toolkits can do that is not here yet is in [TODO.md](TODO.md). The
RDKit add-in's functions are in
[RDKit-Functions.md](RDKit-Functions.md).

There are **108** of them.

Contents
--------

- [Reading and writing](#reading-and-writing) — 5
- [Names (OPSIN)](#names-opsin) — 4
- [Substructures](#substructures) — 2
- [Reactions](#reactions) — 2
- [Scaffolds](#scaffolds) — 2
- [Standardizing](#standardizing) — 8
- [Mass to composition](#mass-to-composition) — 3
- [Mass and composition](#mass-and-composition) — 5
- [Lipophilicity and solubility](#lipophilicity-and-solubility) — 6
- [Counting what is there](#counting-what-is-there) — 10
- [Shape and branching indices](#shape-and-branching-indices) — 14
- [Partial charges and electronic state](#partial-charges-and-electronic-state) — 5
- [Fingerprints](#fingerprints) — 18
- [Similarity](#similarity) — 1
- [Three dimensions](#three-dimensions) — 6
- [Everything else](#everything-else) — 17


Reading and writing
-------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_Generate3D` | — | Generates 3D coordinates and returns the MOL block. | `(MOL block, 70 lines)` |
| `CDK_InChI` | — | Returns the InChI. | `InChI=1S/C13H18O2/c1-9(2)8-11-4-6-12(7-5-11)1…` |
| `CDK_InChIKey` | — | Returns the InChIKey. | `HEFNNWSXXWATRW-UHFFFAOYSA-N` |
| `CDK_MolBlock` | — | Returns the MOL block. | `(MOL block, 34 lines)` |
| `CDK_SMILES` | — | Returns the SMILES. | `CC(C)CC1=CC=C(C=C1)C(C)C(=O)O` |

Names (OPSIN)
-------------

These take an IUPAC name, not a structure. OPSIN is a separate library that the
CDK worker carries, which is why the names start differently. The example is
`"2-[4-(2-methylpropyl)phenyl]propanoic acid"`, which is ibuprofen written out.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `OPSIN_ParseToCML` | — | Reads an IUPAC name and returns the CML. | `<cml xmlns="http://www.xml-cml.org/schema" co…` |
| `OPSIN_ParseToInChI` | — | Reads an IUPAC name and returns the InChI. | `InChI=1S/C13H18O2/c1-9(2)8-11-4-6-12(7-5-11)1…` |
| `OPSIN_ParseToInChIKey` | — | Reads an IUPAC name and returns the InChIKey. | `HEFNNWSXXWATRW-UHFFFAOYSA-N` |
| `OPSIN_ParseToSmiles` | — | Reads an IUPAC name and returns the SMILES. | `CC(CC1=CC=C(C=C1)C(C(=O)O)C)C` |

Substructures
-------------

The pattern is SMARTS, read by CDK, which differs from RDKit's reading in
places. Symmetry is counted once unless the third argument says otherwise.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_CountSubstructMatches` | **smarts**, uniquify | Returns how many times the substructure occurs in the molecule. | `3` |
| `CDK_HasSubstructMatch` | **smarts** | Says whether the molecule contains the substructure. | TRUE |

The example used `"[CH3]"` for `CDK_CountSubstructMatches`; `"c1ccccc1"` for `CDK_HasSubstructMatch`.

Reactions
---------

A SMIRKS says what to look for and what to turn it into. `CDK_ApplySmirks`
changes every place it matches, all in one product; `CDK_SmirksProducts` changes one
place at a time and lists a product for each, which CDK_Spill spreads over the cells
beside it. Places that are equivalent by symmetry each give their own product, so the
same structure can be listed twice. Both answer #N/A where the SMIRKS matches nowhere.
Several reactants go in one cell, joined by a full stop.

Hydrogens are not adjusted to fit unless asked: write the new count on an atom that
gains or loses a bond, as the example does on the oxygen, or pass `"RDKIT"` as
`options` to have the SMIRKS read the way RDKit does, which works the hydrogens out
again. `"DAYLIGHT"` is the other preset, and CDK's own option names, such as
`"RECOMPUTE_HYDROGENS"`, can be given separated by commas.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_ApplySmirks` | **smirks**, options | Applies a SMIRKS transform everywhere it matches and returns the SMILES. | `CC(C)CC1=CC=C(C=C1)C(C)C(=O)OC` |
| `CDK_SmirksProducts` | **smirks**, options | Applies a SMIRKS transform one place at a time and returns the SMILES of each product. | `["CC(C)CC1=C(C=C(C=C1)C(C)C(=O)O)F", "CC(C)CC…` |

The example used `"[C:1](=[O:2])[O;H1:3]>>[C:1](=[O:2])[O;H0:3]C"` for `CDK_ApplySmirks`; `"[c;H1:1]>>[c;H0:1]F"` for `CDK_SmirksProducts`.

Scaffolds
---------

The core a series is built on, with everything hanging off the outside taken
away. A column of these groups a set of compounds. The generic form goes one step
coarser: every atom a carbon, every bond single, so only the shape is left. A
molecule with no ring has no scaffold and answers #N/A.

CDK writes the Kekule form and drops stereochemistry, and its framework drops double
bonds pointing out of a ring -- where the ring system needed them the result carries
atoms with unfilled valences, written in brackets. Still a usable key, but not a
structure you can draw.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_GenericScaffold` | — | Returns the framework with every atom a carbon and every bond single. | `C1CCCCC1` |
| `CDK_MurckoScaffold` | — | Returns the Bemis-Murcko framework: the rings and what joins them. | `C1=CC=CC=C1` |

Standardizing
-------------

Put molecules into one form so that a join or a lookup matches. Each answers in
the notation it was asked in, so a column of SMILES stays a column of SMILES.
**SuperParent** is all of them at once and is usually the one to join on.

The example is the sodium salt `"[Na+].CC(C)Cc1ccc(cc1)C(C)C(=O)[O-]"` rather
than ibuprofen itself, since a molecule already in standard form shows nothing.
The two tautomer functions use 2-hydroxypyridine, `"Oc1ccccn1"`, which has a
tautomer to choose between.

CDK has no single module for this and each one is built from parts, so two of
RDKit's have no counterpart: nothing in CDK rewrites an unusually drawn
functional group, which is why there is no `CDK_Normalize` and no `CDK_Cleanup`.
CDK's tautomer generator also goes through InChI, which refuses a mixture and
quietly wrecks a charged molecule, so `CDK_CanonicalTautomer` turns both away
rather than answer, and says which function to use instead.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_CanonicalTautomer` | — | Returns the one tautomer chosen to stand for all of them. | `O=C1C=CC=CN1` |
| `CDK_ChargeParent` | — | Returns the neutral form of the largest fragment. | `CC(C)CC1=CC=C(C=C1)C(C)C(=O)O` |
| `CDK_IsotopeParent` | — | Returns the molecule with its isotope labels removed. | `[Na+].CC(C)CC1=CC=C(C=C1)C(C)C(=O)[O-]` |
| `CDK_LargestFragment` | — | Returns the largest fragment, discarding salts and solvents. | `CC(C)CC1=CC=C(C=C1)C(C)C(=O)[O-]` |
| `CDK_StereoParent` | — | Returns the molecule with its stereochemistry removed. | `[Na+].CC(C)CC1=CC=C(C=C1)C(C)C(=O)[O-]` |
| `CDK_SuperParent` | — | Returns the neutral, unlabelled, stereochemistry-free canonical tautomer of the largest fragment: every standardization at once. | `CC(C)CC1=CC=C(C=C1)C(C)C(=O)O` |
| `CDK_TautomerParent` | — | Returns the canonical tautomer of the largest fragment. | `O=C1C=CC=CN1` |
| `CDK_Uncharge` | — | Neutralizes the molecule by adding or removing hydrogens. | `[Na+].CC(C)CC1=CC=C(C=C1)C(C)C(=O)[O-]` |

Mass to composition
-------------------

The question a mass spectrum leaves you with. The search counts atoms, so it
would offer C5H145 beside C13H18O2 -- both weigh 206.13 -- and every candidate is
weighed against the bonds its atoms can actually make before it is passed on. The
list comes back closest first, and CDK_Spill spreads it over the
cells beside it. Both add-ins answer identically.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_FormulaFromMass` | tolerance, elements | Returns the one composition closest to a measured mass. | `C13H18O2` |
| `CDK_FormulasFromMass` | tolerance, elements | Returns the compositions that match a measured mass, closest first. | `["C13H18O2", "C6H18N6S"]` |
| `CDK_MassOfFormula` | — | Returns the monoisotopic mass of a composition such as "C13H18O2". | `206.131` |

Mass and composition
--------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_AMolarRefractivity` | — | Returns the Ghose-Crippen molar refractivity. | `60.7319` |
| `CDK_ExactMass` | — | Returns the exact mass of the most abundant isotopes. | `206.131` |
| `CDK_MolecularWeight` | — | Returns the molecular weight. | `206.281` |
| `CDK_MonoIsotopicMass` | — | Returns the monoisotopic mass. | `206.131` |
| `CDK_WeightOfElement` | **element** | Returns how much of the molecular weight one element accounts for. | `156.14` |

Lipophilicity and solubility
----------------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_ALogP` | — | Returns the Ghose-Crippen ALogP. | `3.5821` |
| `CDK_FractionalPSA` | — | Returns the fractional PSA. | `0.180953` |
| `CDK_JPlogP` | — | Returns the JPlogP. | `3.46694` |
| `CDK_MannholdLogP` | — | Returns the Mannhold logP. | `2.67` |
| `CDK_TPSA` | — | Returns the topological polar surface area. | `37.3` |
| `CDK_XLogP` | — | Returns the XLogP. | `3.641` |

Counting what is there
----------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_AcidicGroupCount` | — | Returns the number of acidic groups. | `1` |
| `CDK_AromaticAtomsCount` | — | Returns the number of aromatic atoms. | `6` |
| `CDK_AromaticBondsCount` | — | Returns the number of aromatic bonds. | `6` |
| `CDK_AtomCount` | — | Returns the number of atoms. | `33` |
| `CDK_BasicGroupCount` | — | Returns the number of basic groups. | `0` |
| `CDK_BondCount` | — | Returns the number of bonds. | `15` |
| `CDK_HBondAcceptorCount` | — | Returns the hydrogen bond acceptor count. | `2` |
| `CDK_HBondDonorCount` | — | Returns the hydrogen bond donor count. | `1` |
| `CDK_RotatableBondsCount` | — | Returns the number of rotatable bonds. | `4` |
| `CDK_SpiroAtomCount` | — | Returns the number of spiro atoms. | `0` |

Shape and branching indices
---------------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_ChiChain` | — | Evaluates chi chain descriptors. | `[0, 0, 0, 0.0833333, 0.107038, 0, 0, 0, 0.027…` |
| `CDK_ChiCluster` | — | Evaluates chi cluster descriptors. | `[1.30482, 0, 0.288675, 0, 0.819367, 0, 0.0744…` |
| `CDK_ChiPath` | — | Evaluates chi path descriptors. | `[11.4223, 7.00291, 6.51349, 4.49129, 3.16072,…` |
| `CDK_ChiPathCluster` | — | Evaluates chi path cluster descriptors. | `[2.32367, 2.79703, 3.27591, 1.0329, 1.12236, …` |
| `CDK_EccentricConnectivityIndex` | — | Returns the eccentric connectivity index. | `203` |
| `CDK_FragmentComplexity` | — | Returns the fragment complexity. | `879.02` |
| `CDK_KappaShapeIndices` | — | Returns the kappa shape indices. | `[13.0667, 5.915, 4.16529]` |
| `CDK_KierHallSmarts` | — | Returns the Kier-Hall SMARTS counts. | `[0, 0, 0, 0, 0, 0, 3, 0, 1, 0, 0, 4, 2, 0, 0,…` |
| `CDK_MDE` | — | Returns the molecular distance edge descriptors. | `[0.595275, 3.91963, 4.29096, 0, 4.88359, 10.7…` |
| `CDK_PetitjeanNumber` | — | Returns the Petitjean number. | `0.444444` |
| `CDK_VAdjMa` | — | Returns the vertex adjacency magnitude. | `4.90689` |
| `CDK_WeightedPath` | — | Returns the weighted path descriptors. | `[29.0833, 1.93889, 4.76481, 4.76481, 0]` |
| `CDK_WienerNumbers` | — | Returns the Wiener numbers. | `[404, 19]` |
| `CDK_ZagrebIndex` | — | Returns the Zagreb index. | `70` |

Partial charges and electronic state
------------------------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_AutocorrelationCharge` | — | Returns the autocorrelation charge. | `[0.19794, -0.0910228, -0.00713979, -0.0047943…` |
| `CDK_MaxAbsPartialCharge` | — | Returns the largest Gasteiger partial charge ignoring sign. | `0.331057` |
| `CDK_MaxPartialCharge` | — | Returns the largest Gasteiger partial charge, hydrogens included. | `0.266115` |
| `CDK_MinAbsPartialCharge` | — | Returns the smallest Gasteiger partial charge ignoring sign. | `0.0232816` |
| `CDK_MinPartialCharge` | — | Returns the smallest Gasteiger partial charge, hydrogens included. | `-0.331057` |

Fingerprints
------------

Each returns a string of bits, or for the circular ones a sparse list. Feed two
of them to `CDK_Tanimoto` to compare molecules. The examples are truncated; the
real answers are hundreds of characters.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_AtomPairs2DFingerprint` | — | Returns the AtomPairs2D fingerprint. | `101000000000000000000000000000000000000000000…` |
| `CDK_CDKFingerprint` | — | Returns the CDK fingerprint. | `000000000000001000000000000000000000000000000…` |
| `CDK_ECFP0` | — | Returns the ECFP0 fingerprint. | `000000000000000000010000000000000000000000000…` |
| `CDK_ECFP2` | — | Returns the ECFP2 fingerprint. | `000000000000000000010000000000000000000000000…` |
| `CDK_ECFP4` | — | Returns the ECFP4 fingerprint. | `000000000000000000010000000000000000000000000…` |
| `CDK_ECFP6` | — | Returns the ECFP6 fingerprint. | `000000000000000000010001000000000000000000000…` |
| `CDK_EStateFingerprint` | — | Returns the E-state fingerprint. | `000000101001100110000000000000000110000000000…` |
| `CDK_ExtendedFingerprint` | — | Returns the extended fingerprint. | `000000000000001000000000000000000000000001000…` |
| `CDK_FCFP0` | — | Returns the FCFP0 fingerprint. | `101000001000000010000000000000000000000000000…` |
| `CDK_FCFP2` | — | Returns the FCFP2 fingerprint. | `101000001000000010000100000000000000000000000…` |
| `CDK_FCFP4` | — | Returns the FCFP4 fingerprint. | `101000001000000010000100000000000000000000000…` |
| `CDK_FCFP6` | — | Returns the FCFP6 fingerprint. | `101001001000000010000100000000000000000000000…` |
| `CDK_KlekotaRothFingerprint` | — | Returns the Klekota-Roth fingerprint. | `100000000000010000010000100000000000000000001…` |
| `CDK_LingoFingerprint` | — | Returns the Lingo fingerprint. | `000000000000000000000000010000000000000000000…` |
| `CDK_MACCSFingerprint` | — | Returns the MACCS fingerprint. | `000000000000000000000000000000000000000000000…` |
| `CDK_PubchemFingerprint` | — | Returns the PubChem fingerprint. | `111000000111000000110000000000000000000000000…` |
| `CDK_ShortestPathFingerprint` | — | Returns the shortest path fingerprint. | `000000000100110001000100010000000000000100100…` |
| `CDK_SubstructureFingerprint` | — | Returns the substructure fingerprint. | `111000000000000000000000000000000000000000000…` |

Similarity
----------

Takes two fingerprints, not two molecules. The example compares ibuprofen with
aspirin, both as `CDK_ECFP4`.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_Tanimoto` | **fingerprint2** | Returns the Tanimoto similarity of two fingerprints. | `0.214286` |

Three dimensions
----------------

These need coordinates, which a SMILES does not carry. Pass them a MOL block
that has them, or build one with `CDK_Generate3D`; given a flat structure they
answer `#N/A`. The examples below were run on
`CDK_Generate3D("CC(C)Cc1ccc(cc1)C(C)C(=O)O")`.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_CPSA` | — | Returns the CPSA. Needs 3D coordinates. | `[314.698, 363.101, 14.4435, 130.058, -150.062…` |
| `CDK_GravitationalIndex` | — | Returns the gravitational index. Needs 3D coordinates. | `[1041.4, 32.2707, 10.1361, 1223.86, 34.9837, …` |
| `CDK_LengthOverBreadth` | — | Returns the length over breadth. Needs 3D coordinates. | `[2.04472, 2.04472]` |
| `CDK_MomentOfInertia` | — | Returns the moment of inertia. Needs 3D coordinates. | `[2025.14, 1971.49, 332.05, 1.02721, 6.0989, 5…` |
| `CDK_PetitjeanShapeIndex` | — | Returns the Petitjean shape index. Needs 3D coordinates. | `[0.8, 0.846013]` |
| `CDK_WHIM` | — | Returns the WHIM descriptors. Needs 3D coordinates. | `[1.02411, 1.59592, 10.3707, 0.0788343, 0.1228…` |

Everything else
---------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `CDK_APol` | — | Sum of the atomic polarizabilities. | `36.4863` |
| `CDK_AutocorrelationMass` | — | Returns the autocorrelation mass. | `[16.5489, 15.6642, 21.4387, 20.3284, 17.3284]` |
| `CDK_AutocorrelationPolarizability` | — | Returns the autocorrelation polarizability. | `[846.905, 932.229, 1189.54, 1094.81, 844.379]` |
| `CDK_BCUT` | nhigh, nlow | Returns the BCUT values. | `[11.6874, 16.0098, -0.38078, 0.390257, 4.2172…` |
| `CDK_BCUTWithIndex` | **key**, nhigh, nlow | Returns one BCUT value, by name or by position. | `11.6874` |
| `CDK_BPol` | — | Sum of the absolute differences between the atomic polarizabilities of all bonded atoms in the molecule. | `20.6357` |
| `CDK_CarbonTypes` | — | Returns the topological descriptor characterizing the carbon connectivity. | `[0, 0, 1, 4, 2, 3, 1, 2, 0]` |
| `CDK_FMF` | — | Returns the FMF. | `0.4` |
| `CDK_FractionalCSP3` | — | Returns the fractional CSP3. | `0.461538` |
| `CDK_FSP3` | — | Returns the fractional CSP3. | `0.461538` |
| `CDK_HybridizationRatio` | — | Returns the hybridization ratio. | `0.461538` |
| `CDK_LargestChain` | — | Returns the size of the largest chain. | `4` |
| `CDK_LargestPiSystem` | — | Returns the size of the largest pi system. | `6` |
| `CDK_LongestAliphaticChain` | — | Returns the size of the longest aliphatic chain. | `3` |
| `CDK_RuleOfFive` | — | Returns the number of Lipinski rule-of-five failures. | `0` |
| `CDK_SmallRing` | — | Returns the small ring descriptors. | `[1, 1, 1, 1, 0, 0, 0, 1, 0, 0, 0]` |
| `CDK_VABC` | — | Returns the van der Waals volume. | `217.182` |

The example used `1` for `CDK_BCUTWithIndex`.


From the add-in rather than the toolkit
---------------------------------------

| Function | What it answers |
|---|---|
| `CDK(name, molecule, ...)` | Calls any function above by name, so the name can come from a cell. `=CDK("XLogP", A1)` is the same question as `=CDK_XLogP(A1)`. |
| `CDK_Diagnostics()` | How many functions are registered, which toolkit version answers them, whether it is running, and the last problem it reported. The first thing to look at when something is wrong. |
| `CDK_Spill(value, [down])` | Spreads a JSON list over the cells beside it. A list of lists becomes a table, one row each, squared off with blanks. `down` turns a plain list on its side. Needs Excel 365. |
