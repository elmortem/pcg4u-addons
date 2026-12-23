using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Attributes;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Splines;
using PCG.Splines.Tools;
using PCG.Splines.Utilities;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using Object = UnityEngine.Object;

namespace PCG.Terrain
{
	public sealed class TerrainRouteNodeExecutor : PcgAsyncPreviewNodeExecutor<TerrainRouteNode>, INodeInfo
	{
		private const string StartColumn = "start";
		private const string EndColumn = "end";
		public PcgOutput<PcgSplineSet> Routes;
		public PcgOutput<PcgAttributeSet> Table;
		public PcgOutput<PcgSplineSet> Blocked;
		public PcgOutput<bool> Valid;

		private PcgTerrainTile Previous => GetInputValue(nameof(Data.PreviousTile), Data.PreviousTile);
		private TerrainData Source => Previous?.Surface ?? GetInputValue(nameof(Data.Terrain), Data.Terrain);
		private TerrainData Authored => TerrainInput.Authored(GetInputPort(nameof(Data.PreviousTile)), GetInputPort(nameof(Data.Terrain)), Data.Terrain);
		public override bool IsEmpty => Routes.Value == null;
		public override bool CanCache => false;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }

		public override int GetVersionSalt()
		{
			return TerrainInput.Version(Authored, null);
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			TerrainInput.Collect(Authored, null, result);
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			Routes.Value = null;
			Table.Value = null;
			Blocked.Value = null;
			Valid.Value = false;
			NodeInfo = null;
			var previous = Previous;
			if (previous != null && !previous.IsCurrent)
			{
				throw new InvalidOperationException("Recompute the previous terrain stage before reading it.");
			}
			var source = Source;
			if (source == null)
			{
				NodeInfo = "Connect terrain data.";
				return;
			}
			var origin = previous?.Origin ?? GetInputValue(nameof(Data.Offset), Data.Offset);
			var size = source.size;
			var settings = new RouteSettings
			{
				Step = GetInputValue(nameof(Data.Step), Data.Step),
				MaxGrade = GetInputValue(nameof(Data.MaxGrade), Data.MaxGrade),
				GradeCost = GetInputValue(nameof(Data.GradeCost), Data.GradeCost),
				TurnCost = GetInputValue(nameof(Data.TurnCost), Data.TurnCost),
				CrossingCost = GetInputValue(nameof(Data.CrossingCost), Data.CrossingCost),
				ReuseCost = GetInputValue(nameof(Data.ReuseCost), Data.ReuseCost),
				Smoothing = GetInputValue(nameof(Data.Smoothing), Data.Smoothing),
				Spacing = GetInputValue(nameof(Data.Spacing), Data.Spacing)
			};
			settings.Validate();
			using var scope = OperationScope.Start(this);
			var lines = new PcgSplineSet();
			foreach (var set in GetInputValues<PcgSplineSet>(nameof(Data.Lines)))
			{
				if (set == null)
				{
					continue;
				}
				for (int i = 0; i < set.Count; i++)
				{
					if (set[i].Count > 1)
					{
						lines.AppendFrom(set, i);
					}
				}
			}
			foreach (var table in GetInputValues<PcgAttributeSet>(nameof(Data.Links)))
			{
				if (table == null || table.Count == 0)
				{
					continue;
				}
				if (!table.TryGetColumnType(StartColumn, out var startType) || startType != PcgAttributeType.Float3
					|| !table.TryGetColumnType(EndColumn, out var endType) || endType != PcgAttributeType.Float3)
				{
					throw new ArgumentException("Links needs Float3 columns start and end.");
				}
				for (int i = 0; i < table.Count; i++)
				{
					var line = new Spline();
					line.Add(new BezierKnot(table.Get<float3>(StartColumn, i)), TangentMode.Linear);
					line.Add(new BezierKnot(table.Get<float3>(EndColumn, i)), TangentMode.Linear);
					lines.Splines.Add(line);
					lines.Attributes.AppendRow(table, i);
				}
			}
			var ground = new TerrainHeights(source, origin);
			var knots = new List<Vector3>[lines.Count];
			for (int i = 0; i < knots.Length; i++)
			{
				knots[i] = new List<Vector3>(lines[i].Count);
				foreach (var knot in lines[i])
				{
					knots[i].Add(knot.Position);
				}
				if (Data.SnapEnds)
				{
					Snap(knots[i], 0, ground);
					Snap(knots[i], knots[i].Count - 1, ground);
				}
			}
			var obstacles = new List<TerrainBrush>();
			float radius = GetInputValue(nameof(Data.ObstacleRadius), Data.ObstacleRadius);
			foreach (var cloud in GetInputValues<PcgPointCloud>(nameof(Data.Obstacles)))
			{
				if (cloud == null)
				{
					continue;
				}
				foreach (var point in cloud)
				{
					float scaled = radius * Math.Abs(point.Scale);
					obstacles.Add(new TerrainBrush(point.Position, point.Position, scaled, scaled));
					await scope.Step(ct: ct);
				}
			}
			var channels = await TerrainChannels.ReadAsync(GetInputValues<PcgSplineSet>(nameof(Data.Channels)),
				GetInputValue(nameof(Data.ChannelWidth), Data.ChannelWidth), settings.Step, settings.Step, scope, ct);
			var paths = new RoutePath[knots.Length];
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				var work = new PcgTerrainWork(ct, () => PcgComputeSystem.ReportProgress(this));
				var router = new TerrainRouter(ground, origin, size, settings, obstacles, channels, ref work);
				for (int i = 0; i < paths.Length; i++)
				{
					paths[i] = router.Route(knots[i], ref work);
				}
			}, ct);
			var routes = new PcgSplineSet();
			var blocked = new PcgSplineSet();
			routes.Attributes.AppendRows(lines.Attributes, Array.Empty<int>());
			blocked.Attributes.AppendRows(lines.Attributes, Array.Empty<int>());
			float total = 0;
			int steep = 0;
			for (int i = 0; i < paths.Length; i++)
			{
				var path = paths[i];
				if (path == null)
				{
					blocked.AppendFrom(lines, i);
					continue;
				}
				var spline = new Spline();
				foreach (var point in path.Points)
				{
					spline.Add(new BezierKnot((float3)point), TangentMode.AutoSmooth);
				}
				SplineWidthUtility.Copy(lines[i], spline);
				int row = routes.Count;
				routes.AppendFrom(lines, i, spline);
				if (routes.Attributes.HasColumn(StartColumn) && routes.Attributes.HasColumn(EndColumn))
				{
					routes.Attributes.Set(StartColumn, row, (float3)path.Points[0]);
					routes.Attributes.Set(EndColumn, row, (float3)path.Points[path.Points.Count - 1]);
				}
				routes.Attributes.Set("length", row, path.Length);
				routes.Attributes.Set("grade", row, path.Grade);
				total += path.Length;
				if (path.Grade > settings.MaxGrade)
				{
					steep++;
				}
				await scope.Step(ct: ct);
			}
			ct.ThrowIfCancellationRequested();
			Routes.Value = routes;
			Table.Value = routes.Attributes;
			Blocked.Value = blocked;
			Valid.Value = blocked.Count == 0 && steep == 0;
			NodeInfo = $"Routes {routes.Count} · {total / 1000:F1} km · steep {steep} · blocked {blocked.Count}";
		}

		private static void Snap(List<Vector3> knots, int index, TerrainHeights ground)
		{
			var point = knots[index];
			point.y = ground.Height(point.x, point.z);
			knots[index] = point;
		}

		public override void DrawPreview(Transform transform)
		{
			if (IsEmpty)
			{
				return;
			}
			var color = Gizmos.color;
			try
			{
				Gizmos.color = GetGizmosOptions().Color;
				SplinesGizmoUtility.DrawGizmos(Routes.Value.Splines, transform);
				Gizmos.color = Color.red;
				SplinesGizmoUtility.DrawGizmos(Blocked.Value.Splines, transform);
			}
			finally
			{
				Gizmos.color = color;
			}
		}
	}
}
