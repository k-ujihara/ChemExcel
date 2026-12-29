/*
 * MIT License
 *
 * Copyright (c) 2018-2026 Kazuya Ujihara
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in all
 * copies or substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
 * SOFTWARE.
 */

package chemexcel.worker;

import com.google.gson.JsonArray;

import java.util.List;

import org.openscience.cdk.DefaultChemObjectBuilder;
import org.openscience.cdk.config.Isotopes;
import org.openscience.cdk.interfaces.IAtom;
import org.openscience.cdk.fingerprint.AtomPairs2DFingerprinter;
import org.openscience.cdk.fingerprint.CircularFingerprinter;
import org.openscience.cdk.fingerprint.EStateFingerprinter;
import org.openscience.cdk.fingerprint.ExtendedFingerprinter;
import org.openscience.cdk.fingerprint.Fingerprinter;
import org.openscience.cdk.fingerprint.IBitFingerprint;
import org.openscience.cdk.fingerprint.IFingerprinter;
import org.openscience.cdk.fingerprint.KlekotaRothFingerprinter;
import org.openscience.cdk.fingerprint.LingoFingerprinter;
import org.openscience.cdk.fingerprint.MACCSFingerprinter;
import org.openscience.cdk.fingerprint.PubchemFingerprinter;
import org.openscience.cdk.fingerprint.ShortestPathFingerprinter;
import org.openscience.cdk.fingerprint.SubstructureFingerprinter;
import org.openscience.cdk.inchi.InChIGenerator;
import org.openscience.cdk.inchi.InChIGeneratorFactory;
import org.openscience.cdk.isomorphism.Mappings;
import org.openscience.cdk.interfaces.IAtomContainer;
import org.openscience.cdk.isomorphism.Transform;
import org.openscience.cdk.qsar.DescriptorValue;
import org.openscience.cdk.qsar.IMolecularDescriptor;
import org.openscience.cdk.qsar.descriptors.molecular.*;
import org.openscience.cdk.qsar.result.DoubleArrayResult;
import org.openscience.cdk.qsar.result.IDescriptorResult;
import org.openscience.cdk.similarity.Tanimoto;
import org.openscience.cdk.smarts.SmartsPattern;
import org.openscience.cdk.tools.manipulator.AtomContainerManipulator;

import java.util.BitSet;

import uk.ac.cam.ch.wwmm.opsin.NameToStructure;

/**
 * Every CDK and OPSIN function CDK-Excel offers, and how each is computed.
 *
 * <p>This is the one place a function is defined: its worksheet name, the text Excel
 * shows for it, and the CDK call behind it. The add-in learns the list from the manifest
 * the build dumps here, so nothing has to be declared twice.
 */
public final class CdkFunctions {

    private CdkFunctions() {
    }

    /** Makes a descriptor; called once, the first time the function is used. */
    private interface DescriptorFactory {
        IMolecularDescriptor create() throws Exception;
    }

    /** Work a descriptor needs done on the molecule before it can be calculated. */
    private interface Preparation {
        void apply(IAtomContainer molecule) throws Exception;
    }

    /** Makes a fingerprinter; called once, the first time the function is used. */
    private interface FingerprinterFactory {
        IFingerprinter create() throws Exception;
    }

    public static Registry createRegistry() {
        Registry registry = new Registry("CDK", cdkVersion());
        addDescriptors(registry);
        addMolecularProperties(registry);
        addFingerprints(registry);
        addSimilarity(registry);
        addOpsin(registry);
        Depiction.register(registry);
        SdfSession.register(registry);
        return registry;
    }

    private static String cdkVersion() {
        try {
            String version = org.openscience.cdk.CDK.getVersion();
            return version == null ? "unknown" : version;
        } catch (Throwable e) {
            return "unknown";
        }
    }

    // ------------------------------------------------------------------
    // Descriptors
    // ------------------------------------------------------------------

