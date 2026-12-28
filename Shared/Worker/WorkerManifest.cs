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

using Newtonsoft.Json;
using System.Collections.Generic;
using System.IO;

namespace ChemExcel.Worker
{
    /// <summary>
    /// The list of worksheet functions a worker serves.
    /// </summary>
    /// <remarks>
    /// The worker is the only place a function is defined, and the build dumps this
    /// manifest from it. The add-in registers what the manifest says, so the worksheet
    /// and the worker can never offer different things, and a function added to the
    /// worker needs no matching change here.
    /// </remarks>
    public sealed class WorkerManifest
    {
        [JsonProperty("version")]
        public int Version { get; set; }

        /// <summary>The toolkit behind the functions, such as "CDK".</summary>
        [JsonProperty("toolkit")]
        public string Toolkit { get; set; }

        /// <summary>The toolkit's own version, as it reports it.</summary>
        [JsonProperty("toolkitVersion")]
        public string ToolkitVersion { get; set; }

        [JsonProperty("functions")]
        public List<WorkerFunction> Functions { get; set; } = new List<WorkerFunction>();

        public static WorkerManifest Read(string path)
        {
            return Parse(File.ReadAllText(path));
        }

        public static WorkerManifest Parse(string json)
        {
            return JsonConvert.DeserializeObject<WorkerManifest>(json) ?? new WorkerManifest();
        }
    }

    /// <summary>One worksheet function, as Excel should show it.</summary>
    public sealed class WorkerFunction
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("parameters")]
        public List<WorkerParameter> Parameters { get; set; } = new List<WorkerParameter>();
    }

    /// <summary>One argument of a function, as Excel's formula tooltip shows it.</summary>
    public sealed class WorkerParameter
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("optional")]
        public bool Optional { get; set; }
    }
}
