using System;
using System.Linq;
using System.Threading;
using System.Collections;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.Grammar.Editors;
using PCG.GraphModel;
using PCG.Polygons;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Grammar.Tests
{
	public sealed class GrammarFootprintTests
	{
		[Test]
		public void OutlinePreservesConcavityAndTagsTheFrontAndFixedEdges()
		{
			var outline = GrammarSkeletonTests.Region(-3, -2, 3, -2, 3, 0, 0, 0, 0, 2, -3, 2).Outer;
			var program = new GrammarFootprint(outline, new float2(2, 2), new float2(2, 3), 0, 0, new[] { 1, 5 });
			var piece = program.Build(null, 0, null).Single();
			Assert.IsTrue(piece.GetEdge<bool>("frontage", 0));
			Assert.IsTrue(piece.GetEdge<bool>("gable", 1));
			Assert.IsTrue(piece.GetEdge<bool>("gable", 5));
			Assert.IsFalse(piece.GetEdge<bool>("gable", 0));
			Assert.AreEqual(72, new GrammarSkeleton(piece).ProjectedArea, 1e-5);
			Assert.IsFalse(piece.Contains(new float2(4, 4)));
			Assert.IsTrue(piece.Contains(new float2(4, 2)));
		}

		[Test]
		public void SetbackAndClippingKeepTheHoleAndNeverMutateTheLot()
		{
			var lot = GrammarSkeletonTests.Region(0, 0, 8, 0, 8, 8, 0, 8);
			lot.Holes.Add(GrammarSkeletonTests.Region(3, 3, 3, 5, 5, 5, 5, 3).Outer);
			int hash = lot.GetContentHash();
			var outline = GrammarSkeletonTests.Region(-5, -3, 5, -3, 5, 3, -5, 3).Outer;
			var program = new GrammarFootprint(outline, new float2(1), float2.zero, 0, 0.5f, Array.Empty<int>());
			var result = program.Build(lot, 0, null).Single();
			Assert.AreEqual(1, result.Holes.Count);
			Assert.AreEqual(33, new GrammarSkeleton(result).FootprintArea, 1e-5);
			Assert.AreEqual(hash, lot.GetContentHash());
		}

		[Test]
		public void NearestRoadChangesTheFrontEdge()
		{
			var lot = GrammarSkeletonTests.Region(0, 0, 8, 0, 8, 8, 0, 8);
			var roads = new RegionSet();
			roads.AddRegion(GrammarSkeletonTests.Region(9, 0, 10, 0, 10, 8, 9, 8));
			var program = new GrammarFootprint(null, new float2(1), float2.zero, 0, 0, Array.Empty<int>());
			var result = program.Build(lot, 0, roads).Single();
			Assert.IsTrue(result.GetEdge<bool>("frontage", 1));
			Assert.IsFalse(result.GetEdge<bool>("frontage", 0));
			Assert.IsFalse(lot.HasEdgeData());
		}

		[UnityTest]
		public IEnumerator SetbackRoutesLostParcelsToIncomplete()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "grammar-lots");
				var node = (LotFootprintNode)graph.AddNode(typeof(LotFootprintNode), Vector2.zero);
				node.Lots = new RegionSet { PlaneY = 7 };
				node.Lots.AddRegion(GrammarSkeletonTests.Region(0, 0, 8, 0, 8, 8, 0, 8));
				node.Lots.AddRegion(GrammarSkeletonTests.Region(0, 0, 1, 0, 1, 1, 0, 1));
				node.Lots.Attributes.Set("parcel", 0, 10);
				node.Lots.Attributes.Set("parcel", 1, 11);
				node.Setback = 1;
				var executor = (LotFootprintNodeExecutor)graph.GetExecutor(node);
				try
				{
					await executor.ComputeAsync(CancellationToken.None);
					Assert.AreEqual(1, executor.Regions.Value.Count);
					Assert.AreEqual(7, executor.Regions.Value.PlaneY);
					Assert.AreEqual(10, executor.Regions.Value.Attributes.Get<int>("parcel", 0));
					Assert.AreEqual(1, executor.Incomplete.Value.Count);
					Assert.AreEqual(11, executor.Incomplete.Value.Attributes.Get<int>("parcel", 0));
					Assert.AreNotSame(node.Lots.Regions[1], executor.Incomplete.Value.Regions[0]);
				}
				finally
				{
					executor.ReleaseOutputs();
				}
			});
		}
	}
}
