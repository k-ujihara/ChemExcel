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

import com.google.gson.Gson;
import com.google.gson.JsonObject;
import com.google.gson.JsonParseException;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.io.PrintStream;
import java.io.Writer;
import java.io.OutputStreamWriter;
import java.io.BufferedWriter;
import java.nio.charset.StandardCharsets;

/**
 * Entry point of the CDK worker.
 *
 * <p>The worker speaks line-delimited JSON on its standard input and output; see
 * {@link Protocol}. It is started by CDK-Excel and lives as long as Excel does.
 *
 * <p>With {@code --manifest} it instead prints the list of functions it serves and exits.
 * The build uses that to produce the function manifest shipped with the add-in, so that
 * the worksheet functions and the worker can never drift apart.
 */
public final class Main {

    private Main() {
    }

    public static void main(String[] args) throws Exception {
        // CDK and its dependencies write to standard output; that would corrupt the
        // protocol, so the real stdout is taken away before anything else runs.
        OutputStream stdout = new java.io.FileOutputStream(java.io.FileDescriptor.out);
        System.setOut(new PrintStream(new java.io.FileOutputStream(java.io.FileDescriptor.err), true, "UTF-8"));

        Registry registry = CdkFunctions.createRegistry();

        if (args.length > 0 && "--manifest".equals(args[0])) {
            Writer writer = new OutputStreamWriter(stdout, StandardCharsets.UTF_8);
            new Gson().toJson(registry.manifest(), writer);
            writer.write(System.lineSeparator());
            writer.flush();
            return;
        }

        serve(stdout, registry);
    }

    private static void serve(OutputStream stdout, Registry registry) throws Exception {
        Gson gson = new Gson();
        BufferedReader in = new BufferedReader(new InputStreamReader(System.in, StandardCharsets.UTF_8));
        BufferedWriter out = new BufferedWriter(new OutputStreamWriter(stdout, StandardCharsets.UTF_8));

        String line;
        while ((line = in.readLine()) != null) {
            if (line.isEmpty()) {
                continue;
            }

            JsonObject response;
            try {
                response = Protocol.handle(registry, gson.fromJson(line, JsonObject.class));
            } catch (JsonParseException e) {
                response = Protocol.error(null, "Malformed request: " + e.getMessage());
            }

            gson.toJson(response, out);
            out.write('\n');
            out.flush();
        }
    }
}