    private static void addDescriptors(Registry registry) {
        descriptor(registry, "AcidicGroupCount", "Returns the number of acidic groups.",
                AcidicGroupCountDescriptor::new);
        descriptor(registry, "APol", "Sum of the atomic polarizabilities.",
                APolDescriptor::new);
        descriptor(registry, "AromaticAtomsCount", "Returns the number of aromatic atoms.",
                AromaticAtomsCountDescriptor::new);
        descriptor(registry, "AromaticBondsCount", "Returns the number of aromatic bonds.",
                AromaticBondsCountDescriptor::new);
        descriptor(registry, "AtomCount", "Returns the number of atoms.",
                AtomCountDescriptor::new);
        descriptor(registry, "AutocorrelationCharge", "Returns the autocorrelation charge.",
                AutocorrelationDescriptorCharge::new);
        descriptor(registry, "AutocorrelationMass", "Returns the autocorrelation mass.",
                AutocorrelationDescriptorMass::new);
        descriptor(registry, "AutocorrelationPolarizability", "Returns the autocorrelation polarizability.",
                AutocorrelationDescriptorPolarizability::new);
        descriptor(registry, "BasicGroupCount", "Returns the number of basic groups.",
                BasicGroupCountDescriptor::new);
        descriptor(registry, "BondCount", "Returns the number of bonds.",
                BondCountDescriptor::new);
        descriptor(registry, "BPol", "Sum of the absolute differences between the atomic polarizabilities"
                        + " of all bonded atoms in the molecule.",
                BPolDescriptor::new);
        descriptor(registry, "CarbonTypes", "Returns the topological descriptor characterizing"
                        + " the carbon connectivity.",
                CarbonTypesDescriptor::new);
        descriptor(registry, "ChiChain", "Evaluates chi chain descriptors.",
                ChiChainDescriptor::new);
        descriptor(registry, "ChiCluster", "Evaluates chi cluster descriptors.",
                ChiClusterDescriptor::new);
        descriptor(registry, "ChiPathCluster", "Evaluates chi path cluster descriptors.",
                ChiPathClusterDescriptor::new);
        descriptor(registry, "ChiPath", "Evaluates chi path descriptors.",
                ChiPathDescriptor::new);
        descriptor3D(registry, "CPSA", "Returns the CPSA. Needs 3D coordinates.",
                CPSADescriptor::new);
        descriptor(registry, "EccentricConnectivityIndex", "Returns the eccentric connectivity index.",
                EccentricConnectivityIndexDescriptor::new);
        descriptor(registry, "FMF", "Returns the FMF.",
                FMFDescriptor::new);
        descriptor(registry, "FractionalPSA", "Returns the fractional PSA.",
                FractionalPSADescriptor::new);
        descriptor(registry, "FractionalCSP3", "Returns the fractional CSP3.",
                FractionalCSP3Descriptor::new);
        descriptor(registry, "FSP3", "Returns the fractional CSP3.",
                FractionalCSP3Descriptor::new);
        descriptor(registry, "FragmentComplexity", "Returns the fragment complexity.",
                FragmentComplexityDescriptor::new);
        descriptor3D(registry, "GravitationalIndex", "Returns the gravitational index. Needs 3D coordinates.",
                GravitationalIndexDescriptor::new);
        descriptor(registry, "HBondAcceptorCount", "Returns the hydrogen bond acceptor count.",
                HBondAcceptorCountDescriptor::new);
        descriptor(registry, "HBondDonorCount", "Returns the hydrogen bond donor count.",
                HBondDonorCountDescriptor::new);
        descriptor(registry, "HybridizationRatio", "Returns the hybridization ratio.",
                HybridizationRatioDescriptor::new);
        descriptor(registry, "JPlogP", "Returns the JPlogP.",
                JPlogPDescriptor::new);
        descriptor(registry, "KappaShapeIndices", "Returns the kappa shape indices.",
                KappaShapeIndicesDescriptor::new);
        descriptor(registry, "KierHallSmarts", "Returns the Kier-Hall SMARTS counts.",
                KierHallSmartsDescriptor::new);
        descriptor(registry, "LargestChain", "Returns the size of the largest chain.",
                LargestChainDescriptor::new);
        descriptor(registry, "LargestPiSystem", "Returns the size of the largest pi system.",
                LargestPiSystemDescriptor::new);
        descriptor3D(registry, "LengthOverBreadth", "Returns the length over breadth. Needs 3D coordinates.",
                LengthOverBreadthDescriptor::new,
                molecule -> Isotopes.getInstance().configureAtoms(molecule));
        descriptor(registry, "LongestAliphaticChain", "Returns the size of the longest aliphatic chain.",
                () -> {
                    LongestAliphaticChainDescriptor descriptor = new LongestAliphaticChainDescriptor();
                    descriptor.setParameters(new Object[] {Boolean.TRUE});
                    return descriptor;
                });
        descriptor(registry, "MannholdLogP", "Returns the Mannhold logP.",
                MannholdLogPDescriptor::new);
        descriptor(registry, "MDE", "Returns the molecular distance edge descriptors.",
                MDEDescriptor::new);
        descriptor3D(registry, "MomentOfInertia", "Returns the moment of inertia. Needs 3D coordinates.",
                MomentOfInertiaDescriptor::new);
        descriptor(registry, "PetitjeanNumber", "Returns the Petitjean number.",
                PetitjeanNumberDescriptor::new);
        descriptor3D(registry, "PetitjeanShapeIndex", "Returns the Petitjean shape index. Needs 3D coordinates.",
                PetitjeanShapeIndexDescriptor::new);
        descriptor(registry, "RotatableBondsCount", "Returns the number of rotatable bonds.",
                RotatableBondsCountDescriptor::new);
        descriptor(registry, "RuleOfFive", "Returns the number of Lipinski rule-of-five failures.",
                RuleOfFiveDescriptor::new);
        descriptor(registry, "SmallRing", "Returns the small ring descriptors.",
                SmallRingDescriptor::new);
        descriptor(registry, "SpiroAtomCount", "Returns the number of spiro atoms.",
                SpiroAtomCountDescriptor::new);
        descriptor(registry, "TPSA", "Returns the topological polar surface area.",
                TPSADescriptor::new);
        descriptor(registry, "VABC", "Returns the van der Waals volume.",
                VABCDescriptor::new,
                Molecules::addImplicitHydrogens);
        descriptor(registry, "VAdjMa", "Returns the vertex adjacency magnitude.",
                VAdjMaDescriptor::new);
        descriptor(registry, "WeightedPath", "Returns the weighted path descriptors.",
                WeightedPathDescriptor::new);
        descriptor3D(registry, "WHIM", "Returns the WHIM descriptors. Needs 3D coordinates.",
                WHIMDescriptor::new);
        descriptor(registry, "WienerNumbers", "Returns the Wiener numbers.",
                WienerNumbersDescriptor::new);
        descriptor(registry, "XLogP", "Returns the XLogP.",
                XLogPDescriptor::new);
        descriptor(registry, "ZagrebIndex", "Returns the Zagreb index.",
                ZagrebIndexDescriptor::new);
    }

