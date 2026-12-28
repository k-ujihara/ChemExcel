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

import com.google.gson.JsonArray;
import com.google.gson.JsonElement;
import com.google.gson.JsonNull;
import com.google.gson.JsonObject;
import com.google.gson.JsonPrimitive;

/**
 * The request/response format spoken over the worker's standard input and output.
 *
 * <p>One request and one response per line, both JSON objects:
 *
 * <pre>
 *   --&gt; {"id": 7, "fn": "CDK_XLogP", "args": ["c1ccccc1C"]}
 *   &lt;-- {"id": 7, "ok": true, "value": 2.459}
 *   &lt;-- {"id": 7, "ok": false, "error": "..."}
 * </pre>
 *
 * <p>A missing optional argument is sent as JSON {@code null}, so that the position of
 * every later argument is kept. The response value is a JSON number, string, boolean or
 * null; anything richer is encoded by the function itself as a string, because that is
 * what a worksheet cell can hold.
 *
 * <p>The protocol is identical in the RDKit worker (see {@code rdkit_worker.py}), so that
 * both add-ins share the .NET client.
 */
public final class Protocol {

    /** Incompatible changes to the wire format bump this; the client refuses a mismatch. */
    public static final int VERSION = 1;

    private Protocol() {
    }

    public static JsonObject handle(Registry registry, JsonObject request) {
        JsonElement id = request == null ? null : request.get("id");

        if (request == null) {
            return error(null, "Empty request.");
        }

        JsonElement fnElement = request.get("fn");
        if (fnElement == null || !fnElement.isJsonPrimitive()) {
            return error(id, "Request has no function name.");
        }
        String name = fnElement.getAsString();

        JsonElement argsElement = request.get("args");
        JsonArray args = argsElement != null && argsElement.isJsonArray()
                ? argsElement.getAsJsonArray()
                : new JsonArray();

        if ("$ping".equals(name)) {
            return ok(id, new JsonPrimitive(VERSION));
        }

        Registry.Entry entry = registry.find(name);
        if (entry == null) {
            return error(id, "Unknown function '" + name + "'.");
        }

        try {
            return ok(id, toJson(entry.function.call(new Args(args))));
        } catch (WorkerException e) {
            // A refusal the caller is expected to see, such as unparsable input.
            return error(id, e.getMessage());
        } catch (Throwable e) {
            return error(id, describe(e));
        }
    }

    public static JsonObject ok(JsonElement id, JsonElement value) {
        JsonObject response = new JsonObject();
        response.add("id", id == null ? JsonNull.INSTANCE : id);
        response.addProperty("ok", true);
        response.add("value", value == null ? JsonNull.INSTANCE : value);
        return response;
    }

    public static JsonObject error(JsonElement id, String message) {
        JsonObject response = new JsonObject();
        response.add("id", id == null ? JsonNull.INSTANCE : id);
        response.addProperty("ok", false);
        response.addProperty("error", message);
        return response;
    }

    private static JsonElement toJson(Object value) {
        if (value == null) {
            return JsonNull.INSTANCE;
        }
        if (value instanceof JsonElement) {
            return (JsonElement) value;
        }
        if (value instanceof Number) {
            return new JsonPrimitive((Number) value);
        }
        if (value instanceof Boolean) {
            return new JsonPrimitive((Boolean) value);
        }
        return new JsonPrimitive(value.toString());
    }

    private static String describe(Throwable e) {
        Throwable root = e;
        while (root.getCause() != null && root.getCause() != root) {
            root = root.getCause();
        }
        String message = root.getMessage();
        return message == null || message.isEmpty()
                ? root.getClass().getSimpleName()
                : root.getClass().getSimpleName() + ": " + message;
    }

    /** The arguments of one call, with the conversions the functions need. */
    public static final class Args {

        private final JsonArray values;

        Args(JsonArray values) {
            this.values = values;
        }

        public int count() {
            return values.size();
        }

        public boolean isMissing(int index) {
            if (index >= values.size()) {
                return true;
            }
            JsonElement element = values.get(index);
            return element == null || element.isJsonNull()
                    || (element.isJsonPrimitive() && element.getAsJsonPrimitive().isString()
                        && element.getAsString().isEmpty());
        }

        /** A required string argument. */
        public String text(int index) throws WorkerException {
            if (index >= values.size() || values.get(index).isJsonNull()) {
                throw new WorkerException("Argument " + (index + 1) + " is required.");
            }
            return values.get(index).getAsString();
        }

        public String text(int index, String fallback) {
            return isMissing(index) ? fallback : values.get(index).getAsString();
        }

        public double number(int index, double fallback) {
            if (isMissing(index)) {
                return fallback;
            }
            JsonElement element = values.get(index);
            if (element.isJsonPrimitive() && element.getAsJsonPrimitive().isString()) {
                try {
                    return Double.parseDouble(element.getAsString());
                } catch (NumberFormatException e) {
                    return fallback;
                }
            }
            return element.getAsDouble();
        }

        public int integer(int index, int fallback) {
            return (int) number(index, fallback);
        }

        public boolean flag(int index, boolean fallback) {
            if (isMissing(index)) {
                return fallback;
            }
            JsonElement element = values.get(index);
            if (element.isJsonPrimitive() && element.getAsJsonPrimitive().isString()) {
                return Boolean.parseBoolean(element.getAsString());
            }
            return element.getAsBoolean();
        }
    }
}
