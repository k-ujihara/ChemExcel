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
    /// Where the CDK worker lives and how to start it.
    /// </summary>
    /// <remarks>
    /// The worker is a Java program. The Java runtime it needs is shipped with it, cut
    /// down to the modules CDK uses, so nothing has to be installed on the machine and
    /// no other Java on the machine can change how the add-in behaves.
    /// </remarks>
    public static class CdkWorker
    {
        /// <summary>The folder the worker's runtime is laid down in.</summary>
        public const string FolderName = "CDK-Worker";

        /// <summary>The file that proves a folder holds the worker.</summary>
        public const string JarName = "cdk-worker.jar";

        public const string MainClass = "chemexcel.worker.Main";

        /// <summary>
        /// Where the worker is: beside the add-in once it is installed, or in the
        /// repository while it is being developed.
        /// </summary>
        /// <exception cref="WorkerException">The worker is not where it should be.</exception>
        public static string RuntimeFolder()
        {
            string runtime = WorkerLaunch.FindRuntime(FolderName, JarName);
            if (runtime == null)
            {
                throw new WorkerException(
                    "The CDK toolkit is not installed with this add-in. "
                    + $"Expected to find {JarName} in a {FolderName} folder beside it.");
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

            string java = Path.Combine(runtime, "jre", "bin", "java.exe");
            string classPath = Path.Combine(runtime, JarName) + ";" + Path.Combine(runtime, "lib", "*");

            var launch = new WorkerLaunch(
                "The CDK toolkit",
                java,
                // -Xss raises the stack: ring perception on a large molecule recurses deeply.
                $"-Xss4m -Xmx1g -Dfile.encoding=UTF-8 -cp \"{classPath}\" {MainClass}",
                runtime);

            // A JAVA_TOOL_OPTIONS set on the machine would print to the worker's output
            // and break the protocol, so the worker is given a clean setting.
            launch.Environment["JAVA_TOOL_OPTIONS"] = string.Empty;
            return launch;
        }
    }
}