    private static void descriptor(Registry registry, String name, String description,
                                   DescriptorFactory factory) {
        descriptor(registry, name, description, factory, null, false);
    }

    private static void descriptor(Registry registry, String name, String description,
                                   DescriptorFactory factory, Preparation preparation) {
        descriptor(registry, name, description, factory, preparation, false);
    }

    private static void descriptor3D(Registry registry, String name, String description,
                                     DescriptorFactory factory) {
        descriptor(registry, name, description, factory, null, true);
    }

    private static void descriptor3D(Registry registry, String name, String description,
                                     DescriptorFactory factory, Preparation preparation) {
        descriptor(registry, name, description, factory, preparation, true);
    }

    private static void descriptor(Registry registry, String name, String description,
                                   DescriptorFactory factory, Preparation preparation,
                                   boolean needs3D) {
        IMolecularDescriptor[] held = new IMolecularDescriptor[1];
        registry.add("CDK_" + name, description, args -> {
            IAtomContainer molecule = Molecules.parseRequired(args.text(0));
            if (needs3D && !Molecules.has3DCoordinates(molecule)) {
                // Without coordinates the descriptor is not defined; an empty cell says
                // that more plainly than a number that means nothing.
                return null;
            }
            if (preparation != null) {
                preparation.apply(molecule);
            }
            if (held[0] == null) {
                IMolecularDescriptor created = factory.create();
                // Some descriptors keep SMARTS or tables that are only built here.
                created.initialise(Molecules.builder());
                held[0] = created;
            }
            return calculate(held[0], molecule, name);
        }, Registry.molecule());
    }

    private static Object calculate(IMolecularDescriptor descriptor, IAtomContainer molecule,
                                    String name) throws WorkerException {
        DescriptorValue value = descriptor.calculate(molecule);
        if (value.getException() != null) {
            throw new WorkerException(name + " could not be calculated: "
                    + value.getException().getMessage(), value.getException());
        }
        return Molecules.toValue(value.getValue());
    }

    // ------------------------------------------------------------------
    // Properties that are not CDK descriptors
    // ------------------------------------------------------------------

