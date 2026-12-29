using ChemExcel.Worker;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using System.Linq;

namespace ChemExcel.Tests
{
    /// <summary>
    /// A sheet recalculates the same formula over and over, so almost every call the
    /// worker is spared comes from here.
    /// </summary>
    [TestClass]
    public class ResultCacheTests
    {
        [TestMethod]
        public void AnAnswerIsWorkedOutOnceAndThenRemembered()
        {
            var cache = new ResultCache();
            int calls = 0;

            object first = cache.Get("CDK_XLogP", new object[] { "CCO" }, () => { calls++; return 1.0; });
            object second = cache.Get("CDK_XLogP", new object[] { "CCO" }, () => { calls++; return 1.0; });

            Assert.AreEqual(1.0, first);
            Assert.AreEqual(1.0, second);
            Assert.AreEqual(1, calls);
        }

        [TestMethod]
        public void OnlyTheUnwantedAnswersAreForgotten()
        {
            var cache = new ResultCache();
            cache.Get("Slow", null, () => "stopped");
            long one = cache.Bytes;
            cache.Get("Quick", null, () => 1.0);
            cache.Get("None", null, () => null);

            cache.Forget(answer => answer is string);

            Assert.AreEqual(2, cache.Count);
            Assert.AreEqual("again", cache.Get("Slow", null, () => "again"));
            Assert.AreEqual(1.0, cache.Get("Quick", null, () => 2.0));
            cache.Forget(answer => true);
            Assert.AreEqual(0L, cache.Bytes);
            Assert.IsTrue(one > 0);
        }

        [TestMethod]
        public void DifferentArgumentsAreDifferentAnswers()
        {
            var cache = new ResultCache();

            object ethanol = cache.Get("CDK_XLogP", new object[] { "CCO" }, () => 1.0);
            object benzene = cache.Get("CDK_XLogP", new object[] { "c1ccccc1" }, () => 2.0);

            Assert.AreEqual(1.0, ethanol);
            Assert.AreEqual(2.0, benzene);
        }

        [TestMethod]
        public void ArgumentsThatRunTogetherAreStillToldApart()
        {
            var cache = new ResultCache();

            object split = cache.Get("f", new object[] { "a", "b" }, () => "first");
            object joined = cache.Get("f", new object[] { "ab" }, () => "second");

            Assert.AreEqual("first", split);
            Assert.AreEqual("second", joined);
        }

        [TestMethod]
        public void ARefusalIsRememberedToo()
        {
            var cache = new ResultCache();
            int calls = 0;

            Func<object> refuse = () =>
            {
                calls++;
                throw new WorkerException("not a molecule");
            };

            Assert.Throws<WorkerException>(() => cache.Get("f", new object[] { "zz" }, refuse));
            Assert.Throws<WorkerException>(() => cache.Get("f", new object[] { "zz" }, refuse));

            // The toolkit is asked once; a column of bad input does not become a column
            // of worker calls.
            Assert.AreEqual(1, calls);
        }

        [TestMethod]
        public void TheLimitIsOnSizeRatherThanOnHowManyAnswers()
        {
            // The point of the whole thing: half a million molecular weights is
            // 80 MB and half a million optimised geometries is 5.7 GB, so a
            // limit counted in answers does not limit anything that matters.
            var small = new ResultCache(100 * 1024);
            for (int i = 0; i < 2000; i++)
            {
                int n = i;
                small.Get("f", new object[] { (double)n }, () => (double)n);
            }
            Assert.IsTrue(small.Bytes <= 100 * 1024,
                $"the cache went over its budget: {small.Bytes} bytes.");

            var big = new ResultCache(100 * 1024);
            string molBlock = new string('x', 5000);
            for (int i = 0; i < 2000; i++)
            {
                int n = i;
                big.Get("f", new object[] { molBlock + n }, () => molBlock);
            }
            Assert.IsTrue(big.Bytes <= 100 * 1024,
                $"the cache went over its budget: {big.Bytes} bytes.");

            // Same budget, same number of calls, and far fewer of the big ones
            // are kept. That is the behaviour the old entry count could not give.
            Assert.IsTrue(big.Count < small.Count / 10,
                $"{big.Count} big answers against {small.Count} small ones.");
        }

