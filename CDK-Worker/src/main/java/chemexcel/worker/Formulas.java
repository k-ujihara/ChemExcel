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

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

import org.openscience.cdk.DefaultChemObjectBuilder;
import org.openscience.cdk.config.Isotopes;
import org.openscience.cdk.formula.MolecularFormulaGenerator;
import org.openscience.cdk.formula.MolecularFormulaRange;
import org.openscience.cdk.interfaces.IChemObjectBuilder;
import org.openscience.cdk.interfaces.IIsotope;
import org.openscience.cdk.interfaces.IMolecularFormula;
import org.openscience.cdk.interfaces.IMolecularFormulaSet;
import org.openscience.cdk.tools.manipulator.MolecularFormulaManipulator;

/**
 * Which compositions could have produced a measured mass.
 *
 * <p>A mass spectrum gives a number. What the chemist wants is the short list of
 * compositions that number could have come from, closest first.</p>
 */
public final class Formulas {

    private static final IChemObjectBuilder BUILDER =
            DefaultChemObjectBuilder.getInstance();

    private static final Pattern BUDGET = Pattern.compile("([A-Z][a-z]?)(\\d*)");

    /** Without this the answer is pages of arithmetic rather than a short list. */
    private static final int MOST_FORMULAS = 200;

    private Formulas() {
    }

    /** One element the search may use, and how many of it at most. */
    private static final class Allowed {
        final String symbol;
        final Integer cap;

        Allowed(String symbol, Integer cap) {
            this.symbol = symbol;
            this.cap = cap;
        }
    }

    /** Reads "CHNOPS", or "C20H30O5" where a count caps that element. */
    private static List<Allowed> budget(String text) throws WorkerException {
        String rest = text.replace(",", " ").replace("-", " ");
        List<Allowed> allowed = new ArrayList<>();
        List<String> seen = new ArrayList<>();
        Matcher matcher = BUDGET.matcher(rest);
        while (matcher.find()) {
            String symbol = matcher.group(1);
            if (seen.contains(symbol)) {
                throw new WorkerException("'" + symbol
                        + "' is named twice in the elements.");
            }
            seen.add(symbol);
            String count = matcher.group(2);
            allowed.add(new Allowed(symbol,
                    count.isEmpty() ? null : Integer.valueOf(count)));
        }
        if (allowed.isEmpty()) {
            throw new WorkerException("No elements were given. Write them as "
                    + "symbols, 'CHNOPS', with an optional count each, "
                    + "'C20H30O5'.");
        }
        // Anything left once the symbols are taken out was not an element, and
        // saying so beats searching for a composition nobody asked for.
        String remains = BUDGET.matcher(rest).replaceAll("").trim();
        if (!remains.isEmpty()) {
            throw new WorkerException("'" + remains + "' is not an element symbol.");
        }
        return allowed;
    }

    private static IIsotope isotope(String symbol) throws WorkerException {
        IIsotope isotope;
        try {
            isotope = Isotopes.getInstance().getMajorIsotope(symbol);
        } catch (Exception e) {
            throw new WorkerException("The isotope table could not be read: "
                    + e.getMessage(), e);
        }
        if (isotope == null || isotope.getExactMass() == null) {
            throw new WorkerException("'" + symbol + "' is not an element CDK knows.");
        }
        return isotope;
    }

    /** The monoisotopic mass of a composition such as "C13H18O2". */
    public static double exactMass(String formula) throws WorkerException {
        double mass = 0;
        for (Allowed allowed : budget(formula)) {
            mass += isotope(allowed.symbol).getExactMass()
                    * (allowed.cap == null ? 1 : allowed.cap);
        }
        return mass;
    }

    /** The mass being asked about, which has to be a number. */
    public static double mass(String given) throws WorkerException {
        try {
            return Double.parseDouble(given.trim());
        } catch (NumberFormatException e) {
            throw new WorkerException("'" + given + "' is not a mass.");
        }
    }

    /**
     * How far off a mass may be: daltons, or "5ppm" read against the mass.
     *
     * <p>A mass spectrometrist quotes an instrument's accuracy in parts per
     * million, so being able to write it that way saves a conversion that is
     * easy to get wrong.</p>
     */
    public static double tolerance(String given, double mass) throws WorkerException {
        String text = given.trim().toLowerCase();
        boolean relative = text.endsWith("ppm");
        if (relative) {
            text = text.substring(0, text.length() - 3).trim();
        }
        double value;
        try {
            value = Double.parseDouble(text);
        } catch (NumberFormatException e) {
            throw new WorkerException("'" + given + "' is not a tolerance. Give "
                    + "daltons, 0.005, or parts per million, \"5ppm\".");
        }
        return relative ? mass * value / 1e6 : value;
    }

    /** A match: how far off it is, and what it is. */
    private static final class Match implements Comparable<Match> {
        final double error;
        final String formula;

        Match(double error, String formula) {
            this.error = error;
            this.formula = formula;
        }

        @Override
        public int compareTo(Match other) {
            return Double.compare(error, other.error);
        }
    }

    /**
     * The compositions within tolerance of a mass, closest first.
     *
     * <p>CDK's generator counts atoms and nothing else, so it offers C5H145
     * alongside C13H18O2. Everything it returns is weighed against the bonds
     * its atoms can actually make before it is passed on.</p>
     */
    public static List<String> fromMass(double mass, double tolerance, String elements)
            throws WorkerException {
        if (mass <= 0) {
            throw new WorkerException("A mass above zero is needed.");
        }
        if (tolerance <= 0) {
            throw new WorkerException("A tolerance above zero is needed.");
        }
        double highest = mass + tolerance;
        MolecularFormulaRange range = new MolecularFormulaRange();
        for (Allowed allowed : budget(elements)) {
            IIsotope isotope = isotope(allowed.symbol);
            // An element cannot appear more times than its own mass allows, so
            // a budget with no count given is still a bounded search.
            int room = (int) (highest / isotope.getExactMass());
            range.addIsotope(isotope, 0,
                    allowed.cap == null ? room : Math.min(allowed.cap, room));
        }

        IMolecularFormulaSet set = new MolecularFormulaGenerator(
                BUILDER, mass - tolerance, highest, range).getAllFormulas();
        List<Match> matches = new ArrayList<>();
        if (set != null) {
            for (IMolecularFormula formula : set.molecularFormulas()) {
                if (!couldBeACompound(formula)) {
                    continue;
                }
                matches.add(new Match(
                        Math.abs(MolecularFormulaManipulator.getTotalExactMass(formula)
                                - mass),
                        MolecularFormulaManipulator.getString(formula)));
            }
        }
        Collections.sort(matches);

        List<String> formulas = new ArrayList<>();
        for (Match match : matches.subList(0, Math.min(matches.size(), MOST_FORMULAS))) {
            formulas.add(match.formula);
        }
        return formulas;
    }

    /**
     * Whether the ring and double bond equivalents allow this to be a compound.
     *
     * <p>Below zero there are more hydrogens than the other atoms can hold. A
     * half number means an unpaired electron. Neither is a compound somebody
     * put in a vial, so neither belongs in the answer.</p>
     */
    private static boolean couldBeACompound(IMolecularFormula formula) {
        double equivalents;
        try {
            equivalents = MolecularFormulaManipulator.getDBE(formula);
        } catch (Exception e) {
            // An element CDK has no valence for. There is nothing sound to test
            // against, so the composition is kept rather than guessed about.
            return true;
        }
        return equivalents >= 0 && equivalents == Math.floor(equivalents);
    }

}
