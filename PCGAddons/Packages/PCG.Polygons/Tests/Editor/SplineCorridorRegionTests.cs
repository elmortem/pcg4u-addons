using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Polygons.City;
using PCG.Splines;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace PCG.Polygons.Tests
{
	public sealed class SplineCorridorRegionTests
	{
		private static async UniTask<RegionSet> Compute(Spline spline, bool useWidthChannel, RoadJoinType join = RoadJoinType.Round, RoadCapType cap = RoadCapType.Round)
		{
			var graph = new PcgExecGraph();
			graph.Bind(new PcgGraphData(), "corridor");
			var node = (SplineCorridorRegionNode)graph.AddNode(typeof(SplineCorridorRegionNode), Vector2.zero);
			node.Splines.Add(spline);
			node.Width = 2;
			node.UseWidthChannel = useWidthChannel;
			node.MaxSegmentLength = 0.5f;
			node.Join = join;
			node.Cap = cap;
			var executor = (SplineCorridorRegionNodeExecutor)graph.GetExecutor(node);
			try
			{
				await executor.ComputeAsync(CancellationToken.None);
				return executor.Result.Value.Clone();
			}
			finally
			{
				executor.ReleaseOutputs();
			}
		}

		private static Spline Path(bool closed)
		{
			var spline = new Spline { Closed = closed };
			spline.Add(new BezierKnot(new float3(0, 3, 0)), TangentMode.AutoSmooth);
			spline.Add(new BezierKnot(new float3(6, 3, 14)), TangentMode.AutoSmooth);
			spline.Add(new BezierKnot(new float3(30, 3, 18)), TangentMode.AutoSmooth);
			spline.Add(new BezierKnot(new float3(36, 3, 0)), TangentMode.AutoSmooth);
			return spline;
		}

		private static IEnumerable<float2[]> Rings(RegionSet set)
		{
			foreach (var region in set.Regions)
			{
				yield return region.Outer;
				foreach (var hole in region.Holes)
				{
					yield return hole;
				}
			}
		}

		private static float Reach(RegionSet set, float2 origin, float2 direction)
		{
			float nearest = float.MaxValue;
			foreach (var ring in Rings(set))
			{
				for (int i = 0; i < ring.Length; i++)
				{
					var a = ring[i] - origin;
					var edge = ring[(i + 1) % ring.Length] - ring[i];
					float cross = direction.x * edge.y - direction.y * edge.x;
					if (math.abs(cross) < 1e-9f)
					{
						continue;
					}
					float distance = (a.x * edge.y - a.y * edge.x) / cross;
					float along = (a.x * direction.y - a.y * direction.x) / cross;
					if (distance > 0 && along >= 0 && along <= 1)
					{
						nearest = math.min(nearest, distance);
					}
				}
			}
			return nearest;
		}

		private static void CheckHalfWidth(RegionSet set, Spline spline, float width, float start, float end)
		{
			for (float t = start; t <= end; t += 0.04f)
			{
				float half = (width > 0 ? width : SplineWidthUtility.Evaluate(spline, t, -1)) * 0.5f;
				var origin = spline.EvaluatePosition(t).xz;
				var tangent = math.normalize(spline.EvaluateTangent(t).xz);
				var side = new float2(-tangent.y, tangent.x);
				Assert.AreEqual(half, Reach(set, origin, side), 0.05f, $"left at {t}");
				Assert.AreEqual(half, Reach(set, origin, -side), 0.05f, $"right at {t}");
			}
		}

		[UnityTest]
		public IEnumerator OpenBoundaryKeepsHalfOfTheWidthChannel([Values] RoadJoinType join, [Values] RoadCapType cap)
		{
			return UniTask.ToCoroutine(async () =>
			{
				var spline = Path(false);
				SplineWidthUtility.SetSamples(spline, new[] { 0f, 0.5f, 1f }, new[] { 3f, 7f, 3f });
				var set = await Compute(spline, true, join, cap);
				Assert.AreEqual(1, set.Count);
				Assert.AreEqual(3f, set.PlaneY);
				CheckHalfWidth(set, spline, 0, 0.04f, 0.97f);
			});
		}

		[UnityTest]
		public IEnumerator ClosedBoundaryKeepsHalfOfTheWidthChannel()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var spline = Path(true);
				SplineWidthUtility.SetSamples(spline, new[] { 0f, 0.5f, 1f }, new[] { 2f, 5f, 2f });
				var set = await Compute(spline, true);
				Assert.AreEqual(1, set.Count);
				Assert.AreEqual(1, set.Regions[0].Holes.Count);
				CheckHalfWidth(set, spline, 0, 0, 0.99f);
			});
		}

		[UnityTest]
		public IEnumerator WidthIsUsedWithoutTheFlagOrTheChannel([Values] bool useWidthChannel)
		{
			return UniTask.ToCoroutine(async () =>
			{
				var spline = Path(false);
				if (!useWidthChannel)
				{
					SplineWidthUtility.SetConstant(spline, 7);
				}
				CheckHalfWidth(await Compute(spline, useWidthChannel), spline, 2, 0.04f, 0.97f);
			});
		}
	}
}
