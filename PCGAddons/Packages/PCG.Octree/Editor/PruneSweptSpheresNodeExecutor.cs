using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Attributes;
using PCG.Collections;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace PCG.Octree
{
	public sealed class PruneSweptSpheresNodeExecutor : PcgAsyncPreviewNodeExecutor<PruneSweptSpheresNode>, IPointsCount, IShowResults, INodeInfo
	{
		public PcgOutput<PcgPointCloud> Accepted;
		public PcgOutput<PcgPointCloud> Rejected;
		public PcgOutput<PcgAttributeSet> Conflicts;

		private const int PreviewLimit = 256;
		private readonly List<SweptSphere> _accepted = new();
		private readonly List<SweptSphere> _rejected = new();
		private SweptSphere _nearest;

		public override bool CanCache => false;
		public override bool IsEmpty => Accepted.Collection == null || Rejected.Collection == null || Conflicts.Value == null;
		public bool ShowResults { get; set; } = true;
		public int PointsCount => (ShowResults ? Accepted : Rejected).TotalPointCount();
		public bool HasNodeInfo => !IsEmpty;
		public string NodeInfo => $"{Accepted.TotalPointCount()} accepted, {Rejected.TotalPointCount()} rejected";

		private Matrix4x4 WorldMatrix()
		{
			var host = Graph.GetHostTransform();
			return host ? host.localToWorldMatrix : Matrix4x4.identity;
		}

		public override int GetVersionSalt()
		{
			return WorldMatrix().GetHashCode();
		}

		private IReadOnlyList<PcgElement> Read(string port, PcgPointCloud fallback)
		{
			var input = GetInputElements<PcgPointCloud>(port);
			if (input.State == PcgInputState.Unconnected && fallback != null)
			{
				return new[] { PcgElement.Create(fallback) };
			}
			return input.Elements;
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var points = Read(nameof(Data.Points), Data.Points);
			var obstacles = Read(nameof(Data.Fixed), Data.Fixed);
			var reader = new SweptSphereReader(WorldMatrix(),
				GetInputValue(nameof(Data.RadiusSelector), Data.RadiusSelector),
				GetInputValue(nameof(Data.EndSelector), Data.EndSelector),
				GetInputValue(nameof(Data.PrioritySelector), Data.PrioritySelector),
				GetInputValue(nameof(Data.TieSelectors), Data.TieSelectors));
			float gap = GetInputValue(nameof(Data.Clearance), Data.Clearance);
			SweptSpherePruner solver = null;
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				solver = new SweptSpherePruner(reader, points, obstacles, gap, ct);
			}, ct);
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, solver.BlockCount, solver.FindConflicts, ct);
			await PcgWorkerScheduler.RunWithProgressAsync(this, solver.Group, ct);
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, solver.ComponentCount, solver.Select, ct);

			int count = math.max(1, points.Count);
			var keep = new PcgElementLease<PcgPointCloud>[count];
			var drop = new PcgElementLease<PcgPointCloud>[count];
			var table = new PcgAttributeSet();
			var previewA = new List<SweptSphere>();
			var previewB = new List<SweptSphere>();
			SweptSphere nearest = null;
			try
			{
				for (int i = 0; i < count; i++)
				{
					var input = points.Count == 0 ? null : points[i];
					keep[i] = RentElement<PcgPointCloud>(nameof(Accepted), input);
					drop[i] = RentElement<PcgPointCloud>(nameof(Rejected), input);
				}

				await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
				{
					solver.MakeReport(table, out nearest);
					int offset = 0;
					var accepted = new List<int>();
					var rejected = new List<int>();
					for (int i = 0; i < points.Count; i++)
					{
						var cloud = (PcgPointCloud)points[i].Data;
						accepted.Clear();
						rejected.Clear();
						for (int row = 0; row < cloud.Count; row++)
						{
							ct.ThrowIfCancellationRequested();
							var sphere = solver.Source[offset++];
							bool pass = sphere.Blocker == null;
							(pass ? accepted : rejected).Add(row);
							var preview = pass ? previewA : previewB;
							if (preview.Count < PreviewLimit)
							{
								preview.Add(sphere);
							}
						}
						keep[i].Value.AppendRows(cloud, accepted);
						drop[i].Value.AppendRows(cloud, rejected);
					}
				}, ct);
				ct.ThrowIfCancellationRequested();
				Accepted.Release();
				Rejected.Release();
				Conflicts.Release();
				for (int i = 0; i < count; i++)
				{
					keep[i].Publish();
					drop[i].Publish();
				}
				Conflicts.Value = table;
				_nearest = nearest;
				_accepted.Clear();
				_accepted.AddRange(previewA);
				_rejected.Clear();
				_rejected.AddRange(previewB);
			}
			finally
			{
				for (int i = 0; i < count; i++)
				{
					keep[i]?.Dispose();
					drop[i]?.Dispose();
				}
			}
		}

		public override void DrawPreview(Transform transform)
		{
			GizmosUtility.DrawPoints((ShowResults ? Accepted : Rejected).Collection, GetGizmosOptions(), transform);
			using var scope = new Handles.DrawingScope(ShowResults ? Color.green : Color.red, Matrix4x4.identity);
			foreach (var sphere in ShowResults ? _accepted : _rejected)
			{
				Draw(sphere);
			}
			if (_nearest != null)
			{
				Handles.color = Color.yellow;
				Draw(_nearest);
				Handles.color = Color.cyan;
				Draw(_nearest.Blocker);
				_nearest.DistanceSquared(_nearest.Blocker, out var a, out var b);
				Handles.color = Color.white;
				Handles.DrawLine((float3)a, (float3)b, 3f);
			}
		}

		private static void Draw(SweptSphere sphere)
		{
			Disc(sphere.Start, sphere.Radius);
			if (math.any(sphere.End != sphere.Start))
			{
				Handles.DrawLine(sphere.Start, sphere.End);
				Disc(sphere.End, sphere.Radius);
			}
		}

		private static void Disc(Vector3 center, float radius)
		{
			Handles.DrawWireDisc(center, Vector3.right, radius);
			Handles.DrawWireDisc(center, Vector3.up, radius);
			Handles.DrawWireDisc(center, Vector3.forward, radius);
		}
	}
}
