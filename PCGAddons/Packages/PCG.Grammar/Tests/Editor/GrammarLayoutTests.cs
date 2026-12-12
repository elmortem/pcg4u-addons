using NUnit.Framework;
using System.Collections.Generic;
using System.Threading;

namespace PCG.Grammar.Tests
{
	public class GrammarLayoutTests
	{
		private static GrammarLayout Fit(string grammar, float length, params GrammarPart[] parts)
		{
			return new GrammarProgram(grammar, parts).Fit(length, 7, new GrammarLayoutSettings());
		}

		[Test]
		public void FixedModulesLeaveRemainder()
		{
			var layout = Fit("A*", 5f, new GrammarPart("A", 2f));
			Assert.AreEqual(2, layout.Placements.Count);
			Assert.AreEqual(1f, layout.Remaining);
			Assert.AreEqual(3f, layout.Placements[1].Center);
			Assert.IsTrue(layout.Incomplete);
		}

		[TestCase(GrammarAlignment.Start, 1f)]
		[TestCase(GrammarAlignment.Center, 1.5f)]
		[TestCase(GrammarAlignment.End, 2f)]
		public void AlignsFixedSequence(GrammarAlignment alignment, float expected)
		{
			var program = new GrammarProgram("A", new[] { new GrammarPart("A", 2f) });
			var layout = program.Fit(3f, 7, new GrammarLayoutSettings { Alignment = alignment });
			Assert.AreEqual(expected, layout.Placements[0].Center);
		}

		[TestCase(GrammarRemainder.Proportional, 2f, 6f)]
		[TestCase(GrammarRemainder.Equal, 3f, 5f)]
		[TestCase(GrammarRemainder.FirstOnly, 5f, 3f)]
		[TestCase(GrammarRemainder.LastOnly, 1f, 7f)]
		public void DistributesRemainder(GrammarRemainder mode, float first, float last)
		{
			var program = new GrammarProgram("A,B", new[] { new GrammarPart("A", 1f, true), new GrammarPart("B", 3f, true) });
			var layout = program.Fit(8f, 1, new GrammarLayoutSettings { Remainder = mode });
			Assert.AreEqual(first, layout.Placements[0].Length);
			Assert.AreEqual(last, layout.Placements[1].Length);
			Assert.IsFalse(layout.Incomplete);
		}

		[Test]
		public void ReservesMandatoryTailAndRepeatedGroups()
		{
			var layout = Fit("[<A,B>,P]3", 7f, new GrammarPart("A", 2), new GrammarPart("B", 1), new GrammarPart("P", 1));
			CollectionAssert.AreEqual(new[] { 0, 2, 1, 2, 1, 2 }, layout.Placements.ConvertAll(p => p.Symbol));
			Assert.IsFalse(layout.Incomplete);
		}

		[Test]
		public void RepeatLeavesSpaceForSuffix()
		{
			var layout = Fit("A*,B", 6f, new GrammarPart("A", 2), new GrammarPart("B", 2));
			CollectionAssert.AreEqual(new[] { 0, 0, 1 }, layout.Placements.ConvertAll(p => p.Symbol));
		}

		[TestCase(7f, 1f)]
		[TestCase(8f, 1.25f)]
		public void RepeatedPatternStretchesOnlyScalableParts(float length, float stretch)
		{
			var layout = Fit("P,[A,P]*", length, new GrammarPart("A", 2, true), new GrammarPart("P", 1));
			Assert.AreEqual(5, layout.Placements.Count);
			Assert.AreEqual(stretch, layout.Placements[1].Stretch);
			Assert.AreEqual(stretch, layout.Placements[3].Stretch);
			Assert.AreEqual(length - 0.5f, layout.Placements[4].Center);
			Assert.IsFalse(layout.Incomplete);
		}

		[Test]
		public void DoesNotCompressMandatoryParts()
		{
			var layout = Fit("A+", 1f, new GrammarPart("A", 2, true));
			Assert.IsEmpty(layout.Placements);
			Assert.IsTrue(layout.Incomplete);
			Assert.AreEqual(1, layout.Remaining);
		}

		[Test]
		public void NeverSelectsAnOversizedChoice()
		{
			var layout = Fit("{A:1000,B}*", 5f, new GrammarPart("A", 10), new GrammarPart("B", 1));
			Assert.AreEqual(5, layout.Placements.Count);
			Assert.IsTrue(layout.Placements.TrueForAll(placement => placement.Symbol == 1));
		}

		[Test]
		public void RandomChoiceIsRepeatableAndDependsOnSeed()
		{
			var program = new GrammarProgram("{A:1,B:1}*", new[] { new GrammarPart("A", 1), new GrammarPart("B", 1) });
			var settings = new GrammarLayoutSettings();
			List<int> Sequence(int seed) => program.Fit(100, seed, settings).Placements.ConvertAll(placement => placement.Symbol);
			CollectionAssert.AreEqual(Sequence(42), Sequence(42));
			CollectionAssert.AreNotEqual(Sequence(42), Sequence(100));
		}

		[Test]
		public void StretchLimitReportsWithoutClipping()
		{
			var program = new GrammarProgram("A", new[] { new GrammarPart("A", 1, true) });
			var result = program.Fit(3f, 1, new GrammarLayoutSettings { MaxStretch = 2 });
			Assert.IsTrue(result.Overstretched);
			Assert.AreEqual(3, result.Placements[0].Stretch);
		}

		[Test]
		public void ModuleLimitDoesNotPublishPartialSegments()
		{
			var program = new GrammarProgram("A*", new[] { new GrammarPart("A", 1) });
			var result = program.Fit(20f, 1, new GrammarLayoutSettings { MaxModules = 10 });
			StringAssert.Contains("limit", result.Error);
			Assert.IsEmpty(result.Placements);
		}

		[Test]
		public void CancelBeforeSolve()
		{
			var program = new GrammarProgram("A*", new[] { new GrammarPart("A", 1) });
			Assert.Throws<System.OperationCanceledException>(() => program.Fit(10f, 1,
				new GrammarLayoutSettings(), new CancellationToken(true)));
		}

		[Test]
		public void RejectsInvalidDefinitions()
		{
			var program = new GrammarProgram("A,B", new[] { new GrammarPart("A", -1), new GrammarPart("A", 1) });
			Assert.IsFalse(program.Success);
			Assert.AreEqual(3, program.Errors.Count);
		}
	}
}