        [TestMethod]
        public void WhatWasUsedLongestAgoIsWhatIsDropped()
        {
            const long Budget = 4096;

            // How many of these fit, found rather than calculated, so the test
            // does not have to know what an entry costs.
            var probe = new ResultCache(Budget);
            int fits = 0;
            while (probe.Dropped == 0)
            {
                int n = fits++;
                probe.Get("f", new object[] { (double)n }, () => (double)n);
            }
            fits = probe.Count;
            Assert.IsTrue(fits >= 3, $"only {fits} entries fit; too few to tell apart.");

            var cache = new ResultCache(Budget);
            var workedOut = new List<int>();
            Func<int, object> remember = n =>
            {
                workedOut.Add(n);
                return (double)n;
            };
            for (int i = 0; i < fits; i++)
            {
                int n = i;
                cache.Get("f", new object[] { (double)n }, () => remember(n));
            }
            Assert.AreEqual(0, cache.Dropped, "the cache was full before the test began.");

            // Entry 0 went in first. Use it, and it is the newest thing here.
            cache.Get("f", new object[] { 0.0 }, () => remember(0));

            // One more than fits, so exactly one has to go.
            cache.Get("f", new object[] { 999.0 }, () => remember(999));
            Assert.AreEqual(1, cache.Dropped);

            workedOut.Clear();
            cache.Get("f", new object[] { 0.0 }, () => remember(0));
            cache.Get("f", new object[] { 1.0 }, () => remember(1));
            CollectionAssert.AreEqual(new[] { 1 }, workedOut,
                "the one dropped should be entry 1, the oldest left unused.");
        }

        [TestMethod]
        public void AnAnswerTooBigForTheBudgetIsNotKept()
        {
            // Keeping it would evict everything else and then itself.
            var cache = new ResultCache(4096);
            cache.Get("small", new object[] { 1.0 }, () => 1.0);
            int kept = cache.Count;

            string huge = new string('x', 100000);
            Assert.AreEqual(huge, cache.Get("huge", new object[0], () => huge));
            Assert.AreEqual(kept, cache.Count, "the oversized answer was kept.");
            Assert.IsTrue(cache.Bytes <= 4096);

            // It still answers, it is just worked out again each time.
            int worked = 0;
            cache.Get("huge", new object[0], () => { worked++; return huge; });
            cache.Get("huge", new object[0], () => { worked++; return huge; });
            Assert.AreEqual(2, worked);
        }

        [TestMethod]
        public void HavingNoAnswerIsItselfRemembered()
        {
            // null is how a function says it has none for this input, and the
            // cell shows #N/A. If that counted as a miss, every such cell would
            // ask the worker again on every recalculation.
            var cache = new ResultCache();
            int worked = 0;
            Func<object> nothing = () => { worked++; return null; };

            Assert.IsNull(cache.Get("f", new object[] { "CCO" }, nothing));
            Assert.IsNull(cache.Get("f", new object[] { "CCO" }, nothing));
            Assert.IsNull(cache.Get("f", new object[] { "CCO" }, nothing));
            Assert.AreEqual(1, worked, "a remembered 'no answer' was worked out again.");
        }

        [TestMethod]
        public void AListOfValuesIsCountedByWhatItHolds()
        {
            // A descriptor with 114 values costs more than one with a single
            // value, and the budget has to notice.
            var one = new ResultCache();
            one.Get("f", new object[] { "CCO" }, () => JToken.Parse("[1.0]"));

            var many = new ResultCache();
            many.Get("f", new object[] { "CCO" },
                () => JToken.Parse("[" + string.Join(",", Enumerable.Repeat("1.0", 114)) + "]"));

            Assert.IsTrue(many.Bytes > one.Bytes * 10,
                $"a list of 114 was counted as {many.Bytes} against {one.Bytes} for one.");
        }

        [TestMethod]
        public void ClearingForgetsEverything()
        {
            var cache = new ResultCache();
            int calls = 0;

            cache.Get("f", new object[] { "x" }, () => { calls++; return 1.0; });
            cache.Clear();
            cache.Get("f", new object[] { "x" }, () => { calls++; return 1.0; });

            Assert.AreEqual(2, calls);
        }
    }
}