    private static void addMolecularProperties(Registry registry) {
        IMolecularDescriptor[] alogp = new IMolecularDescriptor[1];

        registry.add("CDK_ALogP", "Returns the Ghose-Crippen ALogP.", args -> {
            if (alogp[0] == null) {
                alogp[0] = new ALOGPDescriptor();
            }
            return alogpValue(alogp[0], args.text(0), 0);
        }, Registry.molecule());

        registry.add("CDK_AMolarRefractivity", "Returns the Ghose-Crippen molar refractivity.", args -> {
            if (alogp[0] == null) {
                alogp[0] = new ALOGPDescriptor();
            }
            return alogpValue(alogp[0], args.text(0), 2);
        }, Registry.molecule());

        registry.add("CDK_MolecularWeight", "Returns the molecular weight.", args ->
                AtomContainerManipulator.getMass(Molecules.parseRequired(args.text(0)),
                        AtomContainerManipulator.MolWeight),
                Registry.molecule());

        registry.add("CDK_WeightOfElement",
                "Returns how much of the molecular weight one element accounts for.",
                args -> {
                    IAtomContainer molecule = Molecules.parseRequired(args.text(0));
                    String symbol = args.text(1).trim();
                    double weight = 0;
                    boolean known = false;
                    for (IAtom atom : molecule.atoms()) {
                        // The hydrogens are a count on their neighbour, so they
                        // have to be asked for rather than walked over.
                        if ("H".equals(symbol)) {
                            Integer hydrogens = atom.getImplicitHydrogenCount();
                            if (hydrogens != null) {
                                weight += hydrogens * HYDROGEN_WEIGHT;
                            }
                        }
                        if (!symbol.equals(atom.getSymbol())) {
                            continue;
                        }
                        known = true;
                        weight += Isotopes.getInstance().getNaturalMass(atom);
                    }
                    if (!known && !"H".equals(symbol)) {
                        // Zero is the right answer for an element that is simply
                        // absent, but not for one that does not exist.
                        if (Isotopes.getInstance().getMajorIsotope(symbol) == null) {
                            throw new WorkerException("'" + symbol
                                    + "' is not an element CDK knows.");
                        }
                    }
                    return weight;
                },
                Registry.molecule(),
                Registry.required("element",
                        "The element symbol, such as \"C\". Hydrogens are counted."));

        registry.add("CDK_MaxPartialCharge",
                "Returns the largest Gasteiger partial charge, hydrogens included.",
                args -> Charges.extreme(Molecules.parseRequired(args.text(0)),
                        Charges.Kind.MAX),
                Registry.molecule());
        registry.add("CDK_MinPartialCharge",
                "Returns the smallest Gasteiger partial charge, hydrogens included.",
                args -> Charges.extreme(Molecules.parseRequired(args.text(0)),
                        Charges.Kind.MIN),
                Registry.molecule());
        registry.add("CDK_MaxAbsPartialCharge",
                "Returns the largest Gasteiger partial charge ignoring sign.",
                args -> Charges.extreme(Molecules.parseRequired(args.text(0)),
                        Charges.Kind.MAX_ABSOLUTE),
                Registry.molecule());
        registry.add("CDK_MinAbsPartialCharge",
                "Returns the smallest Gasteiger partial charge ignoring sign.",
                args -> Charges.extreme(Molecules.parseRequired(args.text(0)),
                        Charges.Kind.MIN_ABSOLUTE),
                Registry.molecule());

        registry.add("CDK_ExactMass", "Returns the exact mass of the most abundant isotopes.", args ->
                AtomContainerManipulator.getMass(Molecules.parseRequired(args.text(0)),
                        AtomContainerManipulator.MostAbundant),
                Registry.molecule());

        registry.add("CDK_MonoIsotopicMass", "Returns the monoisotopic mass.", args ->
                AtomContainerManipulator.getMass(Molecules.parseRequired(args.text(0)),
                        AtomContainerManipulator.MonoIsotopic),
                Registry.molecule());

        registry.add("CDK_SMILES", "Returns the SMILES.", args ->
                Molecules.smilesGenerator().create(Molecules.parseRequired(args.text(0))),
                Registry.molecule());

        registry.add("CDK_HasSubstructMatch",
                "Says whether the molecule contains the substructure.", args ->
                Molecules.smarts(args.text(1)).matches(Molecules.parseRequired(args.text(0))),
                Registry.molecule(),
                Registry.required("smarts", "SMARTS of the substructure to look for."));

        registry.add("CDK_CountSubstructMatches",
                "Returns how many times the substructure occurs in the molecule.", args -> {
            Mappings found = Molecules.smarts(args.text(1))
                    .matchAll(Molecules.parseRequired(args.text(0)));
            // Benzene matches its own ring twelve times once every rotation and
            // reflection is counted. Counting it once is what a person means.
            return (double) (args.flag(2, true) ? found.countUnique() : found.count());
        },
                Registry.molecule(),
                Registry.required("smarts", "SMARTS of the substructure to look for."),
                Registry.optional("uniquify", "Count symmetry-equivalent matches once. Default TRUE."));

        registry.add("CDK_ApplySmirks",
                "Applies a SMIRKS transform everywhere it matches and returns the SMILES.", args -> {
            // A copy of the cached molecule, so it can be changed where it stands.
            IAtomContainer molecule = Molecules.parseRequired(args.text(0));
            SmartsPattern.prepare(molecule);
            return Molecules.smirks(args.text(1), args.text(2, "")).apply(molecule)
                    ? Molecules.smilesGenerator().create(molecule) : null;
        },
                Registry.molecule(),
                Registry.required("smirks", "The SMIRKS, such as [C:1][Br:2]>>[C:1][Cl:2]."),
                Registry.optional("options", "How to read the SMIRKS, such as \"RDKIT\". Default CDK's own way."));

        registry.add("CDK_SmirksProducts",
                "Applies a SMIRKS transform one place at a time and returns the SMILES of each product.",
                args -> {
            IAtomContainer molecule = Molecules.parseRequired(args.text(0));
            SmartsPattern.prepare(molecule);
            JsonArray products = new JsonArray();
            for (IAtomContainer product : Molecules.smirks(args.text(1), args.text(2, ""))
                    .apply(molecule, Transform.Mode.Unique)) {
                products.add(Molecules.smilesGenerator().create(product));
            }
            return products.isEmpty() ? null : products;
        },
                Registry.molecule(),
                Registry.required("smirks", "The SMIRKS, such as [C:1][Br:2]>>[C:1][Cl:2]."),
                Registry.optional("options", "How to read the SMIRKS, such as \"RDKIT\". Default CDK's own way."));

        registry.add("CDK_Generate3D",
                "Generates 3D coordinates and returns the MOL block.", args ->
                Molecules.toMolBlock(Molecules.generate3D(args.text(0))),
                Registry.molecule());

        Registry.Parameter massArg = Registry.required("mass",
                "The measured monoisotopic mass.");
        Registry.Parameter toleranceArg = Registry.optional("tolerance",
                "How far off it may be, in daltons, or as \"5ppm\". Default 0.005.");
        Registry.Parameter elementsArg = Registry.optional("elements",
                "Which elements may appear, with an optional count each: "
                + "\"CHNOPS\" or \"C20H30O5\". Default \"CHNOPS\".");
        registry.add("CDK_FormulasFromMass",
                "Returns the compositions that match a measured mass, closest first.",
                args -> {
                    double mass = Formulas.mass(args.text(0));
                    List<String> found = Formulas.fromMass(mass,
                            Formulas.tolerance(args.text(1, "0.005"), mass),
                            args.text(2, "CHNOPS"));
                    if (found.isEmpty()) {
                        return null;
                    }
                    // A JsonArray, not the List: the protocol turns anything it
                    // does not know into its toString, and a Java list's is not
                    // JSON. CDK_Spill spreads this over the cells beside it.
                    JsonArray array = new JsonArray(found.size());
                    for (String formula : found) {
                        array.add(formula);
                    }
                    return array;
                }, massArg, toleranceArg, elementsArg);
        registry.add("CDK_FormulaFromMass",
                "Returns the one composition closest to a measured mass.",
                args -> {
                    double mass = Formulas.mass(args.text(0));
                    List<String> found = Formulas.fromMass(mass,
                            Formulas.tolerance(args.text(1, "0.005"), mass),
                            args.text(2, "CHNOPS"));
                    return found.isEmpty() ? null : found.get(0);
                }, massArg, toleranceArg, elementsArg);
        registry.add("CDK_MassOfFormula",
                "Returns the monoisotopic mass of a composition such as \"C13H18O2\".",
                args -> Formulas.exactMass(args.text(0)),
                Registry.required("formula", "A composition such as \"C13H18O2\"."));

        scaffolder(registry, "MurckoScaffold",
                "Returns the Bemis-Murcko framework: the rings and what joins them.",
                Standardize::murckoScaffold);
        scaffolder(registry, "GenericScaffold",
                "Returns the framework with every atom a carbon and every bond single.",
                Standardize::genericScaffold);
        standardizer(registry, "LargestFragment",
                "Returns the largest fragment, discarding salts and solvents.",
                Standardize::largestFragment);
        standardizer(registry, "Uncharge",
                "Neutralizes the molecule by adding or removing hydrogens.",
                Standardize::uncharge);
        standardizer(registry, "IsotopeParent",
                "Returns the molecule with its isotope labels removed.",
                Standardize::isotopeParent);
        standardizer(registry, "StereoParent",
                "Returns the molecule with its stereochemistry removed.",
                Standardize::stereoParent);
        standardizer(registry, "CanonicalTautomer",
                "Returns the one tautomer chosen to stand for all of them.",
                Standardize::canonicalTautomer);
        standardizer(registry, "ChargeParent",
                "Returns the neutral form of the largest fragment.",
                Standardize::chargeParent);
        standardizer(registry, "TautomerParent",
                "Returns the canonical tautomer of the largest fragment.",
                Standardize::tautomerParent);
        standardizer(registry, "SuperParent",
                "Returns the neutral, unlabelled, stereochemistry-free canonical "
                + "tautomer of the largest fragment: every standardization at once.",
                Standardize::superParent);

        registry.add("CDK_MolBlock", "Returns the MOL block.", args ->
                Molecules.toMolBlock(Molecules.parseRequired(args.text(0))),
                Registry.molecule());

        registry.add("CDK_InChI", "Returns the InChI.", args ->
                inchi(args.text(0)).getInchi(),
                Registry.molecule());

        registry.add("CDK_InChIKey", "Returns the InChIKey.", args ->
                inchi(args.text(0)).getInchiKey(),
                Registry.molecule());

        registry.add("CDK_BCUT", "Returns the BCUT values.", args ->
                Molecules.toValue(bcut(args.text(0), args.integer(1, 1), args.integer(2, 1)).getValue()),
                Registry.molecule(),
                Registry.optional("nhigh", "How many of the highest eigenvalues to return. Default 1."),
                Registry.optional("nlow", "How many of the lowest eigenvalues to return. Default 1."));

        registry.add("CDK_BCUTWithIndex", "Returns one BCUT value, by name or by position.", args -> {
            DescriptorValue value = bcut(args.text(0), args.integer(2, 1), args.integer(3, 1));
            String key = args.text(1);
            IDescriptorResult result = value.getValue();
            if (!(result instanceof DoubleArrayResult)) {
                throw new WorkerException("BCUT did not return a list of values.");
            }
            DoubleArrayResult values = (DoubleArrayResult) result;
            try {
                int index = Integer.parseInt(key.trim());
                if (index < 1 || index > values.length()) {
                    throw new WorkerException("BCUT has no value number " + index + ".");
                }
                return values.get(index - 1);
            } catch (NumberFormatException notANumber) {
                String[] names = value.getNames();
                for (int i = 0; i < names.length && i < values.length(); i++) {
                    if (names[i].equalsIgnoreCase(key)) {
                        return values.get(i);
                    }
                }
                throw new WorkerException("BCUT has no value named '" + key + "'.");
            }
        }, Registry.molecule(),
                Registry.required("key", "The name of the value, or its position counted from 1."),
                Registry.optional("nhigh", "How many of the highest eigenvalues to return. Default 1."),
                Registry.optional("nlow", "How many of the lowest eigenvalues to return. Default 1."));
    }

