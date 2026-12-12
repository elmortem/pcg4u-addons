using NUnit.Framework;
using PCG.Grammar.Editors;
using PCG.Splines;
using Unity.Mathematics;
using UnityEngine.Splines;

namespace PCG.Grammar.Tests
{
	public class GrammarSplineTests
	{
		private static PcgSplineSet Path(bool closed = false)
		{
			var set = new PcgSplineSet();
			set.Add(new Spline(new[]
			{
				new BezierKnot(float3.zero),
				new BezierKnot(new float3(4, 0, 0)),
				new BezierKnot(new float3(4, 0, 3))
			}, closed));
			set.Attributes.Set("parcel", 0, 42);
			return set;
		}

		[TestCase(false, 2, -1, -1)]
		[TestCase(true, 3, 2, 0)]
		public void PreservesAttributesAndAdjacency(bool closed, int count, int previous, int next)
		{
			var set = Path(closed);
			var points = GrammarSplineFrame.Segments(SplineSnapshot.Capture(set[0]), set.Attributes, 0, 0, 2, 1, default);
			Assert.AreEqual(count, points.Count);
			Assert.AreEqual(previous, points.Attributes.Get<int>("prevSegment", 0));
			Assert.AreEqual(next, points.Attributes.Get<int>("nextSegment", count - 1));
			Assert.AreEqual(90, points.Attributes.Get<float>("angleEnd", 0), 0.001f);
			Assert.AreEqual(42, points.Attributes.Get<int>("parcel", count - 1));
			Assert.AreEqual(2, points.Attributes.Get<float3>("boundsExtents", 0).x);
			Assert.AreEqual(2, points[0].Position.x);
			Assert.AreEqual(1, math.mul(points[1].Rotation, new float3(1f, 0f, 0f)).z, 0.001f);
		}

		[Test]
		public void RestartsAtCornersAndClosesTheLastSection()
		{
			var set = Path(true);
			var program = new GrammarProgram("A", new[] { new GrammarPart("A", 1, true) });
			var result = GrammarSplineSolver.Fit(SplineSnapshot.Capture(set[0]), set.Attributes, 0, 2,
				program, new GrammarLayoutSettings(), GrammarAxis.X, 7, 0.001f, 45f, default);
			Assert.IsFalse(result.Incomplete);
			Assert.AreEqual(3, result.Points.Count);
			Assert.AreEqual(5, result.Points.Attributes.Get<float>("moduleLength", 2), 0.001f);
			Assert.AreEqual(2, result.Points.Attributes.Get<int>("splineIndex", 0));
			Assert.IsTrue(result.Points.Attributes.Get<bool>("isFirst", 2));
		}

		[Test]
		public void FitsChordInsteadOfStretchingToArcLength()
		{
			var set = new PcgSplineSet();
			set.Add(new Spline(new[]
			{
				new BezierKnot(float3.zero, float3.zero, new float3(0f, 0f, 3f)),
				new BezierKnot(new float3(4, 0, 0), new float3(0f, 0f, 3f), float3.zero)
			}));
			var program = new GrammarProgram("A", new[] { new GrammarPart("A", 1, true) });
			var result = GrammarSplineSolver.Fit(SplineSnapshot.Capture(set[0]), set.Attributes, 0, 0,
				program, new GrammarLayoutSettings(), GrammarAxis.Z, 7, 0.001f, 45f, default);
			Assert.AreEqual(1, result.Points.Count);
			Assert.AreEqual(4, result.Points.Attributes.Get<float>("moduleLength", 0), 0.002f);
			Assert.AreEqual(2, result.Points[0].Position.x, 0.002f);
			Assert.AreEqual(0, result.Points[0].Position.z, 0.002f);
		}

		[Test]
		public void RejectsMandatoryModuleLongerThanTheCurve()
		{
			var set = Path();
			var program = new GrammarProgram("A", new[] { new GrammarPart("A", 100f, true) });
			var result = GrammarSplineSolver.Fit(SplineSnapshot.Capture(set[0]), set.Attributes, 0, 0,
				program, new GrammarLayoutSettings(), GrammarAxis.X, 7, 0.001f, 45f, default);
			Assert.IsTrue(result.Incomplete);
			Assert.AreEqual(0, result.Points.Count);
		}

		[Test]
		public void StackCopiesGeometryAndEmbeddedChannels()
		{
			var source = Path(true);
			var channel = source[0].GetOrCreateFloatData("pcg.width");
			channel.Add(0f, 4f);
			channel.PathIndexUnit = PathIndexUnit.Distance;
			channel.DefaultValue = 5;
			var program = new GrammarProgram("G,F*,R", new[]
			{
				new GrammarPart("G", 3), new GrammarPart("F", 2, true), new GrammarPart("R", 1)
			});
			var layout = program.Fit(9f, 7, new GrammarLayoutSettings());
			var output = new PcgSplineSet();
			for (int i = 0; i < layout.Placements.Count; i++)
			{
				DuplicateCrossSectionsNodeExecutor.AddSection(output, source, 0, 0, layout, i, math.up());
			}
			Assert.AreEqual(4, output.Count);
			Assert.AreEqual(2.5f, output.Attributes.Get<float>("floorHeight", 1));
			Assert.AreEqual(8, output[3][0].Position.y);
			Assert.AreEqual(0, source[0][0].Position.y);
			Assert.AreEqual(42, output.Attributes.Get<int>("parcel", 2));
			Assert.IsTrue(output[3].Closed);
			Assert.AreNotSame(source[0], output[0]);
			var copy = output[2].GetOrCreateFloatData("pcg.width");
			Assert.AreEqual(PathIndexUnit.Distance, copy.PathIndexUnit);
			Assert.AreEqual(5f, copy.DefaultValue);
			copy.Add(1f, 2f);
			Assert.AreEqual(1, channel.Count);
		}
	}
}
