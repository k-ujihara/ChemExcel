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

using System;

using System.IO;

namespace ChemExcel.AddIn
{
    /// <summary>A file that is deleted when it is no longer needed.</summary>
    public sealed class TempFile : IDisposable
    {
        public TempFile(string extension)
        {
            FileName = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + (extension ?? ""));
        }

        public string FileName { get; private set; }

        public void Dispose()
        {
            string name = FileName;
            FileName = null;
            if (name == null)
            {
                return;
            }

            try
            {
                if (File.Exists(name))
                {
                    File.Delete(name);
                }
            }
            catch (IOException e)
            {
                // Windows will clear the temporary folder in its own time.
                ChemLog.Write($"A temporary file could not be deleted: {e.Message}");
            }
            catch (UnauthorizedAccessException e)
            {
                ChemLog.Write($"A temporary file could not be deleted: {e.Message}");
            }
        }
    }
}
