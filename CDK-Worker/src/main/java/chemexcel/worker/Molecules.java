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
import com.google.gson.JsonElement;
import com.google.gson.JsonNull;
import com.google.gson.JsonPrimitive;
import org.openscience.cdk.DefaultChemObjectBuilder;
import org.openscience.cdk.exception.CDKException;
import org.openscience.cdk.fingerprint.IBitFingerprint;
import org.openscience.cdk.geometry.GeometryUtil;
import org.openscience.cdk.inchi.InChIGeneratorFactory;
import org.openscience.cdk.inchi.InChIToStructure;
import org.openscience.cdk.interfaces.IAtomContainer;
import org.openscience.cdk.interfaces.IChemFile;
import org.openscience.cdk.interfaces.IChemObjectBuilder;
import org.openscience.cdk.interfaces.IReaction;
import org.openscience.cdk.io.CMLReader;
import org.openscience.cdk.isomorphism.Transform;
import org.openscience.cdk.io.MDLV2000Reader;
import org.openscience.cdk.io.MDLV2000Writer;
import org.openscience.cdk.io.MDLV3000Reader;
import org.openscience.cdk.qsar.result.BooleanResult;
import org.openscience.cdk.qsar.result.DoubleArrayResult;
import org.openscience.cdk.qsar.result.DoubleResult;
import org.openscience.cdk.qsar.result.IDescriptorResult;
import org.openscience.cdk.qsar.result.IntegerArrayResult;
import org.openscience.cdk.qsar.result.IntegerResult;
import org.openscience.cdk.silent.SilentChemObjectBuilder;
import org.openscience.cdk.smiles.SmilesGenerator;
import org.openscience.cdk.smiles.SmilesParser;
import org.openscience.cdk.tools.CDKHydrogenAdder;
import org.openscience.cdk.modeling.builder3d.ModelBuilder3D;
import org.openscience.cdk.smarts.SmartsPattern;
import org.openscience.cdk.smirks.Smirks;
import org.openscience.cdk.smirks.SmirksOption;
import org.openscience.cdk.tools.manipulator.AtomContainerManipulator;
import org.openscience.cdk.tools.manipulator.ChemFileManipulator;

import java.io.ByteArrayInputStream;
import java.io.StringReader;
import java.io.StringWriter;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;
import java.util.Collections;
import java.util.EnumSet;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Set;

/**
 * Reading molecules from the text in a worksheet cell, and turning results back into
 * something a cell can hold.
 */
public final class Molecules {

    /** How many parsed molecules to keep. A sheet of this many cells reparses nothing. */
    private static final int CACHE_SIZE = 20000;

    /** Stands for "this text is not a molecule", so failures are cached too. */
    private static final IAtomContainer NOT_A_MOLECULE = SilentChemObjectBuilder.getInstance()
            .newAtomContainer();

    /** The property recording which notation the text was read as. */
    public static final String SOURCE = "source";

    private static final IChemObjectBuilder BUILDER = SilentChemObjectBuilder.getInstance();

    private static final SmilesGenerator SMILES_GENERATOR = new SmilesGenerator(
            org.openscience.cdk.smiles.SmiFlavor.Default);

    private static final Map<String, IAtomContainer> CACHE = Collections.synchronizedMap(
            new LinkedHashMap<String, IAtomContainer>(256, 0.75f, true) {
                private static final long serialVersionUID = 1L;

                @Override
                protected boolean removeEldestEntry(Map.Entry<String, IAtomContainer> eldest) {
                    return size() > CACHE_SIZE;
                }
            });

    /**
     * The SMARTS patterns seen so far. Compiling one costs more than matching it,
     * and a column of cells asks the same question of every row.
     */
    private static final Map<String, SmartsPattern> SMARTS = Collections.synchronizedMap(
            new LinkedHashMap<String, SmartsPattern>(64, 0.75f, true) {
                private static final long serialVersionUID = 1L;

                @Override
                protected boolean removeEldestEntry(Map.Entry<String, SmartsPattern> eldest) {
                    return size() > 256;
                }
            });

    /** The SMIRKS transforms seen so far, kept for the same reason. */
    private static final Map<String, Transform> SMIRKS = Collections.synchronizedMap(
            new LinkedHashMap<String, Transform>(64, 0.75f, true) {
                private static final long serialVersionUID = 1L;

                @Override
                protected boolean removeEldestEntry(Map.Entry<String, Transform> eldest) {
                    return size() > 256;
                }
            });

    private Molecules() {
    }

