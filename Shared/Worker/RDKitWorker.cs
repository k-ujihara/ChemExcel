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


using System.IO;

namespace ChemExcel.Worker
{
    /// <summary>
    /// Where the RDKit worker lives and how to start it.
    /// </summary>
    /// <remarks>
    /// The worker is a Python program. The Python it runs on is shipped with it, with
    /// RDKit already installed, so nothing has to be installed on the machine and no
    /// other Python on the machine can change how the add-in behaves.
    /// </remarks>
    public static class RDKitWorker
    {
        /// <summary>The folder the worker's runtime is laid down in.</summary>
        public const string FolderName = "RDKit-Worker";

        /// <summary>The file that proves a folder holds the worker.</summary>
        public const string ScriptName = "rdkit_worker.py";

        /// <summary>
        /// Where the worker is: beside the add-in once it is installed, or in the
        /// repository while it is being developed.
        /// </summary>
        /// <exception cref="WorkerException">The worker is not where it should be.</exception>
        public static string RuntimeFolder()
        {
            string runtime = WorkerLaunch.FindRuntime(FolderName, ScriptName);
            if (runtime == null)
            {
                throw new WorkerException(
                    "The RDKit toolkit is not installed with this add-in. "
                    + $"Expected to find {ScriptName} in a {FolderName} folder beside it.");
            }
            return runtime;
        }

        /// <summary>
        /// How to start the worker.
        /// </summary>
        /// <exception cref="WorkerException">The worker is not where it should be.</exception>
        public static WorkerLaunch Describe()
        {
            string runtime = RuntimeFolder();

            string python = Path.Combine(runtime, "python", "python.exe");
            string script = Path.Combine(runtime, ScriptName);

            // -E and -s keep the machine's PYTHONPATH and user site-packages out: the
            // add-in runs against the RDKit shipped with it and nothing else.
            var launch = new WorkerLaunch(
                "The RDKit toolkit",
                python,
                $"-E -s -u \"{script}\"",
                runtime);
            launch.Environment["PYTHONIOENCODING"] = "utf-8";
            return launch;
        }
    }
}