    private static Object alogpValue(IMolecularDescriptor descriptor, String text, int index)
            throws Exception {
        IAtomContainer molecule = Molecules.parseRequired(text);
        DescriptorValue value = descriptor.calculate(molecule);
        if (value.getException() != null) {
            throw new WorkerException("ALogP could not be calculated: "
                    + value.getException().getMessage(), value.getException());
        }
        DoubleArrayResult values = (DoubleArrayResult) value.getValue();
        return values.get(index);
    }

    /** What a standardizer does to one molecule. */
    private interface Standardizer {
        IAtomContainer apply(IAtomContainer molecule) throws Exception;
    }

    /**
     * Registers a function that rewrites a molecule into a standard form.
     *
     * <p>The answer comes back in the notation it was asked in, so a column of
     * SMILES stays a column of SMILES and a column of InChI stays InChI. That
     * matters here more than anywhere else: the point of these is to make two
     * columns match, and they cannot match if one of them changed notation on
     * the way through.</p>
     */
    private static void standardizer(Registry registry, String name, String description,
            Standardizer standardize) {
        registry.add("CDK_" + name, description, args -> {
            IAtomContainer molecule = Molecules.parseRequired(args.text(0));
            IAtomContainer standard = standardize.apply(molecule);
            if (standard == null) {
                throw new WorkerException("This molecule could not be standardized.");
            }
            return Molecules.toIdent(standard);
        }, Registry.molecule());
    }

