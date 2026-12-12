using System;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace PCG.Terrain.Tests
{
	public class PcgTerrainCompositionTests
	{
		private static readonly RectInt Single = new(0, 0, 1, 1);
		private static readonly PcgTerrainOrder First = new(0, 1, "A");
		private static readonly PcgTerrainOrder Second = new(0, 1, "B");

		[TestCase(PcgTerrainHeightMode.Alpha, 2f, 8f)]
		[TestCase(PcgTerrainHeightMode.Add, -4f, 9f)]
		[TestCase(PcgTerrainHeightMode.Min, 2f, 8f)]
		[TestCase(PcgTerrainHeightMode.Min, 12f, 10f)]
		[TestCase(PcgTerrainHeightMode.Max, 18f, 12f)]
		[TestCase(PcgTerrainHeightMode.Max, 2f, 10f)]
		public void OpacityAndMaskScaleTheHeightOperation(PcgTerrainHeightMode mode, float target, float expected)
		{
			var layer = PcgTerrainLayerPayload.Height(First, Single, new[] { target }, new[] { 0.5f }, mode, 0.5f);
			var surface = PcgTerrainComposition.Empty.WriteLayer(layer);
			Assert.AreEqual(expected, surface.ReadComposite(Single, new[] { 10f })[0]);
		}

		[Test]
		public void SortIsIndependentOfInsertionAndVersionStopsAtReader()
		{
			var add = PcgTerrainLayerPayload.Height(First, Single, new[] { 2f }, new[] { 1f }, PcgTerrainHeightMode.Add);
			var replace = PcgTerrainLayerPayload.Height(Second, Single, new[] { 4f }, new[] { 1f });
			var later = PcgTerrainLayerPayload.Height(new PcgTerrainOrder(1, -5, "C"), Single,
				new[] { -10f }, new[] { 1f }, PcgTerrainHeightMode.Add);
			var unsorted = PcgTerrainComposition.Empty.WriteLayer(later).WriteLayer(replace).WriteLayer(add);
			var sorted = PcgTerrainComposition.Empty.WriteLayer(add).WriteLayer(replace).WriteLayer(later);
			Assert.AreEqual(sorted.GetVersionBelow(1), unsorted.GetVersionBelow(1));
			Assert.AreEqual(unsorted.GetVersionBelow(1, Second), PcgTerrainComposition.Empty.WriteLayer(add).GetVersionBelow(1));
			Assert.AreNotEqual(unsorted.GetVersionBelow(1), unsorted.GetVersionBelow(2));
			Assert.AreEqual(12f, unsorted.ReadComposite(Single, new[] { 10f }, Second)[0]);
			Assert.AreEqual(-6f, sorted.ReadComposite(Single, new[] { 10f })[0]);
		}

		[Test]
		public void ContentSnapshotIsImmutableAndWritesAreIdempotent()
		{
			var values = new[] { 5f };
			var mask = new[] { 1f };
			var initial = PcgTerrainComposition.Empty.WriteLayer(PcgTerrainLayerPayload.Height(First, Single, values, mask));
			var same = initial.WriteLayer(PcgTerrainLayerPayload.Height(First, Single, values, mask));
			Assert.AreSame(initial, same);
			values[0] = 8;
			mask[0] = 0.5f;
			var changed = initial.WriteLayer(PcgTerrainLayerPayload.Height(First, Single, values, mask));
			Assert.AreEqual(5, initial.ReadComposite(Single, new[] { 0f })[0]);
			Assert.AreEqual(4, changed.ReadComposite(Single, new[] { 0f })[0]);
			Assert.AreNotEqual(initial.GetVersionBelow(7), changed.GetVersionBelow(7));
			Assert.AreEqual(1, changed.Count);
			Assert.AreSame(changed, changed.RemoveLayer("not present"));
			Assert.AreEqual(0, changed.RemoveLayer("A").Count);
		}

		[Test]
		public void RectanglesClipAtNegativeOffsetsAndUseZMajorRows()
		{
			var bounds = new RectInt(-3, 2, 3, 2);
			var layer = PcgTerrainLayerPayload.Height(First, bounds, new[] { 1f, 2, 3, 4, 5, 6 }, new[] { 1f, 1, 1, 1, 1, 1 });
			var surface = PcgTerrainComposition.Empty.WriteLayer(layer);
			var baseline = new float[6];
			var result = surface.ReadComposite(new RectInt(-2, 3, 3, 2), baseline);
			CollectionAssert.AreEqual(new[] { 5f, 6, 0, 0, 0, 0 }, result);
			CollectionAssert.AreEqual(new float[6], baseline);
		}

		[TestCase(PcgTerrainSplatMode.Alpha, 0.625f)]
		[TestCase(PcgTerrainSplatMode.Add, 0.5f)]
		[TestCase(PcgTerrainSplatMode.Max, 0.4f)]
		public void SplatsTargetGuidsAndKeepWeightsNormalized(PcgTerrainSplatMode mode, float expected)
		{
			var layer = PcgTerrainLayerPayload.Splat(First, Single, "rock", new[] { 1f }, mode, 0.5f);
			var stack = PcgTerrainComposition.Empty.WriteLayer(layer);
			var weights = stack.ReadCompositeSplat(Single, new[] { "rock", "soil" }, new[] { 0.25f, 0.75f });
			var reordered = stack.ReadCompositeSplat(Single, new[] { "soil", "rock" }, new[] { 0.75f, 0.25f });
			Assert.AreEqual(expected, weights[0], 1e-6f);
			Assert.AreEqual(weights[0], reordered[1]);
			Assert.AreEqual(1f, weights[0] + weights[1], 1e-6f);
		}

		[Test]
		public void UnpaintedCellsStayBitExact()
		{
			var layer = PcgTerrainLayerPayload.Splat(First, new RectInt(-1, 1, 2, 1), "a", new[] { 0f, 1f });
			var stack = PcgTerrainComposition.Empty.WriteLayer(layer);
			var weights = stack.ReadCompositeSplat(new RectInt(-1, 1, 3, 1), new[] { "a", "b" },
				new[] { 0.1f, 0.8999f, 0f, 1f, 0f, 0f });
			CollectionAssert.AreEqual(new[] { 0.1f, 0.8999f, 1f, 0f, 0f, 0f }, weights);
		}

		[Test]
		public void CutAndFillAreOrderedAndClipped()
		{
			var rect = new RectInt(0, 0, 3, 1);
			var stack = PcgTerrainComposition.Empty
				.WriteLayer(PcgTerrainLayerPayload.Holes(Second, rect, new[] { 0f, 1, 0 }, PcgTerrainHoleMode.Fill))
				.WriteLayer(PcgTerrainLayerPayload.Holes(First, rect, new[] { 1f, 1, 0 }, PcgTerrainHoleMode.Cut));
			CollectionAssert.AreEqual(new byte[] { 0, 1, 1 }, stack.ReadCompositeHoles(rect, new byte[] { 1, 1, 1 }));
			CollectionAssert.AreEqual(new byte[] { 0, 0, 1 }, stack.ReadCompositeHoles(rect, new byte[] { 1, 1, 1 }, Second));
		}

		[Test]
		public void GridUsesOneSharedEdgeAndSeparateTexelCenters()
		{
			var heights = PcgTerrainGrid.Create(10, 2, 512, 256, 513, false);
			var paint = PcgTerrainGrid.Create(10, 2, 512, 256, 512, true);
			var offset = heights.Offset(522, 2);
			Assert.AreEqual(512, offset.x);
			Assert.AreEqual(522, heights.WorldX(offset.x));
			Assert.AreEqual(521.5, paint.WorldX(511));
			Assert.AreEqual(522.5, paint.WorldX(512));
			Assert.AreEqual(2.25, paint.WorldZ(0));
			Assert.AreEqual(-1, heights.Chunk(-1));
			Assert.AreEqual(-2, heights.Chunk(-257));
			Assert.AreEqual(65535, heights.LocalIndex(-1, -1));
			Assert.Throws<ArgumentException>(() => heights.Offset(10.25, 2));
		}

		[Test]
		public void AdjacentWindowsSeeTheSameHeightAndBandSplitsAreExact()
		{
			var area = new RectInt(1, 0, 2, 2);
			var stack = PcgTerrainComposition.Empty.WriteLayer(PcgTerrainLayerPayload.Height(
				First, area, new[] { 1f, 2, 3, 4 }, new[] { 1f, 1, 1, 1 }));
			var left = stack.ReadComposite(new RectInt(0, 0, 3, 2), new float[6]);
			var right = stack.ReadComposite(new RectInt(2, 0, 3, 2), new float[6]);
			Assert.AreEqual(left[2], right[0]);
			Assert.AreEqual(left[5], right[3]);
			var secondRow = stack.ReadComposite(new RectInt(0, 1, 3, 1), new float[3]);
			CollectionAssert.AreEqual(new[] { left[3], left[4], left[5] }, secondRow);
		}

		[TestCase(600f)]
		[TestCase(1000f)]
		[TestCase(2000f)]
		public void MeterConversionPreservesEachRepresentableLevel(float size)
		{
			for (int i = 0; i <= PcgTerrainMath.MaxLevel; i++)
			{
				float value = 37.5f + i / (float)PcgTerrainMath.MaxLevel * size;
				if (PcgTerrainMath.EncodeHeight(value, 37.5f, size) != i)
				{
					Assert.Fail($"Lost level {i}.");
				}
			}
			Assert.AreEqual(0, PcgTerrainMath.EncodeHeight(-100, 37.5f, size));
			Assert.AreEqual(PcgTerrainMath.MaxLevel, PcgTerrainMath.EncodeHeight(3000, 37.5f, size));
		}

		[Test]
		public void InvalidInputStopsBeforeOutput()
		{
			Assert.Throws<ArgumentException>(() => PcgTerrainLayerPayload.Height(First, Single, new[] { float.NaN }, new[] { 1f }));
			Assert.Throws<ArgumentException>(() => PcgTerrainLayerPayload.Holes(First, Single, new[] { -1f }, PcgTerrainHoleMode.Cut));
			Assert.Throws<ArgumentException>(() => PcgTerrainLayerPayload.Splat(First, Single, "a", Array.Empty<float>()));
			var layer = PcgTerrainLayerPayload.Splat(First, Single, "a", new[] { 1f });
			var stack = PcgTerrainComposition.Empty.WriteLayer(layer);
			Assert.Throws<ArgumentException>(() => stack.ReadCompositeSplat(Single, new[] { "b" }, new[] { 1f }));
			Assert.Throws<ArgumentException>(() => stack.ReadCompositeSplat(Single, new[] { "a", "a" }, new[] { 0f, 1f }));
			Assert.AreEqual(0, stack.ReadComposite(default, Array.Empty<float>()).Length);
		}

		[Test]
		public void WorkSupportsProgressAndCancellation()
		{
			var area = new RectInt(0, 0, 65, 65);
			var samples = new float[65 * 65];
			var stack = PcgTerrainComposition.Empty.WriteLayer(PcgTerrainLayerPayload.Height(First, area, samples, samples));
			int reports = 0;
			stack.ReadComposite(area, samples, work: new PcgTerrainWork(default, () => reports++));
			Assert.GreaterOrEqual(reports, 5);
			var work = new PcgTerrainWork(new CancellationToken(true));
			Assert.Throws<OperationCanceledException>(() => stack.ReadComposite(area, samples, work: work));
		}
	}
}
