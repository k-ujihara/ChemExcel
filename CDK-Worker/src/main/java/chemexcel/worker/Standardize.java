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

import org.openscience.cdk.fragment.MurckoFragmenter;
import org.openscience.cdk.graph.ConnectivityChecker;
import org.openscience.cdk.interfaces.IAtom;
import org.openscience.cdk.interfaces.IAtomContainer;
import org.openscience.cdk.interfaces.IAtomContainerSet;
import org.openscience.cdk.interfaces.IBond;
import org.openscience.cdk.interfaces.IStereoElement;
import org.openscience.cdk.tautomers.InChITautomerGenerator;
import org.openscience.cdk.tools.CDKHydrogenAdder;
import org.openscience.cdk.tools.manipulator.AtomContainerManipulator;

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

/**
 * Putting molecules into one form, so that a join or a lookup matches.
 *
 * <p>Two drawings of the same substance -- a salt or its acid, charged or
 * neutral, one tautomer or another, labelled or not -- are different text and
 * will not match each other in a worksheet. Running both columns through the
 * same function here makes them match.</p>
 *
 * <p>RDKit has one module for all of this, {@code rdMolStandardize}, and CDK has
 * none: each of these is built from parts. Where RDKit's answer could be matched
 * it was, and {@link #uncharge} in particular follows what RDKit does rather
 * than the simpler thing. Two places it cannot: CDK has nothing that rewrites an
 * unusually drawn functional group, so there is no Normalize and no Cleanup, and
 * CDK's tautomer generator is the conservative InChI one, which finds fewer
 * tautomers than RDKit's rules do.</p>
 */
public final class Standardize {

    private static final InChITautomerGenerator TAUTOMERS = new InChITautomerGenerator();

    private Standardize() {
    }

    /**
     * The largest fragment, which is the substance when the rest is a salt or a
     * solvent.
     *
     * <p>Largest by number of heavy atoms. A tie is broken by the molecular
     * weight and then by the SMILES, so that the answer does not depend on the
     * order the fragments happened to be written in.</p>
     */
    public static IAtomContainer largestFragment(IAtomContainer molecule)
            throws WorkerException {
        IAtomContainerSet parts = ConnectivityChecker.partitionIntoMolecules(molecule);
        if (parts.getAtomContainerCount() <= 1) {
            return molecule;
        }
        IAtomContainer best = null;
        for (IAtomContainer part : parts.atomContainers()) {
            if (best == null || compareSize(part, best) > 0) {
                best = part;
            }
        }
        best.addProperties(molecule.getProperties());
        return best;
    }

    private static int compareSize(IAtomContainer left, IAtomContainer right)
            throws WorkerException {
        int byAtoms = Integer.compare(heavyAtoms(left), heavyAtoms(right));
        if (byAtoms != 0) {
            return byAtoms;
        }
        int byWeight = Double.compare(
                AtomContainerManipulator.getMass(left, AtomContainerManipulator.MolWeight),
                AtomContainerManipulator.getMass(right, AtomContainerManipulator.MolWeight));
        if (byWeight != 0) {
            return byWeight;
        }
        try {
            // Neither bigger nor heavier: pick by text, so the answer is the same
            // whichever order the fragments arrived in.
            return Molecules.smilesGenerator().create(right)
                    .compareTo(Molecules.smilesGenerator().create(left));
        } catch (Exception e) {
            return 0;
        }
    }

    private static int heavyAtoms(IAtomContainer molecule) {
        int count = 0;
        for (IAtom atom : molecule.atoms()) {
            if (!"H".equals(atom.getSymbol())) {
                count++;
            }
        }
        return count;
    }

    /**
     * The molecule with its charges neutralized, as far as they can be.
     *
     * <p>A charge goes away by gaining or losing a hydrogen, and not every
     * charge can: a sodium ion has no hydrogen to lose, nor has a quaternary
     * ammonium. What is left of those holds the molecule's counter-ions in
     * place, so a matching number of negative charges is left alone too. That is
     * why acetate on its own becomes acetic acid and sodium acetate does not:
     * neutralizing only the acetate would leave a charge that nothing balances.
     * RDKit's Uncharger draws the same line, and this follows it so that a
     * column standardized with one toolkit matches a column standardized with
     * the other.</p>
     */
    public static IAtomContainer uncharge(IAtomContainer molecule) {
        int stuckPositive = 0;
        for (IAtom atom : molecule.atoms()) {
            int charge = charge(atom);
            if (charge > 0) {
                if (hydrogens(atom) >= charge) {
                    atom.setImplicitHydrogenCount(hydrogens(atom) - charge);
                    atom.setFormalCharge(0);
                } else {
                    stuckPositive += charge;
                }
            }
        }
        for (IAtom atom : molecule.atoms()) {
            int charge = charge(atom);
            if (charge >= 0) {
                continue;
            }
            if (stuckPositive > 0) {
                // Balancing a positive charge that could not be removed.
                stuckPositive += charge;
                continue;
            }
            atom.setImplicitHydrogenCount(hydrogens(atom) - charge);
            atom.setFormalCharge(0);
        }
        return molecule;
    }

