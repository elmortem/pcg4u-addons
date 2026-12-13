using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Polygons;
using PCG.Splines;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace PCG.Geometry.Examples
{
	public sealed class StreetNetworkNodeExecutor : PcgAsyncPreviewNodeExecutor<StreetNetworkNode>, IPointsCount, INodeInfo
	{
		public PcgOutput<PcgPointCloud> Results;
		public PcgOutput<GeometryMesh> Geometry;
		public PcgOutput<RegionSet> Lots;
		public PcgOutput<PcgSplineSet> Lanes;
		public PcgOutput<PcgPointCloud> Crossings;
		private Vector3[] _preview = Array.Empty<Vector3>();

		public override bool IsEmpty => Results.Value == null;
		public int PointsCount => IsEmpty ? 0 : Results.Value.Count;
		public bool HasNodeInfo => IsComputed && !IsEmpty;
		public string NodeInfo => HasNodeInfo ? $"Lots {Lots.Value.Count}   Paths {Lanes.Value.Count}" : string.Empty;

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var settings = Data.Snapshot();
			settings.Seed = GetInputValue(nameof(Data.Seed), Data.Seed);
			settings.Traffic = GetInputValue(nameof(Data.Traffic), Data.Traffic);
			var boundary = GetInputValue(nameof(Data.Boundary), Data.Boundary);
			var lines = GetInputValue(nameof(Data.Centerlines), Data.Centerlines);
			var avenues = GetInputValue(nameof(Data.Avenues), Data.Avenues);
			var existing = GetInputValue(nameof(Data.Existing), Data.Existing);
			var upstream = GetInputValue(nameof(Data.ExistingLanes), Data.ExistingLanes);
			var lanes = new PcgSplineSet();
			if (upstream != null)
			{
				lanes.Append(upstream);
			}
			using var lease = Results.RentLease(0);
			if (boundary == null || boundary.Count == 0)
			{
				if (existing != null)
				{
					lease.Value.Points.AddRange(existing.Points);
					lease.Value.Attributes.Append(existing.Attributes);
				}
				_preview = Array.Empty<Vector3>();
				Geometry.Value = new GeometryMesh();
				Crossings.Value = new PcgPointCloud();
				Lots.Value = new RegionSet();
				Lanes.Value = lanes;
				lease.Publish();
				return;
			}
			if (boundary.Count != 1)
			{
				throw new ArgumentException("Connect a single closed district boundary.");
			}
			PcgPointCloud snapshot = null;
			if (existing != null)
			{
				snapshot = new PcgPointCloud(existing.Count);
				snapshot.Points.AddRange(existing.Points);
				snapshot.Attributes.Append(existing.Attributes);
			}
			var outline = StreetLine.Sample(boundary[0], settings.SampleStep);
			var streets = new List<StreetLine>();
			using var scope = OperationScope.Start(this);
			foreach (var group in new[] { lines, avenues })
			{
				if (group == null)
				{
					continue;
				}
				foreach (var spline in group.Splines)
				{
					if (spline.Count >= (spline.Closed ? 3 : 2))
					{
						streets.Add(StreetLine.Sample(spline, settings.SampleStep));
					}
					await scope.Step(ct: ct);
				}
			}
			int routeCount = lanes.Count;
			float3[] link = null;
			if (settings.WholeCity && snapshot != null && snapshot.Attributes.HasColumn("feeder"))
			{
				for (int i = 0; i < snapshot.Count; i++)
				{
					if (snapshot.Attributes.Get<int>("feeder", i) != 0)
					{
						int index = snapshot.Attributes.Get<int>("route", i);
						if (index < 0 || index >= routeCount)
						{
							throw new ArgumentException("Connect District Grid Lanes to Existing Lanes for the highway approaches.");
						}
						var spline = lanes[index];
						link = new float3[spline.Count];
						for (int j = 0; j < spline.Count; j++)
						{
							link[j] = spline[j].Position;
						}
						break;
					}
				}
			}
			var plan = await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
				StreetPlan.Build(settings, outline, streets.ToArray(), snapshot, routeCount, lease.Value,
					ct, () => PcgComputeSystem.ReportProgress(this), link), ct);
			foreach (var route in plan.Routes)
			{
				lanes.Add(new Spline(route.Knots, TangentMode.Linear, route.Closed));
				await scope.Step(ct: ct);
			}
			ct.ThrowIfCancellationRequested();
			_preview = Preview(plan);
			Geometry.Value = plan.Geometry;
			Crossings.Value = plan.Crossings;
			Lots.Value = plan.Lots;
			Lanes.Value = lanes;
			lease.Publish();
		}

		private static Vector3[] Preview(StreetPlan plan)
		{
			const int limit = 16384;
			var lines = new List<Vector3>();
			foreach (var route in plan.Routes)
			{
				var knots = route.Knots;
				for (int i = route.Closed ? 0 : 1; i < knots.Length && lines.Count < limit; i++)
				{
					lines.Add(knots[(i + knots.Length - 1) % knots.Length]);
					lines.Add(knots[i]);
				}
			}
			foreach (var zone in plan.Lots.Regions)
			{
				var ring = zone.Outer;
				for (int i = 0; i < ring.Length && lines.Count < limit; i++)
				{
					var p = ring[i];
					var q = ring[(i + 1) % ring.Length];
					lines.Add(new Vector3(p.x, .25f, p.y));
					lines.Add(new Vector3(q.x, .25f, q.y));
				}
			}
			return lines.ToArray();
		}

		public override void DrawPreview(Transform transform)
		{
			if (IsEmpty)
			{
				return;
			}
			var options = GetGizmosOptions();
			GizmosUtility.DrawPoints(this, Results.Value, options, transform);
			var color = Gizmos.color;
			var matrix = Gizmos.matrix;
			try
			{
				Gizmos.matrix = transform.localToWorldMatrix;
				Gizmos.color = options.Color;
				if (_preview.Length > 0)
				{
					Gizmos.DrawLineList(_preview);
				}
			}
			finally
			{
				Gizmos.color = color;
				Gizmos.matrix = matrix;
			}
		}
	}
}
