RDKit-Excel functions
=====================

Every worksheet function RDKit-Excel offers, what it answers, and what it answers
for one molecule.

Unless a section says otherwise, the **Example answer** column is for ibuprofen,
`CC(C)Cc1ccc(cc1)C(C)C(=O)O`. Where a function needs more than a molecule, the
extra arguments used are given under the table.

Most of these came from RDKit's own descriptor list rather than being written out
one by one, which is why there are 280 of them and why some descriptions are
RDKit's own terse wording. The list is generated from the worker's manifest and
from running every function.

Arguments in **bold** are required; the rest have defaults. Every function takes
the molecule as SMILES, InChI or a MOL block, and works out which it was given.

What is not implemented yet is in [TODO.md](TODO.md). The CDK add-in's functions
are in [CDK-Functions.md](CDK-Functions.md).

There are **308** of them.

Contents
--------

- [Reading and writing](#reading-and-writing) — 11
- [Names (openclatura)](#names-openclatura) — 1
- [Substructures](#substructures) — 3
- [Structural alerts](#structural-alerts) — 3
- [Scaffolds](#scaffolds) — 2
- [Standardizing](#standardizing) — 14
- [Mass to composition](#mass-to-composition) — 3
- [Mass and composition](#mass-and-composition) — 7
- [Lipophilicity and solubility](#lipophilicity-and-solubility) — 4
- [Counting what is there](#counting-what-is-there) — 31
- [Shape and branching indices](#shape-and-branching-indices) — 22
- [Partial charges and electronic state](#partial-charges-and-electronic-state) — 10
- [Surface-area contributions (VSA)](#surface-area-contributions-vsa) — 57
- [Fragment counts](#fragment-counts) — 85
- [Fingerprints](#fingerprints) — 9
- [Similarity](#similarity) — 13
- [Three dimensions](#three-dimensions) — 18
- [Everything else](#everything-else) — 15


Reading and writing
-------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_AddHs` | — | Adds explicit hydrogens. | `[H]OC(=O)C([H])(c1c([H])c([H])c(C([H])([H])C(…` |
| `RDKit_CXSmiles` | — | Returns the CXSMILES. | `CC(C)Cc1ccc(C(C)C(=O)O)cc1` |
| `RDKit_EmbedMolecule` | randomSeed, optimize, variant | Generates 3D coordinates and returns the MOL block. | `(MOL block, 70 lines)` |
| `RDKit_InChI` | options | Returns the InChI. | `InChI=1S/C13H18O2/c1-9(2)8-11-4-6-12(7-5-11)1…` |
| `RDKit_MolBlock` | — | Returns the MOL block. | `(MOL block, 34 lines)` |
| `RDKit_MolFormula` | — | Returns the molecular formula. | `C13H18O2` |
| `RDKit_PDBBlock` | — | Returns the PDB block. | `HETATM    1  C1  UNL     1       0.000   0.00…` |
| `RDKit_RemoveHs` | — | Removes explicit hydrogens. | `CC(C)Cc1ccc(C(C)C(=O)O)cc1` |
| `RDKit_Smiles` | isomericSmiles, kekuleSmiles, rootedAtAtom, canonical, allBondsExplicit, allHsExplicit | Returns the SMILES. | `CC(C)Cc1ccc(C(C)C(=O)O)cc1` |
| `RDKit_TPLBlock` | — | Returns the TPL block. | `` |
| `RDKit_XYZBlock` | — | Returns the XYZ block. | `` |

Names (openclatura)
-------------------

openclatura is a separate library that the RDKit worker carries, which is why the
name starts differently. It builds a name from the structure by the IUPAC
recommendations of 2013 rather than looking one up, so a drug gets its systematic name
and not the one it is sold under. A `style` of `"TRADITIONAL"` writes 2-butene for
but-2-ene and mercapto for sulfanyl.

It answers `#VALUE!` for what it cannot name, which includes most metals, radicals and
isotope labels, and `RDKit_Diagnostics` then says why.

**Check a name before relying on it.** openclatura is in beta, and a wrong name looks
like any other. Of about 4,100 structures from PubChem, ZINC22 and QM9, five got the name
of another structure when OPSIN read it back: three had lost part of their
stereochemistry, and two, both with double bonds between nitrogens, had other bonds. OPSIN could
not read 25 more. With CDK-Excel installed,
`=CDK_InChIKey(OPSIN_ParseToSmiles(Openclatura_IUPACName(A1)))=CDK_InChIKey(A1)` makes
the same check.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `Openclatura_IUPACName` | style | Returns the IUPAC name. | `2-[4-(2-methylpropyl)phenyl]propanoic acid` |

Substructures
-------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_CountSubstructMatches` | **smarts**, uniquify | Returns how many times the substructure occurs in the molecule. | `3` |
| `RDKit_HasSubstructMatch` | **smarts** | Says whether the molecule contains the substructure. | TRUE |
| `RDKit_Smarts` | isomericSmarts | Returns the SMARTS. | `[#6]-[#6](-[#6])-[#6]-[#6]1:[#6]:[#6]:[#6](:[…` |

The example used `"[CH3]"` for `RDKit_CountSubstructMatches`; `"c1ccccc1"` for `RDKit_HasSubstructMatch`.

Structural alerts
-----------------

Published lists of substructures that make a compound a poor thing to follow
up: dyes and redox cyclers that light up any assay they are in, groups that
react with the protein rather than bind it, things nobody wants in a screening
deck.

The example is a catechol chalcone, `"O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1"`, which
matches; ibuprofen matches nothing, which would show less. The optional second
argument picks the set -- PAINS by default, or PAINS_A, PAINS_B, PAINS_C, BRENK,
NIH, ZINC, CHEMBL, one of the CHEMBL_ sets, or ALL. Case does not matter.

A match is a reason to look harder, never a verdict. Plenty of sold drugs match
one of these, and the sets disagree with each other: which alert matched is the
part worth reading, which is why `RDKit_StructuralAlerts` gives the names.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_CountStructuralAlerts` | alertSet | Returns how many structural alerts the molecule matches. | `1` |
| `RDKit_HasStructuralAlert` | alertSet | Says whether the molecule matches a published structural alert. | TRUE |
| `RDKit_StructuralAlerts` | alertSet | Returns the names of the structural alerts the molecule matches. | `["catechol_A(92)"]` |

Scaffolds
---------

The core a series is built on, with everything hanging off the outside taken
away. A column of these groups a set of compounds. The generic form goes one step
coarser: every atom a carbon, every bond single, so only the shape is left. A
molecule with no ring has no scaffold and answers #N/A.

RDKit keeps aromaticity and stereochemistry, and keeps double bonds pointing out of a
ring, so caffeine comes back as a structure rather than a skeleton with gaps.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_GenericScaffold` | — | Returns the framework with every atom a carbon and every bond single. | `C1CCCCC1` |
| `RDKit_MurckoScaffold` | — | Returns the Bemis-Murcko framework: the rings and what joins them. | `c1ccccc1` |

Standardizing
-------------

Put molecules into one form so that a join or a lookup matches. Each answers in
the notation it was asked in, so a column of SMILES stays a column of SMILES.
**SuperParent** is all of the parent functions at once and is usually the one to
use.

The example here is the sodium salt `"[Na+].CC(C)Cc1ccc(cc1)C(C)C(=O)[O-]"`
rather than ibuprofen itself, since a molecule already in standard form shows
nothing. Watch which functions drop the sodium and which neutralize the acid --
they are not the same ones. `Uncharge` leaves this one as it is, which is right:
the sodium already balances the charge. And a name is not a promise -- the
column says what each one actually did.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_CanonicalTautomer` | — | Returns the one tautomer RDKit chooses to stand for all of them. | `O=c1cccc[nH]1` |
| `RDKit_ChargeParent` | — | Returns the neutral form of the largest fragment. | `CC(C)Cc1ccc(C(C)C(=O)O)cc1` |
| `RDKit_Cleanup` | — | Returns the molecule in RDKit's standard form: sanitized, normalized, reionized, with metals disconnected. | `CC(C)Cc1ccc(C(C)C(=O)[O-])cc1.[Na+]` |
| `RDKit_DisconnectMetals` | — | Breaks the bonds between metals and organic atoms. | `CC(C)Cc1ccc(C(C)C(=O)[O-])cc1.[Na+]` |
| `RDKit_FragmentParent` | — | Returns the largest fragment of the cleaned-up molecule. | `CC(C)Cc1ccc(C(C)C(=O)[O-])cc1` |
| `RDKit_IsotopeParent` | — | Returns the molecule with its isotope labels removed. | `CC(C)Cc1ccc(C(C)C(=O)[O-])cc1.[Na+]` |
| `RDKit_LargestFragment` | — | Returns the largest fragment, discarding salts and solvents. | `CC(C)Cc1ccc(C(C)C(=O)[O-])cc1` |
| `RDKit_Normalize` | — | Rewrites functional groups drawn in an unusual way into the usual one. | `CC(C)Cc1ccc(C(C)C(=O)[O-])cc1.[Na+]` |
| `RDKit_Reionize` | — | Moves the charges to the atoms that should carry them. | `CC(C)Cc1ccc(C(C)C(=O)[O-])cc1.[Na+]` |
| `RDKit_StereoParent` | — | Returns the molecule with its stereochemistry removed. | `CC(C)Cc1ccc(C(C)C(=O)[O-])cc1.[Na+]` |
| `RDKit_StripMol` | — | Removes the salts and returns the SMILES of what is left. | `CC(C)Cc1ccc(C(C)C(=O)[O-])cc1` |
| `RDKit_SuperParent` | — | Returns the neutral, isotope-free, stereochemistry-free canonical tautomer of the largest fragment: every normalization at once. | `CC(C)Cc1ccc(C(C)C(=O)O)cc1` |
| `RDKit_TautomerParent` | — | Returns the canonical tautomer of the largest fragment. | `O=c1cccc[nH]1` |
| `RDKit_Uncharge` | — | Neutralizes the molecule by adding or removing protons. | `CC(C)Cc1ccc(C(C)C(=O)[O-])cc1.[Na+]` |

Mass to composition
-------------------

The question a mass spectrum leaves you with. The search counts atoms, so it
would offer C5H145 beside C13H18O2 -- both weigh 206.13 -- and every candidate is
weighed against the bonds its atoms can actually make before it is passed on. The
list comes back closest first, and RDKit_Spill spreads it over the
cells beside it. Both add-ins answer identically.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_FormulaFromMass` | tolerance, elements | Returns the one composition closest to a measured mass. | `C13H18O2` |
| `RDKit_FormulasFromMass` | tolerance, elements | Returns the compositions that match a measured mass, closest first. | `["C13H18O2", "C6H18N6S"]` |
| `RDKit_MassOfFormula` | — | Returns the monoisotopic mass of a composition such as "C13H18O2". | `206.131` |

Mass and composition
--------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_ExactMolWt` | — | Returns the exact molecular weight. | `206.131` |
| `RDKit_FormalCharge` | — | Returns the net formal charge. | `0` |
| `RDKit_HeavyAtomMolWt` | — | The average molecular weight of the molecule ignoring hydrogens. | `188.141` |
| `RDKit_MolMR` | — | Returns the Crippen molar refractivity. | `61.0348` |
| `RDKit_MolWt` | — | Returns the average molecular weight. | `206.285` |
| `RDKit_NumRadicalElectrons` | — | The number of radical electrons the molecule has. | `0` |
| `RDKit_NumValenceElectrons` | — | The number of valence electrons the molecule has. | `82` |

Lipophilicity and solubility
----------------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_LabuteASA` | — | Returns the Labute approximate surface area. | `90.9418` |
| `RDKit_MolLogP` | — | Returns the Crippen logP. | `3.0732` |
| `RDKit_QED` | — | Returns the quantitative estimate of drug-likeness. | `0.8216` |
| `RDKit_TPSA` | — | Returns the topological polar surface area. | `37.3` |

Counting what is there
----------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_HeavyAtomCount` | — | Number of heavy atoms a molecule. | `15` |
| `RDKit_NHOHCount` | — | Number of NHs or OHs. | `1` |
| `RDKit_NOCount` | — | Number of Nitrogens and Oxygens. | `2` |
| `RDKit_NumAliphaticCarbocycles` | — | Returns the number of aliphatic carbocycles. | `0` |
| `RDKit_NumAliphaticHeterocycles` | — | Returns the number of aliphatic heterocycles. | `0` |
| `RDKit_NumAliphaticRings` | — | Returns the number of aliphatic rings. | `0` |
| `RDKit_NumAmideBonds` | — | Returns the number of amide bonds. | `0` |
| `RDKit_NumAromaticCarbocycles` | — | Returns the number of aromatic carbocycles. | `1` |
| `RDKit_NumAromaticHeterocycles` | — | Returns the number of aromatic heterocycles. | `0` |
| `RDKit_NumAromaticRings` | — | Returns the number of aromatic rings. | `1` |
| `RDKit_NumAtoms` | — | Returns the number of atoms. | `15` |
| `RDKit_NumAtomStereoCenters` | — | Returns the number of atom stereocentres. | `1` |
| `RDKit_NumBonds` | — | Returns the number of bonds. | `15` |
| `RDKit_NumBridgeheadAtoms` | — | Returns the number of bridgehead atoms. | `0` |
| `RDKit_NumHAcceptors` | — | Number of Hydrogen Bond Acceptors. | `1` |
| `RDKit_NumHBA` | — | Returns the number of hydrogen bond acceptors. | `1` |
| `RDKit_NumHBD` | — | Returns the number of hydrogen bond donors. | `1` |
| `RDKit_NumHDonors` | — | Number of Hydrogen Bond Donors. | `1` |
| `RDKit_NumHeavyAtoms` | — | Returns the number of heavy atoms. | `15` |
| `RDKit_NumHeteroatoms` | — | Returns the number of heteroatoms. | `2` |
| `RDKit_NumHeterocycles` | — | Returns the number of heterocycles. | `0` |
| `RDKit_NumLipinskiHBA` | — | Returns the number of Lipinski hydrogen bond acceptors. | `2` |
| `RDKit_NumLipinskiHBD` | — | Returns the number of Lipinski hydrogen bond donors. | `1` |
| `RDKit_NumRings` | — | Returns the number of rings. | `1` |
| `RDKit_NumRotatableBonds` | — | Returns the number of rotatable bonds. | `4` |
| `RDKit_NumSaturatedCarbocycles` | — | Returns the number of saturated carbocycles. | `0` |
| `RDKit_NumSaturatedHeterocycles` | — | Returns the number of saturated heterocycles. | `0` |
| `RDKit_NumSaturatedRings` | — | Returns the number of saturated rings. | `0` |
| `RDKit_NumSpiroAtoms` | — | Returns the number of spiro atoms. | `0` |
| `RDKit_NumUnspecifiedAtomStereoCenters` | — | Returns the number of unspecified atom stereocentres. | `1` |
| `RDKit_RingCount` | — | Returns RingCount. | `1` |

Shape and branching indices
---------------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_BalabanJ` | — | Calculate Balaban's J value for a molecule. | `2.75904` |
| `RDKit_BertzCT` | — | A topological index meant to quantify "complexity" of molecules. | `324.894` |
| `RDKit_Chi0` | — | From equations (1),(9) and (10) of Rev. Comp. Chem. vol 2, 367-422, (1991). | `11.4223` |
| `RDKit_Chi0n` | — | Returns Chi0n. | `9.52667` |
| `RDKit_Chi0v` | — | Returns Chi0v. | `9.52667` |
| `RDKit_Chi1` | — | From equations (1),(11) and (12) of Rev. Comp. Chem. vol 2, 367-422, (1991). | `7.00291` |
| `RDKit_Chi1n` | — | Returns Chi1n. | `5.3203` |
| `RDKit_Chi1v` | — | Returns Chi1v. | `5.3203` |
| `RDKit_Chi2n` | — | Returns Chi2n. | `4.39948` |
| `RDKit_Chi2v` | — | Returns Chi2v. | `4.39948` |
| `RDKit_Chi3n` | — | Returns Chi3n. | `2.4941` |
| `RDKit_Chi3v` | — | Returns Chi3v. | `2.4941` |
| `RDKit_Chi4n` | — | Returns Chi4n. | `1.55638` |
| `RDKit_Chi4v` | — | Returns Chi4v. | `1.55638` |
| `RDKit_ChiNn` | **n** | Returns the order-n Chi index over the simple graph. | `4.39948` |
| `RDKit_ChiNv` | **n** | Returns the order-n valence Chi index. | `4.39948` |
| `RDKit_HallKierAlpha` | — | Returns the Hall-Kier alpha. | `-1.31` |
| `RDKit_Kappa1` | — | Returns Kappa1. | `11.763` |
| `RDKit_Kappa2` | — | Returns Kappa2. | `4.96446` |
| `RDKit_Kappa3` | — | Returns Kappa3. | `3.38763` |
| `RDKit_Phi` | — | Returns Phi. | `3.89314` |
| `RDKit_SPS` | — | Calculates the SpacialScore descriptor. By default, the score is normalized by the number of heavy atoms (nSPS) resulting in a float value,. | `12.8` |

The example used `2` for `RDKit_ChiNn`; `2` for `RDKit_ChiNv`.

Partial charges and electronic state
------------------------------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_AvgIpc` | — | This returns the average information content of the coefficients of the characteristic. | `2.16551` |
| `RDKit_Ipc` | — | This returns the information content of the coefficients of the characteristic. | `1862.34` |
| `RDKit_MaxAbsEStateIndex` | — | Returns MaxAbsEStateIndex. | `10.7624` |
| `RDKit_MaxAbsPartialCharge` | — | Returns MaxAbsPartialCharge. | `0.480789` |
| `RDKit_MaxEStateIndex` | — | Returns MaxEStateIndex. | `10.7624` |
| `RDKit_MaxPartialCharge` | — | Returns MaxPartialCharge. | `0.310185` |
| `RDKit_MinAbsEStateIndex` | — | Returns MinAbsEStateIndex. | `0.418426` |
| `RDKit_MinAbsPartialCharge` | — | Returns MinAbsPartialCharge. | `0.310185` |
| `RDKit_MinEStateIndex` | — | Returns MinEStateIndex. | `-0.771658` |
| `RDKit_MinPartialCharge` | — | Returns MinPartialCharge. | `-0.480789` |

Surface-area contributions (VSA)
--------------------------------

Surface area split into bins by some atomic property: `SlogP_VSA` by
lipophilicity, `SMR_VSA` by refractivity, `PEOE_VSA` by partial charge,
`EState_VSA` and `VSA_EState` by electrotopological state. Each bin is a
separate function, which is why there are 57.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_EState_VSA1` | — | EState VSA Descriptor 1 (-inf < x <  -0.39). | `11.8872` |
| `RDKit_EState_VSA10` | — | EState VSA Descriptor 10 ( 9.17 <= x <  15.00). | `4.79454` |
| `RDKit_EState_VSA11` | — | EState VSA Descriptor 11 ( 15.00 <= x < inf). | `0` |
| `RDKit_EState_VSA2` | — | EState VSA Descriptor 2 ( -0.39 <= x <  0.29). | `0` |
| `RDKit_EState_VSA3` | — | EState VSA Descriptor 3 ( 0.29 <= x <  0.72). | `5.91791` |
| `RDKit_EState_VSA4` | — | EState VSA Descriptor 4 ( 0.72 <= x <  1.17). | `11.9843` |
| `RDKit_EState_VSA5` | — | EState VSA Descriptor 5 ( 1.17 <= x <  1.54). | `5.56345` |
| `RDKit_EState_VSA6` | — | EState VSA Descriptor 6 ( 1.54 <= x <  1.81). | `6.92374` |
| `RDKit_EState_VSA7` | — | EState VSA Descriptor 7 ( 1.81 <= x <  2.05). | `24.2655` |
| `RDKit_EState_VSA8` | — | EState VSA Descriptor 8 ( 2.05 <= x <  4.69). | `13.8475` |
| `RDKit_EState_VSA9` | — | EState VSA Descriptor 9 ( 4.69 <= x <  9.17). | `5.10653` |
| `RDKit_PEOE_VSA1` | — | MOE Charge VSA Descriptor 1 (-inf < x < -0.30). | `5.10653` |
| `RDKit_PEOE_VSA10` | — | MOE Charge VSA Descriptor 10 ( 0.10 <= x <  0.15). | `0` |
| `RDKit_PEOE_VSA11` | — | MOE Charge VSA Descriptor 11 ( 0.15 <= x <  0.20). | `0` |
| `RDKit_PEOE_VSA12` | — | MOE Charge VSA Descriptor 12 ( 0.20 <= x <  0.25). | `0` |
| `RDKit_PEOE_VSA13` | — | MOE Charge VSA Descriptor 13 ( 0.25 <= x <  0.30). | `0` |
| `RDKit_PEOE_VSA14` | — | MOE Charge VSA Descriptor 14 ( 0.30 <= x < inf). | `5.96931` |
| `RDKit_PEOE_VSA2` | — | MOE Charge VSA Descriptor 2 (-0.30 <= x < -0.25). | `4.79454` |
| `RDKit_PEOE_VSA3` | — | MOE Charge VSA Descriptor 3 (-0.25 <= x < -0.20). | `0` |
| `RDKit_PEOE_VSA4` | — | MOE Charge VSA Descriptor 4 (-0.20 <= x < -0.15). | `0` |
| `RDKit_PEOE_VSA5` | — | MOE Charge VSA Descriptor 5 (-0.15 <= x < -0.10). | `0` |
| `RDKit_PEOE_VSA6` | — | MOE Charge VSA Descriptor 6 (-0.10 <= x < -0.05). | `38.1129` |
| `RDKit_PEOE_VSA7` | — | MOE Charge VSA Descriptor 7 (-0.05 <= x <  0.00). | `30.3894` |
| `RDKit_PEOE_VSA8` | — | MOE Charge VSA Descriptor 8 ( 0.00 <= x <  0.05). | `0` |
| `RDKit_PEOE_VSA9` | — | MOE Charge VSA Descriptor 9 ( 0.05 <= x <  0.10). | `5.91791` |
| `RDKit_SlogP_VSA1` | — | MOE logP VSA Descriptor 1 (-inf < x < -0.40). | `0` |
| `RDKit_SlogP_VSA10` | — | MOE logP VSA Descriptor 10 ( 0.40 <= x <  0.50). | `0` |
| `RDKit_SlogP_VSA11` | — | MOE logP VSA Descriptor 11 ( 0.50 <= x <  0.60). | `0` |
| `RDKit_SlogP_VSA12` | — | MOE logP VSA Descriptor 12 ( 0.60 <= x < inf). | `0` |
| `RDKit_SlogP_VSA2` | — | MOE logP VSA Descriptor 2 (-0.40 <= x < -0.20). | `11.0758` |
| `RDKit_SlogP_VSA3` | — | MOE logP VSA Descriptor 3 (-0.20 <= x <  0.00). | `11.2154` |
| `RDKit_SlogP_VSA4` | — | MOE logP VSA Descriptor 4 ( 0.00 <= x <  0.10). | `5.91791` |
| `RDKit_SlogP_VSA5` | — | MOE logP VSA Descriptor 5 ( 0.10 <= x <  0.15). | `37.816` |
| `RDKit_SlogP_VSA6` | — | MOE logP VSA Descriptor 6 ( 0.15 <= x <  0.20). | `24.2655` |
| `RDKit_SlogP_VSA7` | — | MOE logP VSA Descriptor 7 ( 0.20 <= x <  0.25). | `0` |
| `RDKit_SlogP_VSA8` | — | MOE logP VSA Descriptor 8 ( 0.25 <= x <  0.30). | `0` |
| `RDKit_SlogP_VSA9` | — | MOE logP VSA Descriptor 9 ( 0.30 <= x <  0.40). | `0` |
| `RDKit_SMR_VSA1` | — | MOE MR VSA Descriptor 1 (-inf < x <  1.29). | `9.90106` |
| `RDKit_SMR_VSA10` | — | MOE MR VSA Descriptor 10 ( 4.00 <= x < inf). | `5.96931` |
| `RDKit_SMR_VSA2` | — | MOE MR VSA Descriptor 2 ( 1.29 <= x <  1.82). | `0` |
| `RDKit_SMR_VSA3` | — | MOE MR VSA Descriptor 3 ( 1.82 <= x <  2.24). | `0` |
| `RDKit_SMR_VSA4` | — | MOE MR VSA Descriptor 4 ( 2.24 <= x <  2.45). | `5.91791` |
| `RDKit_SMR_VSA5` | — | MOE MR VSA Descriptor 5 ( 2.45 <= x <  2.75). | `33.1099` |
| `RDKit_SMR_VSA6` | — | MOE MR VSA Descriptor 6 ( 2.75 <= x <  3.05). | `0` |
| `RDKit_SMR_VSA7` | — | MOE MR VSA Descriptor 7 ( 3.05 <= x <  3.63). | `35.3924` |
| `RDKit_SMR_VSA8` | — | MOE MR VSA Descriptor 8 ( 3.63 <= x <  3.80). | `0` |
| `RDKit_SMR_VSA9` | — | MOE MR VSA Descriptor 9 ( 3.80 <= x <  4.00). | `0` |
| `RDKit_VSA_EState1` | — | VSA EState Descriptor 1 (-inf < x <  4.78). | `0` |
| `RDKit_VSA_EState10` | — | VSA EState Descriptor 10 ( 11.00 <= x < inf). | `0` |
| `RDKit_VSA_EState2` | — | VSA EState Descriptor 2 ( 4.78 <= x <  5.00). | `10.7624` |
| `RDKit_VSA_EState3` | — | VSA EState Descriptor 3 ( 5.00 <= x <  5.41). | `8.85016` |
| `RDKit_VSA_EState4` | — | VSA EState Descriptor 4 ( 5.41 <= x <  5.74). | `2.14013` |
| `RDKit_VSA_EState5` | — | VSA EState Descriptor 5 ( 5.74 <= x <  6.00). | `-0.55791` |
| `RDKit_VSA_EState6` | — | VSA EState Descriptor 6 ( 6.00 <= x <  6.07). | `7.87157` |
| `RDKit_VSA_EState7` | — | VSA EState Descriptor 7 ( 6.07 <= x <  6.45). | `1.04339` |
| `RDKit_VSA_EState8` | — | VSA EState Descriptor 8 ( 6.45 <= x <  7.00). | `6.0569` |
| `RDKit_VSA_EState9` | — | VSA EState Descriptor 9 ( 7.00 <= x <  11.00). | `0` |

Fragment counts
---------------

RDKit's built-in substructure counts, each one a named functional group. All 85
work the same way: they count how many times the group occurs.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_fr_Al_COO` | — | Number of aliphatic carboxylic acids. | `1` |
| `RDKit_fr_Al_OH` | — | Number of aliphatic hydroxyl groups. | `0` |
| `RDKit_fr_Al_OH_noTert` | — | Number of aliphatic hydroxyl groups excluding tert-OH. | `0` |
| `RDKit_fr_aldehyde` | — | Number of aldehydes. | `0` |
| `RDKit_fr_alkyl_carbamate` | — | Number of alkyl carbamates (subject to hydrolysis). | `0` |
| `RDKit_fr_alkyl_halide` | — | Number of alkyl halides. | `0` |
| `RDKit_fr_allylic_oxid` | — | Number of allylic oxidation sites excluding steroid dienone. | `0` |
| `RDKit_fr_amide` | — | Number of amides. | `0` |
| `RDKit_fr_amidine` | — | Number of amidine groups. | `0` |
| `RDKit_fr_aniline` | — | Number of anilines. | `0` |
| `RDKit_fr_Ar_COO` | — | Number of aromatic carboxylic acids. | `0` |
| `RDKit_fr_Ar_N` | — | Number of aromatic nitrogens. | `0` |
| `RDKit_fr_Ar_NH` | — | Number of aromatic amines. | `0` |
| `RDKit_fr_Ar_OH` | — | Number of aromatic hydroxyl groups. | `0` |
| `RDKit_fr_ArN` | — | Number of N functional groups attached to aromatics. | `0` |
| `RDKit_fr_aryl_methyl` | — | Number of aryl methyl sites for hydroxylation. | `0` |
| `RDKit_fr_azide` | — | Number of azide groups. | `0` |
| `RDKit_fr_azo` | — | Number of azo groups. | `0` |
| `RDKit_fr_barbitur` | — | Number of barbiturate groups. | `0` |
| `RDKit_fr_benzene` | — | Number of benzene rings. | `1` |
| `RDKit_fr_benzodiazepine` | — | Number of benzodiazepines with no additional fused rings. | `0` |
| `RDKit_fr_bicyclic` | — | Bicyclic. | `0` |
| `RDKit_fr_C_O` | — | Number of carbonyl O. | `1` |
| `RDKit_fr_C_O_noCOO` | — | Number of carbonyl O, excluding COOH. | `0` |
| `RDKit_fr_C_S` | — | Number of thiocarbonyl. | `0` |
| `RDKit_fr_COO` | — | Number of carboxylic acids. | `1` |
| `RDKit_fr_COO2` | — | Number of carboxylic acids. | `1` |
| `RDKit_fr_diazo` | — | Number of diazo groups. | `0` |
| `RDKit_fr_dihydropyridine` | — | Number of dihydropyridines. | `0` |
| `RDKit_fr_epoxide` | — | Number of epoxide rings. | `0` |
| `RDKit_fr_ester` | — | Number of esters. | `0` |
| `RDKit_fr_ether` | — | Number of ether oxygens (including phenoxy). | `0` |
| `RDKit_fr_furan` | — | Number of furan rings. | `0` |
| `RDKit_fr_guanido` | — | Number of guanidine groups. | `0` |
| `RDKit_fr_halogen` | — | Number of halogens. | `0` |
| `RDKit_fr_hdrzine` | — | Number of hydrazine groups. | `0` |
| `RDKit_fr_hdrzone` | — | Number of hydrazone groups. | `0` |
| `RDKit_fr_HOCCN` | — | Number of C(OH)CCN-Ctert-alkyl or  C(OH)CCNcyclic. | `0` |
| `RDKit_fr_imidazole` | — | Number of imidazole rings. | `0` |
| `RDKit_fr_imide` | — | Number of imide groups. | `0` |
| `RDKit_fr_Imine` | — | Number of Imines. | `0` |
| `RDKit_fr_isocyan` | — | Number of isocyanates. | `0` |
| `RDKit_fr_isothiocyan` | — | Number of isothiocyanates. | `0` |
| `RDKit_fr_ketone` | — | Number of ketones. | `0` |
| `RDKit_fr_ketone_Topliss` | — | Number of ketones excluding diaryl, a,b-unsat. dienones, heteroatom on Calpha. | `0` |
| `RDKit_fr_lactam` | — | Number of beta lactams. | `0` |
| `RDKit_fr_lactone` | — | Number of cyclic esters (lactones). | `0` |
| `RDKit_fr_methoxy` | — | Number of methoxy groups -OCH3. | `0` |
| `RDKit_fr_morpholine` | — | Number of morpholine rings. | `0` |
| `RDKit_fr_N_O` | — | Number of hydroxylamine groups. | `0` |
| `RDKit_fr_Ndealkylation1` | — | Number of XCCNR groups. | `0` |
| `RDKit_fr_Ndealkylation2` | — | Number of tert-alicyclic amines (no heteroatoms, not quinine-like bridged N). | `0` |
| `RDKit_fr_NH0` | — | Number of Tertiary amines. | `0` |
| `RDKit_fr_NH1` | — | Number of Secondary amines. | `0` |
| `RDKit_fr_NH2` | — | Number of Primary amines. | `0` |
| `RDKit_fr_Nhpyrrole` | — | Number of H-pyrrole nitrogens. | `0` |
| `RDKit_fr_nitrile` | — | Number of nitriles. | `0` |
| `RDKit_fr_nitro` | — | Number of nitro groups. | `0` |
| `RDKit_fr_nitro_arom` | — | Number of nitro benzene ring substituents. | `0` |
| `RDKit_fr_nitro_arom_nonortho` | — | Number of non-ortho nitro benzene ring substituents. | `0` |
| `RDKit_fr_nitroso` | — | Number of nitroso groups, excluding NO2. | `0` |
| `RDKit_fr_oxazole` | — | Number of oxazole rings. | `0` |
| `RDKit_fr_oxime` | — | Number of oxime groups. | `0` |
| `RDKit_fr_para_hydroxylation` | — | Number of para-hydroxylation sites. | `0` |
| `RDKit_fr_phenol` | — | Number of phenols. | `0` |
| `RDKit_fr_phenol_noOrthoHbond` | — | Number of phenolic OH excluding ortho intramolecular Hbond substituents. | `0` |
| `RDKit_fr_phos_acid` | — | Number of phosphoric acid groups. | `0` |
| `RDKit_fr_phos_ester` | — | Number of phosphoric ester groups. | `0` |
| `RDKit_fr_piperdine` | — | Number of piperdine rings. | `0` |
| `RDKit_fr_piperzine` | — | Number of piperzine rings. | `0` |
| `RDKit_fr_priamide` | — | Number of primary amides. | `0` |
| `RDKit_fr_prisulfonamd` | — | Number of primary sulfonamides. | `0` |
| `RDKit_fr_pyridine` | — | Number of pyridine rings. | `0` |
| `RDKit_fr_quatN` | — | Number of quaternary nitrogens. | `0` |
| `RDKit_fr_SH` | — | Number of thiol groups. | `0` |
| `RDKit_fr_sulfide` | — | Number of thioether. | `0` |
| `RDKit_fr_sulfonamd` | — | Number of sulfonamides. | `0` |
| `RDKit_fr_sulfone` | — | Number of sulfone groups. | `0` |
| `RDKit_fr_term_acetylene` | — | Number of terminal acetylenes. | `0` |
| `RDKit_fr_tetrazole` | — | Number of tetrazole rings. | `0` |
| `RDKit_fr_thiazole` | — | Number of thiazole rings. | `0` |
| `RDKit_fr_thiocyan` | — | Number of thiocyanates. | `0` |
| `RDKit_fr_thiophene` | — | Number of thiophene rings. | `0` |
| `RDKit_fr_unbrch_alkane` | — | Number of unbranched alkanes  of at least 4 members (excludes halogenated alkanes). | `0` |
| `RDKit_fr_urea` | — | Number of urea groups. | `0` |

Fingerprints
------------

Feed two of them to one of the similarity functions. The examples are
truncated.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_AtomPairFingerprint` | — | Returns the atom pair fingerprint, as counts. | `{"size":8388608,"nonzero":{541730:1,541736:2,…` |
| `RDKit_HashedAtomPairFingerprint` | — | Returns the hashed atom pair fingerprint. | `100010000000000000000000000000001000000000001…` |
| `RDKit_HashedTopologicalTorsionFingerprint` | — | Returns the hashed topological torsion fingerprint. | `000000000000000000000000000000000000000000000…` |
| `RDKit_LayeredFingerprint` | — | Returns the layered fingerprint. | `000000000000000000001000000010100000000100001…` |
| `RDKit_MACCSKeysFingerprint` | — | Returns the MACCS keys fingerprint. | `000000000000000000000000000000000000000000000…` |
| `RDKit_MorganFingerprint` | radius, nBits | Returns the Morgan (circular) fingerprint. | `010000000000000000000000000000000000000000000…` |
| `RDKit_PatternFingerprint` | — | Returns the pattern fingerprint. | `000000000000000000000000001000000000000100000…` |
| `RDKit_RDKFingerprint` | — | Returns the RDKit fingerprint. | `000000000000100000010000000001000000000000000…` |
| `RDKit_TopologicalTorsionFingerprint` | — | Returns the topological torsion fingerprint, as counts. | `{"size":68719476735,"nonzero":{5513433633:2,5…` |

Similarity
----------

Takes two fingerprints, not two molecules. The example compares ibuprofen with
aspirin, both as `RDKit_MorganFingerprint`.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_AllBitSimilarity` | **fingerprint2** | Returns the all-bit similarity. | `0.983887` |
| `RDKit_AsymmetricSimilarity` | **fingerprint2** | Returns the asymmetric similarity. | `0.333333` |
| `RDKit_BraunBlanquetSimilarity` | **fingerprint2** | Returns the Braun-Blanquet similarity. | `0.32` |
| `RDKit_CosineSimilarity` | **fingerprint2** | Returns the cosine similarity. | `0.326599` |
| `RDKit_DiceSimilarity` | **fingerprint2** | Returns the Dice similarity. | `0.326531` |
| `RDKit_KulczynskiSimilarity` | **fingerprint2** | Returns the Kulczynski similarity. | `0.326667` |
| `RDKit_McConnaugheySimilarity` | **fingerprint2** | Returns the McConnaughey similarity. | `-0.346667` |
| `RDKit_OnBitSimilarity` | **fingerprint2** | Returns the on-bit similarity. | `0.195122` |
| `RDKit_RogotGoldbergSimilarity` | **fingerprint2** | Returns the Rogot-Goldberg similarity. | `0.659188` |
| `RDKit_RusselSimilarity` | **fingerprint2** | Returns the Russel similarity. | `0.00390625` |
| `RDKit_SokalSimilarity` | **fingerprint2** | Returns the Sokal similarity. | `0.108108` |
| `RDKit_TanimotoSimilarity` | **fingerprint2** | Returns the Tanimoto similarity. | `0.195122` |
| `RDKit_TverskySimilarity` | **fingerprint2**, **a**, **b** | Returns the Tversky similarity. | `0.326531` |

The example used a `0.5`, b `0.5` for `RDKit_TverskySimilarity`.

Three dimensions
----------------

These read a geometry, so a flat structure gets a refusal rather than a number.
Build coordinates with `RDKit_EmbedMolecule`, whose third argument settles them
with the MMFF force field; the examples were run on
`RDKit_EmbedMolecule("CC(C)Cc1ccc(cc1)C(C)C(=O)O", , TRUE)`.

The five that answer with many values take an optional index, counted from 1, so
that one number can be had without cutting it out of a 273-element array:
`=RDKit_WHIM(A1, 2)`.

`RDKit_MMFFOptimize` and `RDKit_UFFOptimize` settle a geometry that already
exists; neither invents one. They keep the hydrogens, which the force field
pushes on and the descriptors measure. MMFF94 is the default, and "MMFF94s" asks
for the variant that holds a delocalized nitrogen flat -- the same for a molecule
with no such nitrogen, a few tenths of an angstrom apart for an amide.

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_Asphericity` | — | Returns the asphericity: 0 for a sphere, 1 for a line. Needs 3D coordinates. | `0.51015` |
| `RDKit_AUTOCORR3D` | index | Returns the 3D autocorrelation descriptors. Needs 3D coordinates; 80 values. | `[0.078, 0.241, 0.445, 0.635, 0.615, 0.587, 0.…` |
| `RDKit_Eccentricity` | — | Returns the eccentricity: 0 for a sphere, 1 for a line. Needs 3D coordinates. | `0.978316` |
| `RDKit_GETAWAY` | index | Returns the GETAWAY descriptors, from the molecular influence matrix. Needs 3D coordinates; 273 values. | `[52.603, 0.898, 4.854, 7.721, 3, 2.026, 2.453…` |
| `RDKit_InertialShapeFactor` | — | Returns the inertial shape factor, PMI2 over PMI1 times PMI3. Needs 3D coordinates. | `0.00240001` |
| `RDKit_MMFFOptimize` | maxIterations, variant | Settles 3D coordinates with the MMFF force field, MMFF94 unless asked otherwise, and returns the MOL block. | `(MOL block, 70 lines)` |
| `RDKit_MORSE` | index | Returns the 3D-MoRSE descriptors, the molecule's scattering curve. Needs 3D coordinates; 224 values. | `[528, 33.047, -2.105, 1.642, -4.229, -2.734, …` |
| `RDKit_NPR1` | — | Returns the first normalized principal moments ratio, PMI1/PMI3. Needs 3D coordinates. | `0.207117` |
| `RDKit_NPR2` | — | Returns the second normalized principal moments ratio, PMI2/PMI3. Needs 3D coordinates. | `0.962574` |
| `RDKit_PBF` | — | Returns the plane of best fit: how far, on average, the atoms lie from the plane that fits them best. Needs 3D coordinates. | `1.00305` |
| `RDKit_PMI1` | — | Returns the first principal moment of inertia, the smallest. Needs 3D coordinates. | `401.07` |
| `RDKit_PMI2` | — | Returns the second principal moment of inertia. Needs 3D coordinates. | `1863.97` |
| `RDKit_PMI3` | — | Returns the third principal moment of inertia, the largest. Needs 3D coordinates. | `1936.44` |
| `RDKit_RadiusOfGyration` | — | Returns the radius of gyration: how far the mass spreads from the centre. Needs 3D coordinates. | `3.19119` |
| `RDKit_RDF` | index | Returns the radial distribution function descriptors. Needs 3D coordinates; 210 values. | `[7.961, 8.816, 2.995, 28.325, 11.723, 22.312,…` |
| `RDKit_SpherocityIndex` | — | Returns the spherocity index: 1 for a sphere. Needs 3D coordinates. | `0.336267` |
| `RDKit_UFFOptimize` | maxIterations | Settles 3D coordinates with the UFF force field and returns the MOL block. | `(MOL block, 70 lines)` |
| `RDKit_WHIM` | index | Returns the WHIM descriptors: size, shape, symmetry and atom distribution, from the molecule's own axes. Needs 3D coordinates; 114 values. | `[9.691, 1.563, 1.421, 0.765, 0.123, 0.165, 0.…` |

Everything else
---------------

| Function | Other arguments | What it answers | Example answer |
|---|---|---|---|
| `RDKit_AUTOCORR2D` | index | Returns the 2D autocorrelation descriptors; 192 values. | `[2.813, 3.111, 3.06, 2.908, 2.662, 2.159, 2.0…` |
| `RDKit_BCUT2D_CHGHI` | — | Returns BCUT2D_CHGHI. | `2.12354` |
| `RDKit_BCUT2D_CHGLO` | — | Returns BCUT2D_CHGLO. | `-2.08576` |
| `RDKit_BCUT2D_LOGPHI` | — | Returns BCUT2D_LOGPHI. | `2.16889` |
| `RDKit_BCUT2D_LOGPLOW` | — | Returns BCUT2D_LOGPLOW. | `-2.0688` |
| `RDKit_BCUT2D_MRHI` | — | Returns BCUT2D_MRHI. | `5.74977` |
| `RDKit_BCUT2D_MRLOW` | — | Returns BCUT2D_MRLOW. | `-0.137862` |
| `RDKit_BCUT2D_MWHI` | — | Returns BCUT2D_MWHI. | `16.3664` |
| `RDKit_BCUT2D_MWLOW` | — | Returns BCUT2D_MWLOW. | `9.96847` |
| `RDKit_FpDensityMorgan1` | — | Returns FpDensityMorgan1. | `1.2` |
| `RDKit_FpDensityMorgan2` | — | Returns FpDensityMorgan2. | `1.73333` |
| `RDKit_FpDensityMorgan3` | — | Returns FpDensityMorgan3. | `2.13333` |
| `RDKit_FractionCSP3` | — | Returns the fraction of sp3 carbons. | `0.461538` |
| `RDKit_InchiKey` | — | Returns the InChIKey. | `HEFNNWSXXWATRW-UHFFFAOYSA-N` |
| `RDKit_RunReactionSmiles` | **reactants** | Applies a reaction SMARTS to the reactants. | `CCc1ccccc1` |

The example used reaction `"[C:1]>>[C:1]C"`, reactants `"Cc1ccccc1"` for `RDKit_RunReactionSmiles`.


From the add-in rather than the toolkit
---------------------------------------

| Function | What it answers |
|---|---|
| `RDKit(name, molecule, ...)` | Calls any function above by name, so the name can come from a cell. `=RDKit("XLogP", A1)` is the same question as `=RDKit_XLogP(A1)`. |
| `RDKit_Diagnostics()` | How many functions are registered, which toolkit version answers them, whether it is running, and the last problem it reported. The first thing to look at when something is wrong. |
| `RDKit_Spill(value, [down])` | Spreads a JSON list over the cells beside it. A list of lists becomes a table, one row each, squared off with blanks. `down` turns a plain list on its side. Needs Excel 365. |
