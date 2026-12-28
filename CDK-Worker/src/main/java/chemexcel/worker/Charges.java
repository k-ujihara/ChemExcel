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

import org.openscience.cdk.charges.GasteigerMarsiliPartialCharges;
import org.openscience.cdk.interfaces.IAtom;
import org.openscience.cdk.interfaces.IAtomContainer;
import org.openscience.cdk.tools.manipulator.AtomContainerManipulator;

/**
 * Gasteiger-Marsili partial charges, and what a sheet wants out of them.
 *
 * <p>The charges themselves are one number per atom. What a column of molecules
 * usually wants is the extremes: how positive the most positive atom is, how
 * negative the most negative, and the same ignoring sign.</p>
 */
public final class Charges {

    private Charges() {
    }

    /** Which of the four numbers is wanted. */
    public enum Kind {
        MAX, MIN, MAX_ABSOLUTE, MIN_ABSOLUTE
    }

    /**
     * The charges on every atom, hydrogens included.
     *
     * <p>The hydrogens have to be made explicit first. Gasteiger charge flows
     * along bonds, and a hydrogen that is only a count on its neighbour has
     * nowhere to flow to: benzene then comes out as six carbons of exactly zero,
     * which is arithmetic rather than chemistry.</p>
     *
     * <p>The molecule is changed, so it must be a copy. Everything here is
     * handed one by {@link Molecules#parseRequired}.</p>
     */
    private static double[] gasteiger(IAtomContainer molecule) throws WorkerException {
        try {
            AtomContainerManipulator.convertImplicitToExplicitHydrogens(molecule);
            new GasteigerMarsiliPartialCharges()
                    .assignGasteigerMarsiliSigmaPartialCharges(molecule, true);
        } catch (Exception e) {
            // Typically an element the method has no parameters for: it covers
            // the organic set and little else. The toolkit's own wording names
            // the element, which is more use than anything added here.
            throw new WorkerException(e.getMessage(), e);
        }

        int count = molecule.getAtomCount();
        if (count == 0) {
            throw new WorkerException("This molecule has no atoms to charge.");
        }
        double[] charges = new double[count];
        for (int i = 0; i < count; i++) {
            IAtom atom = molecule.getAtom(i);
            Double charge = atom.getCharge();
            if (charge == null || charge.isNaN()) {
                throw new WorkerException("No partial charge could be worked out for "
                        + "the " + atom.getSymbol() + " at position " + (i + 1) + ".");
            }
            charges[i] = charge;
        }
        return charges;
    }

    /** One of the four extremes of a molecule's partial charges. */
    public static double extreme(IAtomContainer molecule, Kind kind) throws WorkerException {
        double[] charges = gasteiger(molecule);
        double best = Double.NaN;
        for (double charge : charges) {
            double value = (kind == Kind.MAX_ABSOLUTE || kind == Kind.MIN_ABSOLUTE)
                    ? Math.abs(charge) : charge;
            if (Double.isNaN(best)) {
                best = value;
            } else if (kind == Kind.MAX || kind == Kind.MAX_ABSOLUTE) {
                best = Math.max(best, value);
            } else {
                best = Math.min(best, value);
            }
        }
        return best;
    }
}