    /** The pattern this SMARTS stands for. */
    public static SmartsPattern smarts(String text) throws WorkerException {
        SmartsPattern pattern = SMARTS.get(text);
        if (pattern == null) {
            try {
                pattern = SmartsPattern.create(text);
            } catch (Exception e) {
                throw new WorkerException("Cannot read '" + text + "' as SMARTS.", e);
            }
            SMARTS.put(text, pattern);
        }
        return pattern;
    }

    /**
     * The transform this SMIRKS stands for, read the way the options say. The molecule
     * it is applied to has to go through {@link SmartsPattern#prepare} first.
     */
    public static Transform smirks(String text, String options) throws WorkerException {
        Set<SmirksOption> chosen = smirksOptions(options);
        String key = chosen + " " + text;
        Transform transform = SMIRKS.get(key);
        if (transform == null) {
            transform = new Transform();
            boolean read;
            try {
                read = Smirks.parse(transform, text, chosen);
            } catch (Exception e) {
                throw new WorkerException("Cannot read '" + text + "' as SMIRKS: "
                        + e.getMessage(), e);
            }
            if (!read) {
                throw new WorkerException("Cannot read '" + text + "' as SMIRKS: "
                        + transform.message());
            }
            SMIRKS.put(key, transform);
        }
        return transform;
    }

    /** CDK's own names for its options, separated by commas; none is CDK's default. */
    private static Set<SmirksOption> smirksOptions(String names) throws WorkerException {
        Set<SmirksOption> chosen = EnumSet.noneOf(SmirksOption.class);
        for (String part : names.split(",")) {
            String name = part.trim().toUpperCase(Locale.ROOT);
            if (name.isEmpty()) {
                continue;
            }
            if (name.equals("RDKIT")) {
                chosen.addAll(SmirksOption.RDKIT);
            } else if (name.equals("DAYLIGHT")) {
                chosen.addAll(SmirksOption.DAYLIGHT);
            } else {
                try {
                    chosen.add(SmirksOption.valueOf(name));
                } catch (IllegalArgumentException e) {
                    throw new WorkerException("'" + part.trim() + "' is not a SMIRKS option. Use RDKIT, "
                            + "DAYLIGHT, or any of " + Arrays.toString(SmirksOption.values()) + ".", e);
                }
            }
        }
        return chosen;
    }

    /**
     * The molecule with 3D coordinates, built rather than read.
     *
     * <p>Several of CDK's own descriptors -- WHIM, CPSA, the gravitational index,
     * the moment of inertia, length over breadth -- need coordinates, and a SMILES
     * has none, so without this they can never answer. The hydrogens are made
     * explicit first because the geometry is wrong without them.</p>
     *
     * <p>This takes tenths of a second for a molecule of ordinary size, which is
     * slow enough that it is a function of its own rather than something the
     * descriptors do behind the asker's back.</p>
     */
    public static IAtomContainer generate3D(String text) throws WorkerException {
        IAtomContainer molecule = parseRequired(text);
        try {
            IAtomContainer withHydrogens = molecule.clone();
            AtomContainerManipulator.convertImplicitToExplicitHydrogens(withHydrogens);
            return modelBuilder().generate3DCoordinates(withHydrogens, false);
        } catch (Exception e) {
            throw new WorkerException("No 3D coordinates could be generated for this molecule: "
                    + e.getMessage(), e);
        }
    }

    /**
     * The 3D model builder, made once: it reads a force field's parameters when it
     * is built, which is seconds of work, and then microseconds per molecule.
     */
    private static synchronized ModelBuilder3D modelBuilder() throws Exception {
        if (modelBuilder == null) {
            modelBuilder = ModelBuilder3D.getInstance(DefaultChemObjectBuilder.getInstance());
        }
        return modelBuilder;
    }

    private static ModelBuilder3D modelBuilder;

    public static IChemObjectBuilder builder() {
        return BUILDER;
    }

    public static SmilesParser smilesParser() {
        // A parser holds state while parsing, so each caller gets its own.
        return new SmilesParser(BUILDER);
    }

    public static SmilesGenerator smilesGenerator() {
        return SMILES_GENERATOR;
    }

    /**
     * The molecule the text stands for, or null when it is not a molecule.
     *
     * <p>The result is shared and must not be modified; use {@link #parseRequired} to get
     * a copy that a descriptor may change.
     */
    public static IAtomContainer parseShared(String text) {
        if (text == null) {
            return null;
        }
        IAtomContainer cached = CACHE.get(text);
        if (cached == null) {
            cached = read(text);
            if (cached == null) {
                cached = NOT_A_MOLECULE;
            }
            CACHE.put(text, cached);
        }
        return cached == NOT_A_MOLECULE ? null : cached;
    }

