// MIT License
//
// Copyright (c) 2026 Kazuya Ujihara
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

using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace ChemExcel.AddIn
{
    /// <summary>
    /// A record of what the add-in did, kept in a file.
    /// </summary>
    /// <remarks>
    /// An Office add-in that fails has nowhere to say so: Excel shows no console, and
    /// a message box during startup would be worse than the fault. So the add-in writes
    /// here instead, and the ribbon's Status button says where to look. A log that has
    /// grown to a megabyte is put aside as log.old.txt, in place of the one before it, so
    /// the two together stay near two megabytes and the latest entries are always there.
    /// </remarks>
    public static class ChemLog
    {
        private const long MaximumBytes = 1024 * 1024;

        private static readonly object Gate = new object();

        private static string path;

        /// <summary>Where the log is, once <see cref="Open"/> has been called.</summary>
        public static string Path => path;

        /// <summary>
        /// Starts a log for a product, or carries on with the one it has.
        /// </summary>
        public static void Open(string productName)
        {
            lock (Gate)
            {
                path = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    productName,
                    "log.txt");

                try
                {
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                }
                catch (Exception)
                {
                    // Without somewhere to write, the add-in carries on in silence; it
                    // is a log, and losing it must not cost the person their work.
                    path = null;
                }
            }

            Write($"{productName} started.");
        }

        /// <summary>Notes something that happened.</summary>
        public static void Write(string message)
        {
            System.Diagnostics.Trace.WriteLine(message);

            lock (Gate)
            {
                if (path == null)
                {
                    return;
                }

                PutAsideWhenFull();
                try
                {
                    File.AppendAllText(
                        path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                            + "  " + message + Environment.NewLine,
                        Encoding.UTF8);
                }
                catch (Exception)
                {
                    path = null;
                }
            }
        }

        private static void PutAsideWhenFull()
        {
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length < MaximumBytes)
                {
                    return;
                }
                string old = System.IO.Path.ChangeExtension(path, ".old.txt");
                File.Delete(old);
                file.MoveTo(old);
            }
            catch (Exception e)
            {
                // Somebody has one of them open, perhaps another Excel. The log grows a
                // little longer, and the next entry tries again.
                System.Diagnostics.Trace.WriteLine($"The log could not be put aside: {e.Message}");
            }
        }
    }
}