    private static boolean hasChargedAtom(IAtomContainer molecule) {
        for (IAtom atom : molecule.atoms()) {
            if (charge(atom) != 0) {
                return true;
            }
        }
        return false;
    }

    private static int charge(IAtom atom) {
        Integer formal = atom.getFormalCharge();
        return formal == null ? 0 : formal;
    }

    private static int hydrogens(IAtom atom) {
        Integer count = atom.getImplicitHydrogenCount();
        return count == null ? 0 : count;
    }

    /** The molecule with its isotope labels taken off. */
    public static IAtomContainer isotopeParent(IAtomContainer molecule) {
        for (IAtom atom : molecule.atoms()) {
            atom.setMassNumber(null);
            atom.setExactMass(null);
            atom.setNaturalAbundance(null);
        }
        return molecule;
    }

    /** The molecule with its stereochemistry taken off. */
    public static IAtomContainer stereoParent(IAtomContainer molecule) {
        molecule.setStereoElements(new ArrayList<IStereoElement>());
        for (IAtom atom : molecule.atoms()) {
            atom.setStereoParity(null);
        }
        return molecule;
    }

    /**
     * The one tautomer that stands for all of them.
     *
     * <p>CDK generates the set and names none of them canonical, so the smallest
     * SMILES is taken: an arbitrary choice, but the same arbitrary choice every
     * time, which is all a key has to be. It will not always agree with RDKit's
     * choice, which is made by scoring rather than by text.</p>
     */
    public static IAtomContainer canonicalTautomer(IAtomContainer molecule)
            throws WorkerException {
        // CDK's generator goes through InChI, and there are two things it cannot
        // take. A mixture it refuses outright, because the InChI has a dot in it.
        // A charged molecule is worse: it does not refuse, it returns a single
        // structure with the double bonds pulled apart into radicals, which looks
        // like an answer. Both are turned away here rather than let through.
        if (ConnectivityChecker.partitionIntoMolecules(molecule)
                .getAtomContainerCount() > 1) {
            throw new WorkerException("CDK cannot work out the tautomers of a "
                    + "mixture. Take one fragment first, with CDK_LargestFragment, "
                    + "or use CDK_TautomerParent, which does that for you.");
        }
        if (hasChargedAtom(molecule)) {
            throw new WorkerException("CDK cannot work out the tautomers of a "
                    + "charged molecule. Neutralize it first, with CDK_Uncharge, "
                    + "or use CDK_SuperParent, which does that for you.");
        }
        List<IAtomContainer> tautomers;
        try {
            // The generator reads each atom's valency, which is set when the atom
            // types are perceived and is not set on a molecule that came straight
            // from the parser. Without this it fails on a null valency.
            AtomContainerManipulator.percieveAtomTypesAndConfigureAtoms(molecule);
            tautomers = TAUTOMERS.getTautomers(molecule);
        } catch (Exception e) {
            // Nothing to choose from is not a failure: the molecule stands for
            // itself. A tautomer generator that cannot read it is, though.
            throw new WorkerException("The tautomers of this molecule could not be "
                    + "worked out: " + e.getMessage(), e);
        }
        if (tautomers == null || tautomers.isEmpty()) {
            return molecule;
        }
        List<String> written = new ArrayList<>(tautomers.size());
        for (IAtomContainer tautomer : tautomers) {
            try {
                written.add(Molecules.smilesGenerator().create(tautomer));
            } catch (Exception e) {
                written.add(null);
            }
        }
        String smallest = null;
        IAtomContainer chosen = tautomers.get(0);
        for (int i = 0; i < tautomers.size(); i++) {
            String text = written.get(i);
            if (text != null && (smallest == null || text.compareTo(smallest) < 0)) {
                smallest = text;
                chosen = tautomers.get(i);
            }
        }
        chosen.addProperties(molecule.getProperties());
        return chosen;
    }

