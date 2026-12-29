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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

using Newtonsoft.Json.Linq;

namespace ChemExcel.Worker
{
    /// <summary>
    /// Remembers what each call answered, so that a recalculation costs nothing.
    /// </summary>
    /// <remarks>
    /// <para>Excel recalculates a whole column whenever anything it depends on changes,
    /// and a descriptor over a few thousand molecules is far too slow to repeat.</para>
    /// <para>What it may spend is measured in bytes, not in answers, because answers are
    /// not the same size as each other. A molecular weight and its key come to about 160
    /// bytes; a geometry optimisation, whose argument and whose answer are both MOL
    /// blocks, comes to eleven thousand. Half a million of the first is 80 MB and half a
    /// million of the second is 5.7 GB, so a limit counted in answers is not a limit on
    /// anything that matters.</para>
    /// <para>When the budget is reached, the answers used longest ago are dropped one at
    /// a time until it fits again. The ones a sheet is working with are the ones it used
    /// most recently, so those are the ones that stay.</para>
    /// </remarks>
    public sealed class ResultCache
    {
        /// <summary>What the cache may hold, in bytes, when nobody says otherwise.</summary>
        /// <remarks>
        /// Enough for about 800,000 plain descriptor answers, or about 11,000 geometry
        /// optimisations. Beside Excel itself and a worker or two, it is a size that
        /// nobody has to think about.
        /// </remarks>
        public const long DefaultBudget = 128L * 1024 * 1024;

        /// <summary>
        /// Roughly what one entry costs beyond its text: the dictionary slot, the list
        /// node, and the objects they point at. Not exact, and does not need to be --
        /// it is there so that a million tiny answers are not counted as free.
        /// </summary>
        private const long EntryOverhead = 96;

        private readonly Dictionary<string, LinkedListNode<Entry>> index =
            new Dictionary<string, LinkedListNode<Entry>>(StringComparer.Ordinal);

        /// <summary>Most recently used at the front, longest ago at the back.</summary>
        private readonly LinkedList<Entry> order = new LinkedList<Entry>();

        private readonly object gate = new object();
        private readonly long budget;

        private long bytes;
        private long dropped;

        public ResultCache(long budget = DefaultBudget)
        {
            if (budget <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(budget),
                    "The cache has to be allowed something.");
            }
            this.budget = budget;
        }

        /// <summary>How many answers are remembered.</summary>
        public int Count
        {
            get
            {
                lock (gate)
                {
                    return index.Count;
                }
            }
        }

        /// <summary>About how much they take up.</summary>
        public long Bytes
        {
            get
            {
                lock (gate)
                {
                    return bytes;
                }
            }
        }

        /// <summary>What the cache is allowed.</summary>
        public long Budget => budget;

        /// <summary>How many answers have been dropped to stay within the budget.</summary>
        public long Dropped
        {
            get
            {
                lock (gate)
                {
                    return dropped;
                }
            }
        }

        /// <summary>Forgets everything, so the next call asks the worker again.</summary>
        public void Clear()
        {
            lock (gate)
            {
                index.Clear();
                order.Clear();
                bytes = 0;
                dropped = 0;
            }
        }

        /// <summary>Forgets the answers that <paramref name="unwanted"/> picks out.</summary>
        public void Forget(Predicate<object> unwanted)
        {
            lock (gate)
            {
                LinkedListNode<Entry> node = order.First;
                while (node != null)
                {
                    LinkedListNode<Entry> next = node.Next;
                    if (unwanted(node.Value.Value))
                    {
                        bytes -= node.Value.Bytes;
                        index.Remove(node.Value.Key);
                        order.Remove(node);
                    }
                    node = next;
                }
            }
        }

        /// <summary>
        /// The remembered answer, or what <paramref name="compute"/> returns.
        /// A refusal is remembered too: the same input will be refused again.
        /// </summary>
        public object Get(string function, object[] arguments, Func<object> compute)
        {
            string key = Key(function, arguments);

