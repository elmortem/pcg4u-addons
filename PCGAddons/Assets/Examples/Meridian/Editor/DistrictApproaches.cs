using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class DistrictApproaches
	{
		private readonly Dictionary<Vector2Int, float> _edges = new();
		private Vector2 _origin;
		private float _pitch;
		public bool SurfaceLinks;

		public void Register(Vector2 origin, Vector2Int direction, int index, float pitch)
		{
			_origin = origin;
			_pitch = pitch;
			_edges[direction] = (index + .5f) * pitch;
		}

		public float3[] Straight(bool alongX, float lane, float height, float landing)
		{
			var points = new List<float3>();
			var end = alongX ? Vector2Int.right : Vector2Int.up;
			Turn(points, end, lane, height, landing);
			Turn(points, -end, lane, height, landing);
			return points.ToArray();
		}

		public float3[] RoundTrips(Vector3[] section, float landing)
		{
			var points = new List<float3>();
			var first = section[0];
			var last = section[^1];
			for (int span = 0; span < 4; span++)
			{
				var q = Quaternion.Euler(0, -90 * span, 0);
				foreach (var p in section)
				{
					Vector3 v = q * p;
					if (span % 2 != 0)
					{
						v.y = first.y + last.y - v.y;
					}
					points.Add(new Vector3(_origin.x, 0, _origin.y) + v);
				}
				var end = q * last;
				var direction = Mathf.Abs(end.x) > Mathf.Abs(end.z)
					? new Vector2Int((int)Mathf.Sign(end.x), 0)
					: new Vector2Int(0, (int)Mathf.Sign(end.z));
				float lane = end.x * direction.y - end.z * direction.x;
				Turn(points, direction, lane, points[^1].y, landing);
			}
			return points.ToArray();
		}

		private void Turn(List<float3> points, Vector2Int direction, float lane, float height, float landing)
		{
			float edge = _edges[direction];
			var along = new float3(direction.x, 0, direction.y);
			var across = new float3(direction.y, 0, -direction.x);
			var start = new float3(_origin.x, height, _origin.y) + along * (edge - _pitch);
			var finish = new float3(_origin.x, landing, _origin.y) + along * edge;
			points.Add(start + across * lane);
			points.Add(finish + across * lane);
			if (SurfaceLinks && Mathf.Abs(lane) > 8)
			{
				Feeder(points, finish, along, across, lane);
				points.Add(start - across * lane);
				return;
			}
			for (int j = 0; j <= 24; j++)
			{
				math.sincos(j * math.PI / 24, out float s, out float c);
				points.Add(finish + along * (3 + Mathf.Abs(lane) * s) + across * (lane * c));
			}
			points.Add(finish - across * lane);
			points.Add(start - across * lane);
		}
		private void Feeder(List<float3> points, float3 landing, float3 along, float3 across, float lane)
		{
			var right = across * math.sign(lane);
			float half = _pitch * .5f - 4;
			float edge = -_pitch + 4;
			float outer = math.abs(lane);
			Bend(outer, 0, outer, 9, outer + 9, 9);
			Bend(half - 11, 9, half, 9, half, -2);
			Bend(half, edge + 11, half, edge, half - 11, edge);
			Bend(-half + 11, edge, -half, edge, -half, edge + 11);
			Bend(-half, -2, -half, 9, -half + 11, 9);
			Bend(-outer - 9, 9, -outer, 9, -outer, 0);

			void Bend(float ax, float az, float bx, float bz, float cx, float cz)
			{
				for (int j = 0; j <= 12; j++)
				{
					var a = new float2(ax, az);
					var b = new float2(bx, bz);
					var c = new float2(cx, cz);
					float t = j / 12f;
					var uv = math.lerp(math.lerp(a, b, t), math.lerp(b, c, t), t);
					var p = landing + right * uv.x + along * uv.y;
					p.y *= 1 - math.saturate((math.abs(uv.x) - 14) / 10);
					if (uv.y < -5)
					{
						p.y = 0;
					}
					if (math.distancesq(points[^1], p) > 1e-6f)
					{
						points.Add(p);
					}
				}
			}
		}
	}
}
