using System.Collections.Generic;
using PCG.Splines;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace PCG.Geometry.Examples
{
	public sealed class DistrictPaths
	{
		private readonly Dictionary<(Vector2 origin, float width, float bend), int> _loops = new();
		private readonly Dictionary<(float axis, float level, int bearing), int> _lines = new();
		public readonly DistrictApproaches Approaches = new();
		private readonly Dictionary<(int axis, float lane, float height, float landing, Vector3[] section), int> _circuits = new();
		private readonly List<float3[]> _points = new();
		private readonly List<bool> _closed = new();
		private readonly List<int> _routes = new();
		private readonly List<Vector3> _origins = new();
		private readonly float _pitch;
		private int _feeder = -1;

		public DistrictPaths(float pitch)
		{
			_pitch = pitch;
		}

		public void Emit(DistrictRule rule, Vector2 block, Vector3 p, float angle)
		{
			int index = -1;
			if (rule.Corner > 0)
			{
				var key = (block, Mathf.Abs(rule.Offset.z), rule.Corner);
				if (key.Item2 <= rule.Corner)
				{
					throw new System.ArgumentException("Keep Corner below the absolute lane offset.");
				}
				if (!_loops.TryGetValue(key, out index))
				{
					index = _points.Count;
					_loops.Add(key, index);
					var path = new float3[36];
					float r = key.Item2 - rule.Corner;
					for (int i = 0; i < 36; i++)
					{
						float t = i % 9 * Mathf.PI / 16;
						Vector3 v = Quaternion.Euler(0, 90 * (i / 9), 0) * new Vector3(-rule.Corner - r * Mathf.Sin(t), 0, -rule.Corner - r * Mathf.Cos(t));
						path[i] = new float3(block.x + v.x, p.y, block.y + v.z);
					}
					_points.Add(path);
					_closed.Add(true);
				}
			}
			else if (Approaches.SurfaceLinks && _feeder >= 0 && rule.Traffic && rule.UseApproaches &&
				!rule.Straight && rule.Path is { Length: > 1 })
			{
				index = _feeder;
			}
			else if (rule.UseApproaches && (rule.Straight || rule.Path is { Length: > 1 }))
			{
				bool east = Mathf.RoundToInt(angle / 90) % 2 != 0;
				float lane = rule.Straight ? Mathf.Abs(east ? rule.Offset.z : rule.Offset.x) : Mathf.Abs(rule.Path[0].x);
				var key = (rule.Straight ? east ? 1 : 2 : 3, lane, rule.Straight ? p.y : rule.Path[0].y, rule.Landing, rule.Straight ? null : rule.Path);
				if (!_circuits.TryGetValue(key, out index))
				{
					index = _points.Count;
					_circuits.Add(key, index);
					_points.Add(rule.Straight ? Approaches.Straight(east, lane, p.y, rule.Landing)
						: Approaches.RoundTrips(rule.Path, rule.Landing));
					if (Approaches.SurfaceLinks && rule.Traffic && !rule.Straight)
					{
						_feeder = index;
					}
					_closed.Add(true);
				}
			}
			else if (rule.Path != null && rule.Path.Length > 1)
			{
				index = _points.Count;
				var path = new float3[rule.Path.Length];
				var rotation = Quaternion.Euler(0, angle - rule.Yaw, 0);
				for (int k = 0; k < path.Length; k++)
				{
					path[k] = new Vector3(block.x, 0, block.y) + rotation * rule.Path[k];
				}
				_points.Add(path);
				_closed.Add(false);
			}
			else if (rule.Straight)
			{
				int bearing = (Mathf.RoundToInt(angle / 90) % 4 + 4) % 4;
				float3 dir = bearing % 2 == 0 ? new float3(0, 0, 1) : new float3(1, 0, 0);
				dir *= bearing >= 2 ? -1 : 1;
				var key = (Mathf.Round((dir.x == 0 ? p.x : p.z) * 100), p.y, bearing);
				if (!_lines.TryGetValue(key, out index))
				{
					index = _points.Count;
					_lines.Add(key, index);
					_points.Add(new[] { (float3)p, (float3)p });
					_closed.Add(false);
				}
				var line = _points[index];
				float3 a = (float3)p - dir * (_pitch * .08f);
				float3 b = (float3)p + dir * (_pitch * .08f);
				if (math.dot(a - line[0], dir) < 0)
				{
					line[0] = a;
				}
				if (math.dot(b - line[1], dir) > 0)
				{
					line[1] = b;
				}
			}
			_routes.Add(index);
			_origins.Add(p);
		}

		public PcgSplineSet Finish(global::PCG.Points.PcgPointCloud sites)
		{
			var result = new PcgSplineSet(_points.Count);
			for (int i = 0; i < _points.Count; i++)
			{
				result.Add(new Spline(_points[i], TangentMode.Linear, _closed[i]));
			}
			var routes = sites.Attributes.EnsureColumn<int>("route").Values;
			var distances = sites.Attributes.EnsureColumn<float>("distance").Values;
			for (int i = 0; i < _routes.Count; i++)
			{
				int r = _routes[i];
				routes[i] = r;
				if (r < 0)
				{
					continue;
				}
				float3 p = _origins[i];
				var line = _points[r];
				float best = float.PositiveInfinity;
				float offset = 0;
				for (int j = 1; j < line.Length + (_closed[r] ? 1 : 0); j++)
				{
					float3 a = line[j - 1];
					float3 d = line[j % line.Length] - a;
					float t = math.saturate(math.dot(p - a, d) / math.max(.000001f, math.lengthsq(d)));
					float error = math.distancesq(a + t * d, p);
					if (error < best)
					{
						distances[i] = offset + t * math.length(d);
						best = error;
					}
					offset += math.length(d);
				}
			}
			return result;
		}
	}
}
