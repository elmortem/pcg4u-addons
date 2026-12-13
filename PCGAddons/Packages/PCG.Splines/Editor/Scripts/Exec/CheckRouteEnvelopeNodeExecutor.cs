using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Attributes;
using PCG.Collections;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Splines.Utilities;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Splines
{
	public sealed class CheckRouteEnvelopeNodeExecutor : PcgAsyncPreviewNodeExecutor<CheckRouteEnvelopeNode>, IShowResults, IPointsCount, INodeInfo
	{
		public PcgOutput<PcgSplineSet> Clear;
		public PcgOutput<PcgSplineSet> Blocked;
		public PcgOutput<PcgPointCloud> Contacts;
		public PcgOutput<PcgAttributeSet> Reachability;
		public PcgOutput<bool> Valid;

		private List<RouteInspection> _preview;
		private int _reachable;
		public override bool CanCache => false;
		public override bool IsEmpty => Reachability.Value == null;
		public bool ShowResults { get; set; } = true;
		public int PointsCount => Contacts.Value?.Count ?? 0;
		public bool HasNodeInfo => Reachability.Value != null && (IsComputed || IsComputing);
		public string NodeInfo => $"Clear {_preview.Count - PointsCount}, blocked {PointsCount}, reachable exits {_reachable}";

		private IReadOnlyList<PcgElement> Read<T>(string port, T fallback)
		{
			var input = GetInputElements<T>(port);
			if (input.State == PcgInputState.Unconnected)
			{
				return new[] { PcgElement.Create(fallback) };
			}
			return input.Elements;
		}

		private ArgumentException Failure(string port, int element, int row, string message)
		{
			return new ArgumentException($"{Address.ToKey()} {port} element {element}, row {row}. {message}");
		}

		private void Column(PcgAttributeSet table, string port, int element, string key, PcgAttributeType type, bool optional = false)
		{
			if (!table.TryGetColumnType(key, out var actual) ? !optional : actual != type)
			{
				throw Failure(port, element, 0, $"Supply {type} column '{key}'.");
			}
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			var profile = ReadProfile();
			var sets = Read(nameof(Data.Routes), Data.Routes);
			var clouds = Read(nameof(Data.Obstacles), Data.Obstacles);
			var routes = new List<RouteInspection>();
			var obstacles = new List<RouteBox>();
			using var scope = OperationScope.Start(this);
			for (int element = 0; element < sets.Count; element++)
			{
				var set = (PcgSplineSet)sets[element].Data;
				if (set.Count == 0)
				{
					continue;
				}
				if (profile.Required > 0)
				{
					Column(set.Attributes, nameof(Data.Routes), element, profile.Start, PcgAttributeType.Int);
					Column(set.Attributes, nameof(Data.Routes), element, profile.End, PcgAttributeType.Int);
					Column(set.Attributes, nameof(Data.Routes), element, "isExit", PcgAttributeType.Bool);
				}
				var starts = profile.Required > 0 ? set.Attributes.GetColumn<int>(profile.Start) : null;
				var ends = profile.Required > 0 ? set.Attributes.GetColumn<int>(profile.End) : null;
				var exits = profile.Required > 0 ? set.Attributes.GetColumn<bool>("isExit") : null;
				for (int i = 0; i < set.Count; i++)
				{
					var spline = set[i];
					if (spline == null || spline.Count < 2)
					{
						throw Failure(nameof(Data.Routes), element, i, "Route needs at least two knots.");
					}
					var arcs = new RouteArc[spline.Closed ? spline.Count : spline.Count - 1];
					for (int j = 0; j < arcs.Length; j++)
					{
						arcs[j] = new RouteArc(spline.GetCurve(j));
						if (!math.isfinite(arcs[j].UpperLength))
						{
							throw Failure(nameof(Data.Routes), element, i, "Route contains non-finite curve data.");
						}
						await scope.Step(ct: ct);
					}
					routes.Add(new RouteInspection
					{
						Route = routes.Count,
						Element = element,
						Row = i,
						Arcs = arcs,
						Closed = spline.Closed,
						Start = starts?.Values[i] ?? 0,
						End = ends?.Values[i] ?? 0,
						Exit = exits?.Values[i] ?? false
					});
				}
			}
			for (int element = 0; element < clouds.Count; element++)
			{
				var cloud = (PcgPointCloud)clouds[element].Data;
				if (cloud.Count == 0)
				{
					continue;
				}
				Column(cloud.Attributes, nameof(Data.Obstacles), element, PcgPointAttributes.BoundsExtents, PcgAttributeType.Float3);
				Column(cloud.Attributes, nameof(Data.Obstacles), element, PcgPointAttributes.BoundsCenter, PcgAttributeType.Float3, true);
				Column(cloud.Attributes, nameof(Data.Obstacles), element, PcgPointAttributes.Scale3, PcgAttributeType.Float3, true);
				for (int i = 0; i < cloud.Count; i++)
				{
					try
					{
						obstacles.Add(RouteBox.Read(cloud, i, obstacles.Count));
					}
					catch (ArgumentException exception)
					{
						throw Failure(nameof(Data.Obstacles), element, i, exception.Message);
					}
					await scope.Step(ct: ct);
				}
			}

			RouteObstacleIndex index = null;
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				index = new RouteObstacleIndex(obstacles.ToArray(), 0, obstacles.Count, ct);
			}, ct);
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, routes.Count,
				i => new RouteSweep(profile, index, routes[i], ct).Check(), ct);
			int reachable = 0;
			string address = Address.ToKey();
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				reachable = RouteReachability.Search(routes, profile, address, ct);
			}, ct);

			var clear = new PcgSplineSet[sets.Count];
			var blocked = new PcgSplineSet[sets.Count];
			using var diagnostics = RentElement<PcgPointCloud>(nameof(Contacts));
			var table = new PcgAttributeSet();
			var contacts = diagnostics.Value;
			for (int element = 0; element < sets.Count; element++)
			{
				var set = (PcgSplineSet)sets[element].Data;
				clear[element] = new PcgSplineSet();
				blocked[element] = new PcgSplineSet();
				clear[element].Attributes.AppendRows(set.Attributes, Array.Empty<int>());
				blocked[element].Attributes.AppendRows(set.Attributes, Array.Empty<int>());
				for (int i = 0; i < set.Count; i++)
				{
					var route = routes[table.Count];
					(route.Clear ? clear[element] : blocked[element]).AppendFrom(set, i);
					int row = table.AddRow();
					Describe(table, row, route);
					table.Set("start", row, route.Start);
					table.Set("end", row, route.End);
					table.Set("isExit", row, route.Exit);
					table.Set("fromOrigin", row, route.FromOrigin);
					table.Set("reachable", row, route.Reached);
					table.Set("reachableExits", row, reachable);
					table.Set("deadEnd", row, route.DeadEnd);
					table.Set("clear", row, route.Clear);
					if (!route.Clear)
					{
						AddContact(contacts, route);
					}
					await scope.Step(ct: ct);
				}
			}
			ct.ThrowIfCancellationRequested();
			Clear.Release();
			Blocked.Release();
			Reachability.Release();
			Contacts.Release();
			for (int i = 0; i < sets.Count; i++)
			{
				PublishElement(nameof(Clear), clear[i], sets[i]);
				PublishElement(nameof(Blocked), blocked[i], sets[i]);
			}
			Reachability.Value = table;
			diagnostics.Publish();
			Valid.Value = profile.Required == 0 ? contacts.Count == 0 : reachable >= profile.Required;
			_reachable = reachable;
			_preview = routes;
		}

		private RouteProfile ReadProfile()
		{
			var profile = new RouteProfile
			{
				Pivot = (float3)GetInputValue(nameof(Data.Pivot), Data.Pivot),
				Step = GetInputValue(nameof(Data.MaxStep), Data.MaxStep),
				Turn = GetInputValue(nameof(Data.MaxTurnDeg), Data.MaxTurnDeg) * (Math.PI / 180),
				Precision = GetInputValue(nameof(Data.Precision), Data.Precision),
				Radius = GetInputValue(nameof(Data.MinRadius), Data.MinRadius),
				Grade = GetInputValue(nameof(Data.MaxGrade), Data.MaxGrade),
				Origin = GetInputValue(nameof(Data.OriginId), Data.OriginId),
				Required = GetInputValue(nameof(Data.RequiredExits), Data.RequiredExits),
				JoinTolerance = GetInputValue(nameof(Data.JoinTolerance), Data.JoinTolerance),
				Start = GetInputValue(nameof(Data.StartKey), Data.StartKey),
				End = GetInputValue(nameof(Data.EndKey), Data.EndKey)
			};
			profile.Validate(GetInputValue(nameof(Data.Size), Data.Size), GetInputValue(nameof(Data.Margin), Data.Margin));
			return profile;
		}

		private static void AddContact(PcgPointCloud cloud, RouteInspection route)
		{
			var pose = route.Pose;
			var rotation = quaternion.LookRotationSafe((float3)pose.Axes.c2, (float3)pose.Axes.c1);
			AngleUtility.FromQuaternion(rotation, out var normal, out var angle);
			int row = cloud.Count;
			cloud.Add(new PointData
			{
				Position = (float3)pose.Center,
				Normal = normal,
				Angle = angle,
				Scale = 1,
				Density = 1
			});
			cloud.Attributes.Set(PcgPointAttributes.BoundsExtents, row, (float3)pose.Extents);
			Describe(cloud.Attributes, row, route);
		}

		private static void Describe(PcgAttributeSet table, int row, RouteInspection route)
		{
			table.Set("routeIndex", row, route.Route);
			table.Set("arc", row, (float)route.Distance);
			table.Set("obstacleIndex", row, route.Obstacle);
			table.Set("clearance", row, (float)math.clamp(route.Clearance, -float.MaxValue, float.MaxValue));
			table.SetManaged("reason", row, route.Reason);
		}

		public override void DrawPreview(Transform transform)
		{
			if (IsEmpty || _preview.Count == 0)
			{
				return;
			}
			var matrix = Gizmos.matrix;
			var color = Gizmos.color;
			try
			{
				Gizmos.color = Color.green;
				foreach (var element in Clear.Collection.Elements)
				{
					SplinesGizmoUtility.DrawGizmos(((PcgSplineSet)element.Data).Splines, transform);
				}
				Gizmos.color = Color.red;
				foreach (var element in Blocked.Collection.Elements)
				{
					SplinesGizmoUtility.DrawGizmos(((PcgSplineSet)element.Data).Splines, transform);
				}
				GizmosUtility.DrawPoints(this, Contacts.Value, GetGizmosOptions(), transform);
				foreach (var route in _preview)
				{
					if (ShowResults)
					{
						Gizmos.color = route.Clear ? Color.green : Color.yellow;
						int stride = math.max(1, route.Corridor.Count / 24);
						for (int i = 0; i < route.Corridor.Count; i += stride)
						{
							DrawBox(transform, route.Corridor[i]);
						}
					}
					if (!route.Clear)
					{
						Gizmos.color = Color.red;
						DrawBox(transform, route.Pose);
					}
					if (route.DeadEnd || route.Exit)
					{
						Gizmos.matrix = transform.localToWorldMatrix;
						Gizmos.color = route.DeadEnd ? Color.yellow : route.Reached ? Color.green : Color.red;
						Gizmos.DrawWireSphere((float3)route.Arcs[route.Arcs.Length - 1].D, 0.5f);
					}
				}
			}
			finally
			{
				Gizmos.matrix = matrix;
				Gizmos.color = color;
			}
		}

		private static void DrawBox(Transform transform, RouteBox box)
		{
			var rotation = Quaternion.LookRotation((float3)box.Axes.c2, (float3)box.Axes.c1);
			Gizmos.matrix = transform.localToWorldMatrix * Matrix4x4.TRS((float3)box.Center, rotation, Vector3.one);
			Gizmos.DrawWireCube(Vector3.zero, (float3)(box.Extents * 2));
		}
	}
}
