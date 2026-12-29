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

using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ChemExcel.AddIn
{
    /// <summary>
    /// What the person has chosen: how structures are drawn, in what format, and how long
    /// a calculation may take.
    /// </summary>
    /// <remarks>
    /// Each add-in keeps its own file under the user's application data, named after the
    /// product, so that CDK-Excel and RDKit-Excel can be installed together and still
    /// remember different preferences.
    /// </remarks>
    public sealed class ChemSettings
    {
        /// <summary>The image formats a structure can be drawn in.</summary>
        public static readonly string[] ImageTypes = { "SVG", "PNG" };

        /// <summary>The colour schemes a structure can be drawn with.</summary>
        public static readonly string[] ColoringStyles =
        {
            "Color on White",
            "Color on Transparent",
            "Black on White",
            "Black on Transparent",
            "White on Black",
            "Cob on Transparent",
            "Nob on Black",
        };

        public const string Transparent = "Transparent";

        private const string Separator = " on ";

        private readonly string path;

        private ChemSettings(string path)
        {
            this.path = path;
        }

        [JsonProperty("coloringStyle")]
        public string ColoringStyle { get; set; } = ColoringStyles[0];

        [JsonProperty("imageType")]
        public string ImageType { get; set; } = ImageTypes[0];

        /// <summary>
        /// The shortest edge, in pixels, of a drawn structure. A cell is usually small,
        /// and a picture made at the cell's own size is unreadable when enlarged.
        /// </summary>
        [JsonProperty("minimumEdgePixels")]
        public int MinimumEdgePixels { get; set; } = 300;

        /// <summary>What a worksheet function is allowed when nobody says otherwise.</summary>
        public const int DefaultCalculationSeconds = 10;

        /// <summary>The longest limit that can be set, a day.</summary>
        public const int MaximumCalculationSeconds = 86400;

        /// <summary>
        /// How many seconds a worksheet function may take before it is stopped, or 0 for as
        /// long as it needs. Excel cannot be used while a function runs, so without a limit
        /// one molecule that is far too large holds up the whole workbook.
        /// </summary>
        [JsonProperty("calculationTimeoutSeconds")]
        public int CalculationTimeoutSeconds { get; set; } = DefaultCalculationSeconds;

        /// <summary>The same as a length of time, infinite when there is no limit.</summary>
        [JsonIgnore]
        public TimeSpan CalculationLimit => CalculationTimeoutSeconds == 0
            ? System.Threading.Timeout.InfiniteTimeSpan
            : TimeSpan.FromSeconds(CalculationTimeoutSeconds);

        /// <summary>The atom colours: "Color", "Black", "White", "Cob" or "Nob".</summary>
        [JsonIgnore]
        public string Foreground => Part(ColoringStyle, 0);

        /// <summary>The background: "White", "Black" or "Transparent".</summary>
        [JsonIgnore]
        public string Background => Part(ColoringStyle, 1);

        [JsonIgnore]
        public bool BackgroundIsTransparent =>
            string.Equals(Background, Transparent, StringComparison.OrdinalIgnoreCase);

        /// <summary>The file extension of the chosen image format, such as ".svg".</summary>
        [JsonIgnore]
        public string ImageExtension => "." + ImageType.ToLowerInvariant();

        private static string Part(string style, int index)
        {
            string[] parts = (style ?? ColoringStyles[0]).Split(
                new[] { Separator }, StringSplitOptions.None);
            return index < parts.Length ? parts[index].Trim() : "White";
        }

        /// <summary>
        /// Reads the settings of a product, falling back to the defaults when the file
        /// is missing or cannot be read. Settings are a convenience; a bad file must
        /// never stop the add-in from loading.
        /// </summary>
        public static ChemSettings Load(string productName)
        {
            string path = PathFor(productName);
            var settings = new ChemSettings(path);
            try
            {
                if (File.Exists(path))
                {
                    JsonConvert.PopulateObject(File.ReadAllText(path), settings);
                }
            }
            catch (Exception e) when (e is IOException || e is JsonException
                                      || e is UnauthorizedAccessException)
            {
                Trace.WriteLine($"The settings of {productName} could not be read: {e.Message}");
            }

            settings.ColoringStyle = Canonicalize(settings.ColoringStyle, ColoringStyles);
            settings.ImageType = Canonicalize(settings.ImageType, ImageTypes);
            if (settings.MinimumEdgePixels < 16 || settings.MinimumEdgePixels > 4000)
            {
                settings.MinimumEdgePixels = 300;
            }
            if (settings.CalculationTimeoutSeconds < 0 || settings.CalculationTimeoutSeconds > MaximumCalculationSeconds)
            {
                settings.CalculationTimeoutSeconds = DefaultCalculationSeconds;
            }
            return settings;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Trace.WriteLine($"The settings could not be saved: {e.Message}");
            }
        }

        /// <summary>Puts the settings back as they were when the add-in was installed.</summary>
        public void Reset()
        {
            ColoringStyle = ColoringStyles[0];
            ImageType = ImageTypes[0];
            MinimumEdgePixels = 300;
            CalculationTimeoutSeconds = DefaultCalculationSeconds;
        }

        /// <summary>
        /// When a product's settings were last saved, so that the half of the application
        /// that did not change them can tell that they have changed.
        /// </summary>
        public static DateTime LastSaved(string productName)
        {
            // A file that is not there has a date too, long ago.
            return File.GetLastWriteTimeUtc(PathFor(productName));
        }

        private static string PathFor(string productName)
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                productName,
                "settings.json");
        }

        private static string Canonicalize(string value, IEnumerable<string> allowed)
        {
            string match = allowed.FirstOrDefault(
                candidate => string.Equals(candidate, value, StringComparison.OrdinalIgnoreCase));
            return match ?? allowed.First();
        }
    }
}
