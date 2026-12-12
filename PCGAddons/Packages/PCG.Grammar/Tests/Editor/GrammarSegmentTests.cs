using NUnit.Framework;
using PCG.Points;
using Unity.Mathematics;

namespace PCG.Grammar.Tests
{
	public class GrammarSegmentTests
	{
		[TestCase(false, 11f)]
		[TestCase(true, 13f)]
		public void AppliesBoundsAndPreservesSourceAttributes(bool flip, float first)
		{
			var source = new PcgPointCloud();
			source.Add(new PointData { Position = new float3(10, 0, 0), Normal = math.up(), Scale = 2, Density = 0.4f });
			source.Attributes.Set(PcgPointAttributes.BoundsExtents, 0, new float3(1));
			source.Attributes.Set(PcgPointAttributes.BoundsCenter, 0, new float3(1, 0, 0));
			source.Attributes.Set("parcel", 0, 37);
			var program = new GrammarProgram("A2", new[] { new GrammarPart("A", 1, true, new float3(0.5f)) });
			var segment = new GrammarSegment(source, 0, GrammarAxis.X, 0, flip, 5, "parcel");
			Assert.AreEqual(4f, segment.Length);
			var result = program.Fit(segment.Length, segment.Seed, new GrammarLayoutSettings());
			var output = new PcgPointCloud();
			segment.WriteTo(output, source, 0, program, result, GrammarAxis.X, default);
			Assert.AreEqual(first, output[0].Position.x, 0.0001f);
			Assert.AreEqual(0.4f, output[0].Density);
			Assert.AreEqual(37, output.Attributes.Get<int>("parcel", 1));
			Assert.AreEqual(1f, PcgBoundsOps.Read(output, 0).Extents.x * output.GetScale3(0).x);
			Assert.IsTrue(output.Attributes.Get<bool>("isFirst", 0));
			Assert.IsTrue(output.Attributes.Get<bool>("isFinal", 1));
			Assert.IsTrue(output.IsValid());
			Assert.AreEqual(1, source.Count);
			Assert.IsFalse(source.Attributes.HasColumn("stretch"));
		}

		[Test]
		public void StableKeySurvivesMovesAndRowInsertion()
		{
			var source = new PcgPointCloud();
			source.Add(new PointData { Position = new float3(10, 0, 0), Normal = math.up(), Scale = 1 });
			source.Add(new PointData { Position = new float3(25, 10, 20), Normal = math.up(), Scale = 1 });
			source.Attributes.Set("parcel", 0, 37);
			source.Attributes.Set("parcel", 1, 37);
			var first = new GrammarSegment(source, 0, GrammarAxis.X, 10, false, 1, "parcel");
			var second = new GrammarSegment(source, 1, GrammarAxis.X, 10, false, 1, "parcel");
			Assert.AreEqual(10, first.Length);
			Assert.AreEqual(first.Seed, second.Seed);
		}

		[Test]
		public void CompensatesAnOffsetPrefabPivot()
		{
			var source = new PcgPointCloud();
			source.Add(new PointData { Normal = math.up(), Scale = 1 });
			var part = new GrammarPart("A", 1, true, new float3(0.5f), new float3(0.5f, 0, 0));
			var program = new GrammarProgram("A", new[] { part });
			var segment = new GrammarSegment(source, 0, GrammarAxis.X, 6f, false, 1, null);
			var output = new PcgPointCloud();
			segment.WriteTo(output, source, 0, program, program.Fit(6f, 1, new GrammarLayoutSettings()), GrammarAxis.X, default);
			Assert.AreEqual(-3f, output[0].Position.x, 0.0001f);
			Assert.AreEqual(6f, output.GetScale3(0).x);
		}
	}
}
