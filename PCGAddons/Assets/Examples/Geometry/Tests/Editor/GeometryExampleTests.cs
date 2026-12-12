using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;
using PCG.SubGraphs;
using PCG.Values;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class GeometryExampleTests
	{
		[UnityTest]
		public IEnumerator MouldingReadsLength()
		{
			return Verify("Moulding", "Length", false);
		}

		[UnityTest]
		public IEnumerator HollowVesselReadsSegments()
		{
			return Verify("HollowVessel", "Segments", false);
		}

		[UnityTest]
		public IEnumerator FacetedColumnReadsPanelSeedAndEmitsAnchors()
		{
			return Verify("FacetedColumn", "Pattern", true);
		}

		private static IEnumerator Verify(string name, string parameter, bool anchors)
		{
			return UniTask.ToCoroutine(async () =>
			{
				var asset = AssetDatabase.LoadAssetAtPath<PcgSubGraph>($"Assets/Examples/Geometry/Graphs/{name}.asset");
				Assert.IsNotNull(asset, name);
				var copy = Object.Instantiate(asset);
				try
				{
					int original = await Evaluate(copy, anchors);
					var value = copy.GraphData.Variables.Single(variable => variable.Id == parameter).Default;
					if (value is FloatValue distance)
					{
						distance.Value *= 1.5f;
					}
					else
					{
						((IntValue)value).Value += 5;
					}
					Assert.AreNotEqual(original, await Evaluate(copy, anchors), parameter);
				}
				finally
				{
					Object.DestroyImmediate(copy);
				}
			});
		}

		private static async UniTask<int> Evaluate(PcgSubGraph asset, bool anchors)
		{
			var graph = new PcgExecGraph { Host = asset };
			var data = asset.GraphData;
			int edgeCount = data.Edges.Count;
			Assert.IsTrue(data.Nodes.All(node => node != null));
			graph.Bind(data, "geometry-example");
			Assert.AreEqual(edgeCount, data.Edges.Count);
			var values = new Dictionary<string, object>();
			try
			{
				foreach (var node in data.Nodes)
				{
					var executor = graph.GetExecutor(node);
					Assert.IsNotNull(executor, node.GetType().Name);
					if (node is GeometryOutputNode output)
					{
						Assert.IsTrue(output.DataOnly);
					}
					await executor.ComputeAsync(CancellationToken.None);
					if (executor is SubGraphOutputNodeExecutor boundary)
					{
						object value = boundary.GetResolvedValue();
						Assert.IsTrue(boundary.Data.GetValueType().IsInstanceOfType(value), boundary.Data.Name);
						values.Add(boundary.Data.Name, value);
					}
				}
				var geometry = (GeometryMesh)values["Geometry"];
				var instances = (List<MeshInstanceData>)values["Model"];
				Assert.Greater(geometry.Count, 0);
				Assert.AreEqual(geometry.Count, geometry.Attributes.Count);
				Assert.Greater(instances.Count, 0);
				Assert.IsTrue(instances.All(instance => instance.Material != null));
				if (anchors)
				{
					var points = (PcgPointCloud)values["Panel anchors"];
					Assert.Greater(points.Count, 0);
					Assert.AreEqual(points.Count, points.Attributes.Count);
				}
				return geometry.GetContentHash();
			}
			finally
			{
				foreach (var executor in graph.Executors)
				{
					executor.ReleaseOutputs();
				}
			}
		}
	}
}
