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
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace ChemExcel.Worker
{
    /// <summary>How to start a toolkit worker, and where to find it.</summary>
    public sealed class WorkerLaunch
    {
        public WorkerLaunch(string description, string fileName, string arguments,
                            string workingDirectory)
        {
            Description = description;
            FileName = fileName;
            Arguments = arguments;
            WorkingDirectory = workingDirectory;
            Environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>What to call this worker when something goes wrong.</summary>
        public string Description { get; }

        public string FileName { get; }

        public string Arguments { get; }

        public string WorkingDirectory { get; }

        public IDictionary<string, string> Environment { get; }

        /// <summary>
        /// Finds the folder holding a worker's runtime.
        /// </summary>
        /// <remarks>
        /// Installed, the worker sits next to the add-in. In a working copy it sits in
        /// the worker project's <c>dist</c> folder, which is several levels above the
        /// build output, so the folders above are searched as well. The same code then
        /// runs from a developer's build and from an installation.
        /// </remarks>
        /// <param name="folderName">The worker project's name, such as CDK-Worker.</param>
        /// <param name="marker">A file that must be in the folder, proving it is the one.</param>
        /// <returns>The folder, or <see langword="null"/> when there is none.</returns>
        public static string FindRuntime(string folderName, string marker)
        {
            var candidates = new List<string>();
            string addInFolder = AddInFolder();

            if (addInFolder != null)
            {
                // What the installer lays down: <add-in>\CDK-Worker\cdk-worker.jar
                candidates.Add(Path.Combine(addInFolder, folderName));

                // A working copy: <repository>\CDK-Worker\dist\cdk-worker.jar
                var folder = new DirectoryInfo(addInFolder);
                for (int level = 0; level < 6 && folder != null; level++)
                {
                    candidates.Add(Path.Combine(folder.FullName, folderName, "dist"));
                    folder = folder.Parent;
                }
            }

            foreach (string candidate in candidates)
            {
                if (File.Exists(Path.Combine(candidate, marker)))
                {
                    return candidate;
                }
            }
            return null;
        }

        /// <summary>
        /// Where the add-in was installed, when the host knows better than the assembly
        /// does. Excel-DNA loads the add-in from bytes, so the assembly cannot say where
        /// it came from; the add-in sets this from the .xll's own path instead.
        /// </summary>
        public static string FolderOverride { get; set; }

        /// <summary>The folder the add-in was installed in.</summary>
        /// <remarks>
        /// Not <c>Assembly.Location</c>: the Office runtime copies an add-in into a
        /// cache under the person's profile and runs it from there, so Location names
        /// the copy, several folders away from the worker and the .xll. CodeBase keeps
        /// the original path, which is the one that matters here.
        /// </remarks>
        public static string AddInFolder()
        {
            if (!string.IsNullOrEmpty(FolderOverride))
            {
                return FolderOverride;
            }

            var assembly = Assembly.GetExecutingAssembly();
            try
            {
                string codeBase = assembly.CodeBase;
                if (!string.IsNullOrEmpty(codeBase))
                {
                    var uri = new Uri(codeBase);
                    if (uri.IsFile)
                    {
                        return Path.GetDirectoryName(uri.LocalPath);
                    }
                }
            }
            catch (Exception e) when (e is NotSupportedException || e is UriFormatException)
            {
                // Loaded from bytes, as Excel-DNA does when packing the add-in.
            }

            try
            {
                string location = assembly.Location;
                if (!string.IsNullOrEmpty(location))
                {
                    return Path.GetDirectoryName(location);
                }
            }
            catch (NotSupportedException)
            {
            }

            try
            {
                return Path.GetDirectoryName(new Uri(assembly.CodeBase).LocalPath);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