    /**
     * Registers a function that answers with part of a molecule, or with nothing.
     *
     * <p>Unlike a standardizer, having no answer is an ordinary outcome here: a
     * molecule with no ring has no scaffold, and a column of such molecules
     * should read #N/A rather than refuse.</p>
     */
    private static void scaffolder(Registry registry, String name, String description,
            Standardizer standardize) {
        registry.add("CDK_" + name, description, args -> {
            IAtomContainer part = standardize.apply(Molecules.parseRequired(args.text(0)));
            return part == null ? null : Molecules.toIdent(part);
        }, Registry.molecule());
    }

    /**
     * The natural mass of hydrogen, for the counts that are not atoms.
     *
     * <p>Asked of CDK rather than written down, so that the parts add up to
     * what CDK_MolecularWeight gives for the whole. A literal 1.008 is out by a
     * milligram per mole, and eighteen hydrogens turn that into a visible
     * disagreement between two of this add-in's own answers.</p>
     */
    private static final double HYDROGEN_WEIGHT = hydrogenWeight();

    private static double hydrogenWeight() {
        try {
            return Isotopes.getInstance().getNaturalMass(
                    DefaultChemObjectBuilder.getInstance().newInstance(IAtom.class, "H"));
        } catch (Exception e) {
            throw new IllegalStateException("CDK could not weigh a hydrogen.", e);
        }
    }

