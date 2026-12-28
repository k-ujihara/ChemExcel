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

using ExcelDna.Integration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;

namespace ChemExcel.ExcelDna
{
    /// <summary>
    /// Turning a cell of JSON into a range of cells.
    /// </summary>
    /// <remarks>
    /// <para>A function with several answers puts them in one cell as a JSON
    /// array, which is exact but is text: nothing downstream can average it or
    /// chart it without being taken apart first. Excel 365 can spread an array
    /// over the cells beside it, and this is what hands it one.</para>
    /// <para>A list of lists becomes a table, one inner list to a row. Rows of
    /// different lengths are squared off with blanks, because a range has to be
    /// a rectangle and a short row has to end somewhere.</para>
    /// </remarks>
    public static class Spill
    {
        /// <summary>
        /// The value as a rectangle of cells for Excel to spread out.
        /// </summary>
        /// <param name="value">
        /// The text to read, usually another function's answer.
        /// </param>
        /// <param name="down">
        /// Whether a plain list should run down the sheet instead of across it.
        /// A list of lists ignores this: its rows are its rows.
        /// </param>
        public static object Expand(object value, object down)
        {
            return Expand(value, Wanted(down));
        }

        /// <summary>
        /// Whether an optional flag was given as yes.
        /// </summary>
        /// <remarks>
        /// Excel hands over TRUE as a boolean, but a cell holding 1, or the word
        /// typed as text, means the same thing to the person who typed it.
        /// </remarks>
        private static bool Wanted(object flag)
        {
            switch (flag)
            {
                case bool yes:
                    return yes;
                case double number:
                    return number != 0;
                case string text:
                    return text.Trim().Equals("TRUE", StringComparison.OrdinalIgnoreCase)
                        || text.Trim() == "1";
                default:
                    return false;
            }
        }

        private static object Expand(object value, bool down)
        {
            JToken parsed;
            try
            {
                parsed = Parse(value);
            }
            catch (JsonException)
            {
                return ExcelError.ExcelErrorValue;
            }
            if (parsed == null)
            {
                return ExcelError.ExcelErrorNA;
            }
            if (!(parsed is JArray list))
            {
                // Not a list at all: one value is a range of one cell, which is
                // what was asked for and costs nothing to allow.
                return Cell(parsed);
            }
            return list.Count == 0
                ? (object)ExcelError.ExcelErrorNA
                : (AnyRows(list) ? Table(list) : Line(list, down));
        }

        private static JToken Parse(object value)
        {
            switch (value)
            {
                case null:
                case ExcelMissing _:
                case ExcelEmpty _:
                    return null;
                case ExcelError _:
                    // An error on the way in stays an error on the way out,
                    // rather than becoming the text "#VALUE!" in a cell.
                    return null;
                case double number:
                    return new JValue(number);
                case bool flag:
                    return new JValue(flag);
                case string text:
                    string trimmed = text.Trim();
                    if (trimmed.Length == 0)
                    {
                        return null;
                    }
                    if (trimmed[0] != '[')
                    {
                        // Plain text is itself, not malformed JSON: a bare word
                        // would otherwise be an error for no good reason.
                        return new JValue(text);
                    }
                    return JToken.Parse(trimmed);
                default:
                    return new JValue(value.ToString());
            }
        }

        private static bool AnyRows(JArray list)
        {
            foreach (JToken item in list)
            {
                if (item is JArray)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>One list, across the sheet or down it.</summary>
        private static object Line(JArray list, bool down)
        {
            object[,] cells = down
                ? new object[list.Count, 1]
                : new object[1, list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                if (down)
                {
                    cells[i, 0] = Cell(list[i]);
                }
                else
                {
                    cells[0, i] = Cell(list[i]);
                }
            }
            return cells;
        }

        /// <summary>
        /// A list of lists, one to a row, squared off with blanks.
        /// </summary>
        /// <remarks>
        /// A value that is not a list sits on a row of its own, so that a list
        /// mixing the two does not lose it.
        /// </remarks>
        private static object Table(JArray list)
        {
            int width = 1;
            foreach (JToken row in list)
            {
                int length = row is JArray cells ? cells.Count : 1;
                if (length > width)
                {
                    width = length;
                }
            }
            object[,] table = new object[list.Count, width];
            for (int r = 0; r < list.Count; r++)
            {
                JArray row = list[r] as JArray;
                for (int c = 0; c < width; c++)
                {
                    if (row == null)
                    {
                        table[r, c] = c == 0 ? Cell(list[r]) : Blank;
                    }
                    else
                    {
                        table[r, c] = c < row.Count ? Cell(row[c]) : Blank;
                    }
                }
            }
            return table;
        }

        /// <summary>
        /// What goes in a cell that the shorter rows do not reach.
        /// </summary>
        /// <remarks>
        /// An empty string rather than ExcelEmpty, which a spilled range shows
        /// as a zero: a column of padding zeros reads as data and would be
        /// averaged along with the rest.
        /// </remarks>
        private const string Blank = "";

        /// <summary>One JSON value as one cell holds it.</summary>
        private static object Cell(JToken token)
        {
            switch (token.Type)
            {
                case JTokenType.Null:
                case JTokenType.Undefined:
                    // A value the toolkit could not work out. #N/A says that in
                    // a cell, and leaves the arithmetic beside it honest.
                    return ExcelError.ExcelErrorNA;
                case JTokenType.Integer:
                case JTokenType.Float:
                    double number = (double)token;
                    return double.IsNaN(number) ? (object)ExcelError.ExcelErrorNA
                         : double.IsInfinity(number) ? (object)ExcelError.ExcelErrorNum
                         : number;
                case JTokenType.Boolean:
                    return (bool)token;
                case JTokenType.String:
                    return (string)token;
                case JTokenType.Array:
                case JTokenType.Object:
                    // Deeper than a table can hold. The text is better than
                    // nothing, and says plainly that something was left folded.
                    return token.ToString(Formatting.None);
                default:
                    return token.ToString();
            }
        }
    }
}