            object cached = null;
            bool remembered = false;
            lock (gate)
            {
                if (index.TryGetValue(key, out LinkedListNode<Entry> node))
                {
                    // Using it makes it recent, which is what keeps it here.
                    order.Remove(node);
                    order.AddFirst(node);
                    cached = node.Value.Value;
                    remembered = true;
                }
            }
            if (remembered)
            {
                // Asked separately from the value, because null is an answer: it is how
                // a function says it has none for this input, and the cell shows #N/A.
                // Treating it as a miss would mean every such cell asks again, forever.
                return Unwrap(cached);
            }

            // Worked out with the lock released. The worker takes a round trip at best
            // and seconds at worst, and no other sheet cell should wait behind it. Two
            // threads may therefore work out the same answer at once; that costs a
            // calculation, where holding the lock would cost the whole recalculation.
            object value;
            try
            {
                value = compute();
            }
            catch (WorkerException e)
            {
                Store(key, new Refusal(e.Message));
                throw;
            }

            Store(key, value);
            return value;
        }

        private void Store(string key, object value)
        {
            long cost = EntryOverhead + key.Length * 2L + SizeOf(value);

            // One answer larger than the whole budget would push out everything else
            // and then itself. Better not to remember it at all.
            if (cost > budget)
            {
                return;
            }

            lock (gate)
            {
                if (index.TryGetValue(key, out LinkedListNode<Entry> existing))
                {
                    bytes -= existing.Value.Bytes;
                    order.Remove(existing);
                    index.Remove(key);
                }

                var node = order.AddFirst(new Entry(key, value, cost));
                index[key] = node;
                bytes += cost;

                while (bytes > budget && order.Count > 1)
                {
                    LinkedListNode<Entry> oldest = order.Last;
                    order.RemoveLast();
                    index.Remove(oldest.Value.Key);
                    bytes -= oldest.Value.Bytes;
                    dropped++;
                }
            }
        }

        /// <summary>
        /// About how much a remembered value takes up.
        /// </summary>
        /// <remarks>
        /// An estimate, deliberately. Measuring exactly would mean walking .NET's own
        /// bookkeeping, and the thing being guarded against is a cache that quietly
        /// grows to gigabytes -- which an estimate catches just as well as a measurement.
        /// A string in .NET is two bytes a character plus its object header.
        /// </remarks>
        private static long SizeOf(object value)
        {
            switch (value)
            {
                case null:
                    return 0;
                case string text:
                    return 26 + text.Length * 2L;
                case Refusal refusal:
                    return 50 + refusal.Message.Length * 2L;
                case JValue leaf:
                    return leaf.Value is string s ? 58 + s.Length * 2L : 48;
                case JContainer container:
                    long total = 48;
                    foreach (JToken child in container.Children())
                    {
                        total += SizeOf(child);
                    }
                    return total;
                default:
                    // A boxed number or flag.
                    return 24;
            }
        }

        private static object Unwrap(object cached)
        {
            if (cached is Refusal refusal)
            {
                throw new WorkerException(refusal.Message);
            }
            return cached;
        }

        private static string Key(string function, object[] arguments)
        {
            if (arguments == null || arguments.Length == 0)
            {
                return function;
            }

            var key = new StringBuilder(function);
            foreach (object argument in arguments)
            {
                // A separator that cannot appear in a SMILES, an InChI or a MOL block.
                key.Append('\u0001');
                switch (argument)
                {
                    case null:
                        break;
                    case double number:
                        key.Append(number.ToString("R", CultureInfo.InvariantCulture));
                        break;
                    case bool flag:
                        key.Append(flag ? '1' : '0');
                        break;
                    default:
                        key.Append(argument.ToString());
                        break;
                }
            }
            return key.ToString();
        }

        /// <summary>One remembered answer, and what it is reckoned to cost.</summary>
        private sealed class Entry
        {
            public Entry(string key, object value, long bytes)
            {
                Key = key;
                Value = value;
                Bytes = bytes;
            }

            public string Key { get; }

            public object Value { get; }

            public long Bytes { get; }
        }

        /// <summary>A refusal worth remembering, so bad input is not retried in a loop.</summary>
        private sealed class Refusal
        {
            public Refusal(string message)
            {
                Message = message;
            }

            public string Message { get; }
        }
    }
}