    private static DescriptorValue bcut(String text, int nhigh, int nlow) throws Exception {
        IAtomContainer molecule = Molecules.parseRequired(text);
        BCUTDescriptor descriptor = new BCUTDescriptor();
        descriptor.setParameters(new Object[] {
                nhigh <= 0 ? 1 : nhigh, nlow <= 0 ? 1 : nlow, Boolean.TRUE});
        DescriptorValue value = descriptor.calculate(molecule);
        if (value.getException() != null) {
            throw new WorkerException("BCUT could not be calculated: "
                    + value.getException().getMessage(), value.getException());
        }
        return value;
    }

    private static InChIGenerator inchi(String text) throws Exception {
        return InChIGeneratorFactory.getInstance()
                .getInChIGenerator(Molecules.parseRequired(text));
    }

    // ------------------------------------------------------------------
    // Fingerprints
    // ------------------------------------------------------------------

    private static void addFingerprints(Registry registry) {
        fingerprint(registry, "ECFP0", "Returns the ECFP0 fingerprint.",
                () -> new CircularFingerprinter(CircularFingerprinter.CLASS_ECFP0));
        fingerprint(registry, "ECFP2", "Returns the ECFP2 fingerprint.",
                () -> new CircularFingerprinter(CircularFingerprinter.CLASS_ECFP2));
        fingerprint(registry, "ECFP4", "Returns the ECFP4 fingerprint.",
                () -> new CircularFingerprinter(CircularFingerprinter.CLASS_ECFP4));
        fingerprint(registry, "ECFP6", "Returns the ECFP6 fingerprint.",
                () -> new CircularFingerprinter(CircularFingerprinter.CLASS_ECFP6));
        fingerprint(registry, "FCFP0", "Returns the FCFP0 fingerprint.",
                () -> new CircularFingerprinter(CircularFingerprinter.CLASS_FCFP0));
        fingerprint(registry, "FCFP2", "Returns the FCFP2 fingerprint.",
                () -> new CircularFingerprinter(CircularFingerprinter.CLASS_FCFP2));
        fingerprint(registry, "FCFP4", "Returns the FCFP4 fingerprint.",
                () -> new CircularFingerprinter(CircularFingerprinter.CLASS_FCFP4));
        fingerprint(registry, "FCFP6", "Returns the FCFP6 fingerprint.",
                () -> new CircularFingerprinter(CircularFingerprinter.CLASS_FCFP6));
        fingerprint(registry, "AtomPairs2DFingerprint", "Returns the AtomPairs2D fingerprint.",
                AtomPairs2DFingerprinter::new);
        fingerprint(registry, "EStateFingerprint", "Returns the E-state fingerprint.",
                EStateFingerprinter::new);
        fingerprint(registry, "ExtendedFingerprint", "Returns the extended fingerprint.",
                ExtendedFingerprinter::new);
        fingerprint(registry, "CDKFingerprint", "Returns the CDK fingerprint.",
                Fingerprinter::new);
        fingerprint(registry, "KlekotaRothFingerprint", "Returns the Klekota-Roth fingerprint.",
                KlekotaRothFingerprinter::new);
        fingerprint(registry, "LingoFingerprint", "Returns the Lingo fingerprint.",
                LingoFingerprinter::new);
        fingerprint(registry, "MACCSFingerprint", "Returns the MACCS fingerprint.",
                MACCSFingerprinter::new);
        fingerprint(registry, "ShortestPathFingerprint", "Returns the shortest path fingerprint.",
                ShortestPathFingerprinter::new,
                AtomContainerManipulator::percieveAtomTypesAndConfigureAtoms);
        fingerprint(registry, "SubstructureFingerprint", "Returns the substructure fingerprint.",
                SubstructureFingerprinter::new);
        fingerprint(registry, "PubchemFingerprint", "Returns the PubChem fingerprint.",
                () -> new PubchemFingerprinter(Molecules.builder()));
    }

