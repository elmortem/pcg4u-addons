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
			for (int j = 0; j <= 24; j++)
			{
				math.sincos(j * math.PI / 24, out float s, out float c);
				points.Add(finish + along * (3 + Mathf.Abs(lane) * s) + across * (lane * c));
			}
			points.Add(finish - across * lane);
			points.Add(start - across * lane);
		}
	}
}
