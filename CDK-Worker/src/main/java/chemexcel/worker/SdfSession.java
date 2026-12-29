/*
 * MIT License
 *
 * Copyright (c) 2020-2026 Kazuya Ujihara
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
import com.google.gson.JsonObject;

import org.openscience.cdk.CDKConstants;
import org.openscience.cdk.interfaces.IAtomContainer;
import org.openscience.cdk.io.iterator.IteratingSDFReader;

import java.io.BufferedReader;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.atomic.AtomicInteger;

/**
 * Reading an SD file a record at a time, so that a file of any size can be imported
 * while the add-in keeps its progress bar moving and stays cancellable.
 */
public final class SdfSession {

    private static final Map<Integer, SdfSession> OPEN = new ConcurrentHashMap<>();
    private static final AtomicInteger NEXT_HANDLE = new AtomicInteger(1);

    private final BufferedReader reader;
    private final IteratingSDFReader records;

    private SdfSession(BufferedReader reader, IteratingSDFReader records) {
        this.reader = reader;
        this.records = records;
    }

    public static void register(Registry registry) {
        registry.addInternal("$sdf_open", args -> {
            BufferedReader reader = Files.newBufferedReader(
                    Paths.get(args.text(0)), StandardCharsets.UTF_8);
            IteratingSDFReader records = new IteratingSDFReader(reader, Molecules.builder(), true);
            int handle = NEXT_HANDLE.getAndIncrement();
            OPEN.put(handle, new SdfSession(reader, records));
            return (double) handle;
        });

        registry.addInternal("$sdf_next", args -> {
            SdfSession session = OPEN.get(args.integer(0, -1));
            if (session == null) {
                throw new WorkerException("The SD file is no longer open.");
            }
            return session.next();
        });

        registry.addInternal("$sdf_close", args -> {
            SdfSession session = OPEN.remove(args.integer(0, -1));
            if (session != null) {
                session.close();
            }
            return null;
        });
    }

    /**
     * The next record as a JSON object of title, MOL block, CXSMILES and data fields, or null
     * at the end of the file. A record CDK cannot read is reported in place of the molecule,
     * so that one bad record does not end the import.
     */
    private JsonObject next() {
        while (records.hasNext()) {
            IAtomContainer molecule;
            try {
                molecule = records.next();
            } catch (Exception e) {
                return failure(e.getMessage());
            }
            if (molecule == null) {
                continue;
            }

            JsonObject record = new JsonObject();
            Object title = molecule.getProperty(CDKConstants.TITLE);
            record.addProperty("title", title == null ? "" : title.toString());

            try {
                record.addProperty("molblock", Molecules.toMolBlock(molecule));
            } catch (WorkerException e) {
                return failure(e.getMessage());
            }

            record.addProperty("cxsmiles", cxSmiles(molecule));

            JsonArray fields = new JsonArray();
            for (Map.Entry<Object, Object> property : molecule.getProperties().entrySet()) {
                if (!(property.getKey() instanceof String)) {
                    continue;
                }
                String key = (String) property.getKey();
                if (key.equals(CDKConstants.TITLE) || key.startsWith("cdk:")) {
                    continue;
                }
                JsonObject field = new JsonObject();
                field.addProperty("name", key);
                field.addProperty("value", property.getValue() == null ? "" : property.getValue().toString());
                fields.add(field);
            }
            record.add("fields", fields);
            return record;
        }
        return null;
    }

    /**
     * The CXSMILES of the molecule as the file has it, hydrogens and all, but without its
     * coordinates: that is what CDK's default flavour writes. Empty when it has none, as
     * with a query atom: the rest of the record is still worth having.
     */
    private static String cxSmiles(IAtomContainer molecule) {
        try {
            return Molecules.smilesGenerator().create(molecule);
        } catch (Exception e) {
            return "";
        }
    }

    private static JsonObject failure(String message) {
        JsonObject record = new JsonObject();
        record.addProperty("title", message == null ? "This record could not be read." : message);
        record.addProperty("molblock", "");
        record.addProperty("cxsmiles", "");
        record.add("fields", new JsonArray());
        return record;
    }

    private void close() {
        try {
            records.close();
        } catch (IOException e) {
            // The import is over; nothing useful is left to do about it.
        }
        try {
            reader.close();
        } catch (IOException e) {
            // As above.
        }
    }
}