    private static void fingerprint(Registry registry, String name, String description,
                                    FingerprinterFactory factory) {
        fingerprint(registry, name, description, factory, null);
    }

    private static void fingerprint(Registry registry, String name, String description,
                                    FingerprinterFactory factory, Preparation preparation) {
        IFingerprinter[] held = new IFingerprinter[1];
        registry.add("CDK_" + name, description, args -> {
            IAtomContainer molecule = Molecules.parseRequired(args.text(0));
            if (preparation != null) {
                preparation.apply(molecule);
            }
            if (held[0] == null) {
                held[0] = factory.create();
            }
            return Molecules.toBitString(held[0].getBitFingerprint(molecule), held[0].getSize());
        }, Registry.molecule());
    }

    // ------------------------------------------------------------------
    // Similarity
    // ------------------------------------------------------------------

    private static void addSimilarity(Registry registry) {
        registry.add("CDK_Tanimoto", "Returns the Tanimoto similarity of two fingerprints.", args -> {
            BitSet first = toBitSet(args.text(0));
            BitSet second = toBitSet(args.text(1));
            if (first == null || second == null) {
                throw new WorkerException("Both arguments must be fingerprints of '0' and '1'.");
            }
            if (args.text(0).length() != args.text(1).length()) {
                throw new WorkerException("The two fingerprints have different lengths.");
            }
            return (double) Tanimoto.calculate(first, second);
        }, Registry.required("fingerprint1", "The first fingerprint, as CDK_ECFP4 and the like return it."),
                Registry.required("fingerprint2", "The second fingerprint."));
    }

    private static BitSet toBitSet(String fingerprint) {
        BitSet bits = new BitSet(fingerprint.length());
        for (int i = 0; i < fingerprint.length(); i++) {
            char c = fingerprint.charAt(i);
            if (c == '1') {
                bits.set(i);
            } else if (c != '0') {
                return null;
            }
        }
        return bits;
    }

    // ------------------------------------------------------------------
    // OPSIN
    // ------------------------------------------------------------------

    private static void addOpsin(Registry registry) {
        NameToStructure[] held = new NameToStructure[1];

        registry.add("OPSIN_ParseToSmiles", "Reads an IUPAC name and returns the SMILES.", args -> {
            if (held[0] == null) {
                held[0] = NameToStructure.getInstance();
            }
            String smiles = held[0].parseToSmiles(args.text(0));
            if (smiles == null) {
                throw new WorkerException("'" + args.text(0) + "' is not a name OPSIN understands.");
            }
            return smiles;
        }, Registry.required("name", "The IUPAC name of the molecule."));

        registry.add("OPSIN_ParseToCML", "Reads an IUPAC name and returns the CML.", args -> {
            if (held[0] == null) {
                held[0] = NameToStructure.getInstance();
            }
            String cml = held[0].parseToCML(args.text(0));
            if (cml == null) {
                throw new WorkerException("'" + args.text(0) + "' is not a name OPSIN understands.");
            }
            return cml;
        }, Registry.required("name", "The IUPAC name of the molecule."));

        registry.add("OPSIN_ParseToInChI", "Reads an IUPAC name and returns the InChI.", args -> {
            if (held[0] == null) {
                held[0] = NameToStructure.getInstance();
            }
            String smiles = held[0].parseToSmiles(args.text(0));
            if (smiles == null) {
                throw new WorkerException("'" + args.text(0) + "' is not a name OPSIN understands.");
            }
            return inchi(smiles).getInchi();
        }, Registry.required("name", "The IUPAC name of the molecule."));

        registry.add("OPSIN_ParseToInChIKey", "Reads an IUPAC name and returns the InChIKey.", args -> {
            if (held[0] == null) {
                held[0] = NameToStructure.getInstance();
            }
            String smiles = held[0].parseToSmiles(args.text(0));
            if (smiles == null) {
                throw new WorkerException("'" + args.text(0) + "' is not a name OPSIN understands.");
            }
            return inchi(smiles).getInchiKey();
        }, Registry.required("name", "The IUPAC name of the molecule."));
    }
}