    /**
     * A private copy of the molecule the text stands for.
     *
     * @throws WorkerException when the text is not a molecule.
     */
    public static IAtomContainer parseRequired(String text) throws WorkerException {
        IAtomContainer molecule = parseShared(text);
        if (molecule == null) {
            throw new WorkerException("Cannot read '" + abbreviate(text) + "' as a molecule.");
        }
        try {
            IAtomContainer copy = molecule.clone();
            // clone() does not carry the properties over in every CDK version.
            copy.addProperties(molecule.getProperties());
            return copy;
        } catch (CloneNotSupportedException e) {
            throw new WorkerException("Cannot copy the molecule: " + e.getMessage(), e);
        }
    }

    private static String abbreviate(String text) {
        String single = text.replace('\n', ' ').replace('\r', ' ');
        return single.length() <= 40 ? single : single.substring(0, 40) + "...";
    }

    private static IAtomContainer read(String text) {
        // A line break means the text cannot be SMILES, InChI or a name.
        boolean multiline = text.indexOf('\n') >= 0 || text.indexOf('\r') >= 0;

        if (!multiline) {
            IAtomContainer molecule = readSmiles(text);
            if (molecule != null) {
                return tag(molecule, "SMILES");
            }
            molecule = readInChI(text);
            if (molecule != null) {
                return tag(molecule, "InChI");
            }
        }

        IAtomContainer molecule = readCml(text);
        if (molecule != null) {
            return tag(molecule, "CML");
        }
        molecule = readMolBlock(text, false);
        if (molecule != null) {
            return tag(molecule, "MolBlock");
        }
        molecule = readMolBlock(text, true);
        if (molecule != null) {
            return tag(molecule, "MolBlock");
        }
        return null;
    }

    private static IAtomContainer tag(IAtomContainer molecule, String notation) {
        molecule.setProperty(SOURCE, notation);
        return molecule;
    }

    private static IAtomContainer readSmiles(String text) {
        try {
            IAtomContainer molecule = smilesParser().parseSmiles(text);
            return molecule.getAtomCount() == 0 ? null : molecule;
        } catch (Exception e) {
            return null;
        }
    }

    private static IAtomContainer readInChI(String text) {
        if (!text.startsWith("InChI=")) {
            return null;
        }
        try {
            InChIToStructure structure = InChIGeneratorFactory.getInstance()
                    .getInChIToStructure(text, BUILDER);
            switch (structure.getStatus()) {
                case SUCCESS:
                case WARNING:
                    return structure.getAtomContainer();
                default:
                    return null;
            }
        } catch (Exception e) {
            return null;
        }
    }

    private static IAtomContainer readCml(String text) {
        if (text.indexOf('<') < 0) {
            return null;
        }
        try (CMLReader reader = new CMLReader(
                new ByteArrayInputStream(text.getBytes(StandardCharsets.UTF_8)))) {
            List<IAtomContainer> containers = ChemFileManipulator.getAllAtomContainers(
                    reader.read(DefaultChemObjectBuilder.getInstance().newInstance(IChemFile.class)));
            return containers.isEmpty() ? null : containers.get(0);
        } catch (Exception e) {
            return null;
        }
    }

    private static IAtomContainer readMolBlock(String text, boolean v3000) {
        try {
            IAtomContainer molecule = BUILDER.newAtomContainer();
            if (v3000) {
                try (MDLV3000Reader reader = new MDLV3000Reader(new StringReader(text))) {
                    molecule = reader.read(molecule);
                }
            } else {
                try (MDLV2000Reader reader = new MDLV2000Reader(new StringReader(text))) {
                    molecule = reader.read(molecule);
                }
            }
            return molecule == null || molecule.getAtomCount() == 0 ? null : molecule;
        } catch (Exception e) {
            return null;
        }
    }

    public static String toMolBlock(IAtomContainer molecule) throws WorkerException {
        try (StringWriter text = new StringWriter()) {
            try (MDLV2000Writer writer = new MDLV2000Writer(text)) {
                writer.writeMolecule(molecule);
            }
            return text.toString();
        } catch (Exception e) {
            throw new WorkerException("Cannot write the molecule as a MOL block: " + e.getMessage(), e);
        }
    }

    /** The text to put back in a cell, in the notation the molecule was read from. */
    public static String toIdent(IAtomContainer molecule) throws CDKException {
        Object source = molecule.getProperty(SOURCE);
        if ("MolBlock".equals(source) || "CML".equals(source)) {
            try {
                return toMolBlock(molecule);
            } catch (WorkerException e) {
                return SMILES_GENERATOR.create(molecule);
            }
        }
        if ("InChI".equals(source)) {
            try {
                return InChIGeneratorFactory.getInstance()
                        .getInChIGenerator(molecule).getInchi();
            } catch (Exception e) {
                // An InChI that cannot be written back is still a molecule.
                return SMILES_GENERATOR.create(molecule);
            }
        }
        return SMILES_GENERATOR.create(molecule);
    }

