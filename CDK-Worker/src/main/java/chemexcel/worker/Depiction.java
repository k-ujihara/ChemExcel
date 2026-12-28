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

import org.openscience.cdk.depict.DepictionGenerator;
import org.openscience.cdk.interfaces.IAtom;
import org.openscience.cdk.renderer.color.CDK2DAtomColors;
import org.openscience.cdk.renderer.color.IAtomColorer;
import org.openscience.cdk.renderer.color.UniColor;

import java.awt.Color;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.Paths;
import java.util.regex.Pattern;

/**
 * Drawing a molecule or a reaction into a file for the add-in to put on the worksheet.
 */
public final class Depiction {

    /** The backdrop CDK draws for a transparent background; it has to go. */
    private static final Pattern TRANSPARENT_RECT = Pattern.compile(
            "<rect\\s+x='0'\\s+y='0'[^/]*?rgba\\(\\s*\\d+\\s*,\\s*\\d+\\s*,\\s*\\d+\\s*,\\s*0(\\.0*)?\\s*\\)[^/]*?/>");

    private Depiction() {
    }

    public static void register(Registry registry) {
        registry.addInternal("$depict", args -> {
            String text = args.text(0);
            Path file = Paths.get(args.text(1));
            String format = args.text(2, "svg").toLowerCase(java.util.Locale.ROOT);
            String foreground = args.text(3, "color");
            String background = args.text(4, "white");
            double width = args.number(5, -1);
            double height = args.number(6, -1);

            DepictionGenerator generator = new DepictionGenerator()
                    .withAtomColors(colorer(foreground))
                    .withBackgroundColor(color(background));
            if (width > 0 && height > 0) {
                generator = generator.withSize(width, height).withFillToFit();
            }

            org.openscience.cdk.depict.Depiction depiction;
            if (Molecules.isReactionSmiles(text)) {
                depiction = generator.depict(Molecules.parseReaction(text));
            } else {
                depiction = generator.depict(Molecules.parseRequired(text));
            }

            depiction.writeTo(format, file.toString());

            if ("svg".equals(format) && isTransparent(background)) {
                stripBackdrop(file);
            }
            return file.toString();
        });
    }

    private static void stripBackdrop(Path file) throws IOException {
        String svg = new String(Files.readAllBytes(file), StandardCharsets.UTF_8);
        String stripped = TRANSPARENT_RECT.matcher(svg).replaceAll("");
        if (!stripped.equals(svg)) {
            Files.write(file, stripped.getBytes(StandardCharsets.UTF_8));
        }
    }

    private static boolean isTransparent(String name) {
        return "transparent".equalsIgnoreCase(name);
    }

    private static IAtomColorer colorer(String name) {
        switch (name.toLowerCase(java.util.Locale.ROOT)) {
            case "black":
                return new UniColor(Color.BLACK);
            case "white":
                return new UniColor(Color.WHITE);
            case "cob":
                return new ReplaceBlack(Color.WHITE);
            case "nob":
                return new ReplaceBlack(new Color(0x00, 0xFF, 0x0E));
            case "color":
            default:
                return new CDK2DAtomColors();
        }
    }

    private static Color color(String name) {
        if (isTransparent(name)) {
            return new Color(0, 0, 0, 0);
        }
        if (name.startsWith("#")) {
            try {
                return Color.decode(name);
            } catch (NumberFormatException e) {
                return Color.WHITE;
            }
        }
        switch (name.toLowerCase(java.util.Locale.ROOT)) {
            case "black":
                return Color.BLACK;
            case "white":
                return Color.WHITE;
            default:
                return Color.WHITE;
        }
    }

    /**
     * The usual element colours, except that carbon and the other black atoms take a
     * colour that can be read on a dark background.
     */
    private static final class ReplaceBlack implements IAtomColorer {

        private static final CDK2DAtomColors COLORS = new CDK2DAtomColors();

        private final Color replacement;

        ReplaceBlack(Color replacement) {
            this.replacement = replacement;
        }

        @Override
        public Color getAtomColor(IAtom atom) {
            return replace(COLORS.getAtomColor(atom));
        }

        @Override
        public Color getAtomColor(IAtom atom, Color fallback) {
            return replace(COLORS.getAtomColor(atom, fallback));
        }

        private Color replace(Color color) {
            return Color.BLACK.equals(color) ? replacement : color;
        }
    }
}
