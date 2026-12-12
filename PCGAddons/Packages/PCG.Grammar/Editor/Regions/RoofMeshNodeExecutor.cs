using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Geometry;
using PCG.GraphModel;
using PCG.Points;
using PCG.Polygons;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	public sealed class RoofMeshNodeExecutor : PcgAsyncPreviewNodeExecutor<RoofMeshNode>, INodeInfo
	{
		public PcgOutput<GeometryMesh> Geometry;
		public PcgOutput<PcgPointCloud> Ridges;
		public PcgOutput<PcgPointCloud> Eaves;
		public PcgOutput<PcgPointCloud> Joins;
		public PcgOutput<PcgPointCloud> Slots;

		public override bool IsEmpty => Geometry.Value == null || Geometry.Value.Count == 0;
		public bool HasNodeInfo => !IsEmpty;
		public string NodeInfo => $"Triangles {Geometry.Value.Count} · Ridges {Ridges.Value.Count} · Slots {Slots.Value.Count}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var inputs = GrammarRegion.Collect(GetInputValues(nameof(Data.Regions), Data.Regions), ct);
			var mode = Data.Mode;
			string attribute = Data.GableAttribute;
			float overhang = GetInputValue(nameof(Data.Overhang), Data.Overhang);
			float height = GetInputValue(nameof(Data.Height), Data.Height);
			float slope = GetInputValue(nameof(Data.Slope), Data.Slope);
			float thickness = GetInputValue(nameof(Data.Thickness), Data.Thickness);
			float uv = GetInputValue(nameof(Data.UvScale), Data.UvScale);
			bool close = GetInputValue(nameof(Data.CloseGables), Data.CloseGables);
			if (!float.IsFinite(overhang) || overhang < 0 || mode == GrammarRoofMode.GableEdges && overhang > 0)
			{
				throw new ArgumentException("Use a non-negative overhang. For Gable Edges, offset the region before tagging the edges.");
			}
			var skeletons = new GrammarSkeleton[inputs.Count];
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, inputs.Count, i =>
			{
				var polygon = inputs[i].Polygon;
				if (overhang > 0)
				{
					var expanded = PolygonClipper.Inflate(new[] { polygon }, overhang);
					if (expanded.Count != 1)
					{
						throw new ArgumentException($"Overhang changed the number of contours in region {i}.");
					}
					polygon = expanded[0];
				}
				skeletons[i] = new GrammarSkeleton(polygon, mode, attribute, ct);
			}, ct);

			using var ridges = Ridges.RentLease(0);
			using var eaves = Eaves.RentLease(0);
			using var joins = Joins.RentLease(0);
			using var slots = Slots.RentLease(0);
			var mesh = await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				var builder = new GrammarRoofMesh();
				double rise = Math.Tan(slope * Math.PI / 180);
				for (int i = 0; i < skeletons.Length; i++)
				{
					ct.ThrowIfCancellationRequested();
					var region = inputs[i];
					var skeleton = skeletons[i];
					float y = region.Set.PlaneY + height;
					builder.Append(skeleton, region.Index, y, slope, thickness, uv, close, ct);
					foreach (var arc in skeleton.Arcs)
					{
						ct.ThrowIfCancellationRequested();
						var output = arc.Role == GrammarArcRole.Ridge ? ridges.Value :
							arc.Role == GrammarArcRole.Eave ? eaves.Value : joins.Value;
						var a = World(arc.A);
						var b = World(arc.B);
						var point = GrammarSplineFrame.Point((a + b) * 0.5f, b - a, math.up(), GrammarAxis.X);
						int row = region.Append(output, point, new float3(math.distance(a, b), thickness, 0), arc.Edge, overhang == 0);
						output.Attributes.Set("arcRole", row, (int)arc.Role);
						output.Attributes.Set("start", row, a);
						output.Attributes.Set("end", row, b);
					}
					foreach (var face in skeleton.Patches)
					{
						if (face.Gable)
						{
							continue;
						}
						var a = World(face.A);
						var b = World(face.B);
						var c = World(face.C);
						var d = World(face.D);
						var axis = math.normalizesafe(b - a);
						var normal = math.normalizesafe(math.cross(d - a, axis), math.up());
						var center = (a + b + c + d) * 0.25f;
						float width = (math.distance(a, b) + math.distance(c, d)) * 0.5f;
						float depth = math.length(math.cross(d - a, axis));
						var slot = GrammarSplineFrame.Point(center, axis, normal, GrammarAxis.X);
						int row = region.Append(slots.Value, slot, new float3(width, thickness, depth), face.Edge, overhang == 0);
						slots.Value.Attributes.Set("slope", row, slope);
						slots.Value.Attributes.Set("area", row, width * depth);
					}

					float3 World(double3 p)
					{
						return new float3((float)p.x, (float)(y + p.y * rise), (float)p.z);
					}
				}
				return builder.Finish();
			}, ct);
			ct.ThrowIfCancellationRequested();
			Geometry.Value = mesh;
			ridges.Publish();
			eaves.Publish();
			joins.Publish();
			slots.Publish();
		}

		public override void DrawPreview(Transform transform)
		{
			if (IsEmpty)
			{
				return;
			}
			var previous = Gizmos.color;
			try
			{
				Gizmos.color = GetGizmosOptions().Color;
				Draw(Ridges.Value);
				Draw(Eaves.Value);
				Draw(Joins.Value);
			}
			finally
			{
				Gizmos.color = previous;
			}
		}

		private static void Draw(PcgPointCloud segments)
		{
			for (int i = 0; i < segments.Count; i++)
			{
				Gizmos.DrawLine(segments.Attributes.Get<float3>("start", i), segments.Attributes.Get<float3>("end", i));
			}
		}
	}
}