    public static boolean isReactionSmiles(String text) {
        int space = text.indexOf(' ');
        String head = space < 0 ? text : text.substring(0, space);
        return head.indexOf('>') >= 0;
    }

    public static IReaction parseReaction(String text) throws WorkerException {
        try {
            return smilesParser().parseReactionSmiles(text);
        } catch (Exception e) {
            throw new WorkerException("Cannot read '" + abbreviate(text) + "' as a reaction: "
                    + e.getMessage(), e);
        }
    }

    public static boolean has3DCoordinates(IAtomContainer molecule) {
        return GeometryUtil.has3DCoordinates(molecule);
    }

    /** Works out the atom types and adds the hydrogens they imply. */
    public static void addImplicitHydrogens(IAtomContainer molecule) throws CDKException {
        AtomContainerManipulator.percieveAtomTypesAndConfigureAtoms(molecule);
        CDKHydrogenAdder.getInstance(molecule.getBuilder()).addImplicitHydrogens(molecule);
    }

    /**
     * A fingerprint as the string of '0' and '1' that goes in a cell.
     *
     * <p>The length is the fingerprinter's own, not the bit set's: CDK rounds a bit set
     * up to whole 64-bit words, and those padding bits are not part of the fingerprint.
     */
    public static String toBitString(IBitFingerprint fingerprint, int length) {
        if (length <= 0 || length > fingerprint.size()) {
            length = (int) fingerprint.size();
        }
        StringBuilder bits = new StringBuilder(length);
        for (int i = 0; i < length; i++) {
            bits.append(fingerprint.get(i) ? '1' : '0');
        }
        return bits.toString();
    }

    /** A number as it should read in a cell: without a pointless trailing ".0". */
    public static String toText(double value) {
        if (Double.isNaN(value)) {
            return "#N/A";
        }
        if (Double.isInfinite(value)) {
            return "#NUM!";
        }
        if (value == Math.rint(value) && Math.abs(value) < 1e15) {
            return Long.toString((long) value);
        }
        // Plain digits, never "4.88E-4": a worksheet is read, not parsed.
        return new java.math.BigDecimal(Double.toString(value)).toPlainString();
    }

    /**
     * The value of a descriptor: a number when it is one, a JSON array when the
     * descriptor has several.
     *
     * <p>A list used to be joined with ", ", which reads well enough and parses
     * badly: a comma is also what a decimal point is in much of the world, and
     * nothing said where one value ended. JSON says it exactly, and Excel has
     * had a function to take it apart since 365.</p>
     */
    public static Object toValue(IDescriptorResult result) {
        if (result instanceof DoubleResult) {
            return ((DoubleResult) result).doubleValue();
        }
        if (result instanceof IntegerResult) {
            return (double) ((IntegerResult) result).intValue();
        }
        if (result instanceof BooleanResult) {
            return ((BooleanResult) result).booleanValue();
        }
        if (result instanceof DoubleArrayResult) {
            DoubleArrayResult values = (DoubleArrayResult) result;
            JsonArray array = new JsonArray(values.length());
            for (int i = 0; i < values.length(); i++) {
                array.add(toNumber(values.get(i)));
            }
            return array;
        }
        if (result instanceof IntegerArrayResult) {
            IntegerArrayResult values = (IntegerArrayResult) result;
            JsonArray array = new JsonArray(values.length());
            for (int i = 0; i < values.length(); i++) {
                array.add(values.get(i));
            }
            return array;
        }
        return result == null ? null : result.toString();
    }

    /**
     * One number of a list, written the way {@link #toText} writes a single one.
     *
     * <p>Gson would otherwise put 4.88E-4 in the array, and a reader of the cell
     * should not have to know what that means. A BigDecimal built from the plain
     * digits keeps them: it is still a JSON number, just not an exponent.</p>
     *
     * <p>A value with no number to give -- a descriptor that failed for one of
     * its components -- becomes null, which is JSON for "nothing here" and is
     * what the rest of the add-in already uses for it.</p>
     */
    private static JsonElement toNumber(double value) {
        if (Double.isNaN(value) || Double.isInfinite(value)) {
            return JsonNull.INSTANCE;
        }
        return new JsonPrimitive(new java.math.BigDecimal(toText(value)));
    }
}
