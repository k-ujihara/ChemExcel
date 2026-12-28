// MIT License
//
// Copyright (c) 2020-2026 Kazuya Ujihara
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using ChemExcel.Worker;
using System;

using System.IO;

namespace ChemExcel.AddIn
{
    /// <summary>
    /// Draws the structure a cell describes, into a temporary image file.
    /// </summary>
    /// <remarks>
    /// The drawing is the toolkit's own, so both add-ins ask their worker for it in the
    /// same way and differ only in what comes back.
    /// </remarks>
    public sealed class PictureGenerator
    {
        private readonly WorkerClient worker;
        private readonly ChemSettings settings;

        public PictureGenerator(WorkerClient worker, ChemSettings settings)
        {
            this.worker = worker;
            this.settings = settings;
        }

        /// <summary>
        /// Draws <paramref name="text"/> at a size that suits a cell of the given size.
        /// </summary>
        /// <param name="text">What the cell says: SMILES, InChI, a MOL block or a reaction.</param>
        /// <param name="width">The cell's width, in points.</param>
        /// <param name="height">The cell's height, in points.</param>
        /// <returns>
        /// The image file, which the caller disposes, or <see langword="null"/> when the
        /// cell does not describe a structure.
        /// </returns>
        public TempFile Generate(string text, double width, double height)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            Scale(ref width, ref height);

            var file = new TempFile(settings.ImageExtension);
            try
            {
                worker.Call("$depict",
                    text,
                    file.FileName,
                    settings.ImageType.ToLowerInvariant(),
                    settings.Foreground,
                    settings.Background,
                    width,
                    height);

                if (!File.Exists(file.FileName))
                {
                    file.Dispose();
                    return null;
                }
                return file;
            }
            catch (WorkerException e)
            {
                // A cell that is not a structure is the usual reason; it is not worth
                // interrupting a sweep over a whole column for.
                ChemLog.Write($"No picture for this cell: {e.Message}");
                file.Dispose();
                return null;
            }
        }

        /// <summary>
        /// Grows the picture so its shortest edge reaches the chosen minimum, keeping
        /// the cell's proportions. A picture made at the cell's own size looks coarse
        /// as soon as the sheet is zoomed or printed.
        /// </summary>
        private void Scale(ref double width, ref double height)
        {
            if (width <= 0 || height <= 0)
            {
                width = height = settings.MinimumEdgePixels;
                return;
            }

            double shortest = Math.Min(width, height);
            if (shortest < settings.MinimumEdgePixels)
            {
                double factor = settings.MinimumEdgePixels / shortest;
                width *= factor;
                height *= factor;
            }
        }
    }
}