    /** The neutral form of the largest fragment. */
    public static IAtomContainer chargeParent(IAtomContainer molecule)
            throws WorkerException {
        return uncharge(largestFragment(molecule));
    }

    /** The canonical tautomer of the largest fragment. */
    public static IAtomContainer tautomerParent(IAtomContainer molecule)
            throws WorkerException {
        return canonicalTautomer(largestFragment(molecule));
    }

    /**
     * Every one of these at once: the neutral, unlabelled, stereochemistry-free
     * canonical tautomer of the largest fragment. This is the one to join on.
     */
    public static IAtomContainer superParent(IAtomContainer molecule)
            throws WorkerException {
        return canonicalTautomer(
                stereoParent(isotopeParent(uncharge(largestFragment(molecule)))));
    }

    /**
     * The Bemis-Murcko framework: the rings, and the chains that join them.
     *
     * <p>Everything hanging off the outside goes, so that compounds built on the
     * same core group together. A molecule with no ring has no framework, and
     * gets no answer rather than an empty one.</p>
     */
    public static IAtomContainer murckoScaffold(IAtomContainer molecule)
            throws WorkerException {
        MurckoFragmenter fragmenter = new MurckoFragmenter(true, 1);
        try {
            fragmenter.generateFragments(molecule);
        } catch (Exception e) {
            throw new WorkerException("The scaffold of this molecule could not be "
                    + "worked out: " + e.getMessage(), e);
        }
        IAtomContainer[] frameworks = fragmenter.getFrameworksAsContainers();
        if (frameworks.length == 0) {
            return null;
        }
        IAtomContainer largest = frameworks[0];
        for (IAtomContainer framework : frameworks) {
            if (heavyAtoms(framework) > heavyAtoms(largest)) {
                largest = framework;
            }
        }
        largest.addProperties(molecule.getProperties());
        return tidy(largest);
    }

    /**
     * A fragment made fit to write out.
     *
     * <p>A framework is cut out of a larger molecule, and the atoms it was cut
     * at are left without a hydrogen count. Written as it stands, benzene comes
     * out as "[C]1=CC=[C]C=C1": the brackets are CDK saying it does not know.
     * Working the counts out again turns that back into "c1ccccc1".</p>
     */
    private static IAtomContainer tidy(IAtomContainer fragment) throws WorkerException {
        try {
            for (IAtom atom : fragment.atoms()) {
                // The atom type is cleared along with the count. Left in place
                // it outvotes the new bonds: a ring carbon remembers being sp2
                // and keeps one hydrogen where a flattened ring wants two.
                atom.setImplicitHydrogenCount(null);
                atom.setAtomTypeName(null);
                atom.setHybridization(null);
                atom.setValency(null);
            }
            AtomContainerManipulator.percieveAtomTypesAndConfigureAtoms(fragment);
            CDKHydrogenAdder.getInstance(fragment.getBuilder())
                    .addImplicitHydrogens(fragment);
        } catch (Exception e) {
            throw new WorkerException("The scaffold could not be written out: "
                    + e.getMessage(), e);
        }
        return fragment;
    }

    /**
     * The framework again, with every atom a carbon and every bond single.
     *
     * <p>What is left is the shape alone. Two scaffolds that differ only in which
     * heteroatom sits where become the same string, which is the coarser grouping
     * and sometimes the one that shows the pattern.</p>
     */
    public static IAtomContainer genericScaffold(IAtomContainer molecule)
            throws WorkerException {
        IAtomContainer scaffold = murckoScaffold(molecule);
        if (scaffold == null) {
            return null;
        }
        for (IAtom atom : scaffold.atoms()) {
            atom.setSymbol("C");
            atom.setAtomicNumber(6);
            atom.setFormalCharge(0);
            atom.setMassNumber(null);
            atom.setExactMass(null);
            atom.setIsAromatic(false);
            atom.setImplicitHydrogenCount(null);
        }
        for (IBond bond : scaffold.bonds()) {
            bond.setOrder(IBond.Order.SINGLE);
            bond.setIsAromatic(false);
        }
        scaffold.setStereoElements(new ArrayList<IStereoElement>());
        // The hydrogen counts went with the elements; tidy works them out again.
        return tidy(scaffold);
    }

    /** Sorted copies, used by the tests and by nothing else. */
    static List<String> tautomerSmiles(IAtomContainer molecule) throws Exception {
        List<String> out = new ArrayList<>();
        for (IAtomContainer tautomer : TAUTOMERS.getTautomers(molecule)) {
            out.add(Molecules.smilesGenerator().create(tautomer));
        }
        Collections.sort(out);
        return out;
    }
}
