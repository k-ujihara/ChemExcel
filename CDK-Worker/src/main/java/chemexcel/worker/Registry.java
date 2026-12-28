/*
 * MIT License
 *
 * Copyright (c) 2026 Kazuya Ujihara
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
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/**
 * What the worker can do, and how it should appear in Excel.
 *
 * <p>Every function is registered once, here, with the names and descriptions the
 * worksheet shows. The build dumps this as a manifest the add-in reads at start-up, so
 * adding a function to the worker is all it takes to get it into Excel.
 */
public final class Registry {

    /** One function the worker serves. */
    public interface Function {
        Object call(Protocol.Args args) throws Exception;
    }

    /** A function's entry: what Excel shows, and what runs. */
    public static final class Entry {
        public final String name;
        public final String description;
        public final List<Parameter> parameters;
        public final boolean hidden;
        public final transient Function function;

        Entry(String name, String description, List<Parameter> parameters, boolean hidden, Function function) {
            this.name = name;
            this.description = description;
            this.parameters = parameters;
            this.hidden = hidden;
            this.function = function;
        }
    }

    /** One argument of a function, as Excel's formula tooltip shows it. */
    public static final class Parameter {
        public final String name;
        public final String description;
        public final boolean optional;

        public Parameter(String name, String description, boolean optional) {
            this.name = name;
            this.description = description;
            this.optional = optional;
        }
    }

    /** The manifest shipped with the add-in. */
    public static final class Manifest {
        public int version;
        public String toolkit;
        public String toolkitVersion;
        public List<Entry> functions;
    }

    private final Map<String, Entry> entries = new LinkedHashMap<>();
    private final String toolkit;
    private final String toolkitVersion;

    public Registry(String toolkit, String toolkitVersion) {
        this.toolkit = toolkit;
        this.toolkitVersion = toolkitVersion;
    }

    /** A function the worksheet can call. */
    public Registry add(String name, String description, Function function, Parameter... parameters) {
        return put(name, description, false, function, parameters);
    }

    /** A function the add-in calls but the worksheet does not see, such as drawing. */
    public Registry addInternal(String name, Function function) {
        return put(name, "", true, function);
    }

    private Registry put(String name, String description, boolean hidden, Function function, Parameter... parameters) {
        if (entries.containsKey(name)) {
            throw new IllegalStateException("Function '" + name + "' is registered twice.");
        }
        List<Parameter> list = new ArrayList<>();
        for (Parameter parameter : parameters) {
            list.add(parameter);
        }
        entries.put(name, new Entry(name, description, list, hidden, function));
        return this;
    }

    /** The molecule argument every descriptor takes. */
    public static Parameter molecule() {
        return new Parameter("molecule_ident", "SMILES, InChI, CML or MOL block of the molecule.", false);
    }

    public static Parameter required(String name, String description) {
        return new Parameter(name, description, false);
    }

    public static Parameter optional(String name, String description) {
        return new Parameter(name, description, true);
    }

    public Entry find(String name) {
        return entries.get(name);
    }

    public Manifest manifest() {
        Manifest manifest = new Manifest();
        manifest.version = Protocol.VERSION;
        manifest.toolkit = toolkit;
        manifest.toolkitVersion = toolkitVersion;
        manifest.functions = new ArrayList<>();
        for (Entry entry : entries.values()) {
            if (!entry.hidden) {
                manifest.functions.add(entry);
            }
        }
        return manifest;
    }
}
