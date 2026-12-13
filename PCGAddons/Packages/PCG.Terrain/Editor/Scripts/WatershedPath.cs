using System;
using System.Collections.Generic;
using PCG.Splines;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace PCG.Terrain
{
	internal sealed class WatershedPath
	{
		private readonly Vector3[] _points;
		private readonly float[] _radii;
		private readonly float[] _distances;
		private readonly bool _closed;
		private readonly bool _reverse;
		private readonly Vector2 _min;
		private readonly Vector2 _max;
		private WatershedPath _receiver;
		private int _segment;
		private float _fraction;
		private bool _visited;
		private bool _resolved;

		private float Length => _distances[_distances.Length - 1];
		private Vector3 Mouth => _points[_points.Length - 1];

		public WatershedPath(Vector3[] points, float[] radii, bool closed)
		{
			_points = points;
			_radii = radii;
			_closed = closed;
			_reverse = !closed && Mouth.y > points[0].y;
			if (_reverse)
			{
				Array.Reverse(points);
				Array.Reverse(radii);
			}
			_distances = new float[points.Length];
			_min = Planar(points[0]) - radii[0] * Vector2.one;
			_max = Planar(points[0]) + radii[0] * Vector2.one;
			for (int i = 1; i < points.Length; i++)
			{
				_distances[i] = _distances[i - 1] + Planar(points[i] - points[i - 1]).magnitude;
				_min = Vector2.Min(_min, Planar(points[i]) - radii[i] * Vector2.one);
				_max = Vector2.Max(_max, Planar(points[i]) + radii[i] * Vector2.one);
			}
		}

		private static Vector2 Planar(Vector3 p) => new Vector2(p.x, p.z);

		public static int Resolve(List<WatershedPath> paths, float gap, float tolerance, PcgTerrainWork work)
		{
			if (!float.IsFinite(gap + tolerance) || gap < 0 || tolerance < 0)
			{
				throw new ArgumentException("Use finite non-negative Join Distance and Join Height.");
			}
			if (gap > 0)
			{
				foreach (var path in paths)
				{
					if (!path._closed)
					{
						path.FindReceiver(paths, gap, tolerance, ref work);
					}
				}
			}
			int joins = 0;
			var chain = new List<WatershedPath>();
			foreach (var path in paths)
			{
				work.Step();
				if (path._closed || path._resolved)
				{
					continue;
				}
				chain.Clear();
				var next = path;
				while (next != null && !next._resolved)
				{
					work.Step();
					if (next._visited)
					{
						var outlet = next;
						for (var cycle = next._receiver; cycle != next; cycle = cycle._receiver)
						{
							work.Step();
							if (cycle.PreferredTo(outlet))
							{
								outlet = cycle;
							}
						}
						outlet._receiver = null;
						chain.Clear();
						for (next = path; next != null; next = next._receiver)
						{
							work.Step();
							chain.Add(next);
						}
						break;
					}
					next._visited = true;
					chain.Add(next);
					next = next._receiver;
				}
				for (int i = chain.Count - 1; i >= 0; i--)
				{
					var current = chain[i];
					if (current._receiver != null && current.Join(gap, tolerance, ref work))
					{
						joins++;
					}
					if (gap > 0)
					{
						current.Grade(ref work);
					}
					current._resolved = true;
				}
			}
			return joins;
		}

		private bool PreferredTo(WatershedPath other)
		{
			if (Mouth.y != other.Mouth.y)
			{
				return Mouth.y < other.Mouth.y;
			}
			if (_radii[_radii.Length - 1] != other._radii[other._radii.Length - 1])
			{
				return _radii[_radii.Length - 1] > other._radii[other._radii.Length - 1];
			}
			if (Length != other.Length)
			{
				return Length > other.Length;
			}
			if (Mouth.x != other.Mouth.x)
			{
				return Mouth.x < other.Mouth.x;
			}
			return Mouth.z < other.Mouth.z;
		}

		private void FindReceiver(List<WatershedPath> paths, float gap, float tolerance, ref PcgTerrainWork work)
		{
			var heading = Planar(Mouth - _points[_points.Length - 2]).normalized;
			float best = float.PositiveInfinity;
			foreach (var other in paths)
			{
				work.Step();
				if (other == this || other._closed || Mouth.x < other._min.x - gap || Mouth.x > other._max.x + gap ||
					Mouth.z < other._min.y - gap || Mouth.z > other._max.y + gap)
				{
					continue;
				}
				float closest = float.PositiveInfinity;
				int segment = -1;
				float fraction = 0;
				for (int i = 1; i < other._points.Length; i++)
				{
					work.Step();
					Vector2 delta = Planar(Mouth - other._points[i - 1]);
					Vector2 edge = Planar(other._points[i] - other._points[i - 1]);
					float t = Mathf.Clamp01(Vector2.Dot(delta, edge) / edge.sqrMagnitude);
					float d2 = (delta - t * edge).sqrMagnitude;
					if (d2 < closest)
					{
						closest = d2;
						segment = i;
						fraction = t;
					}
				}
				if (segment < 0 || closest > best || closest == best && !other.PreferredTo(_receiver))
				{
					continue;
				}
				var target = Vector3.LerpUnclamped(other._points[segment - 1], other._points[segment], fraction);
				float radius = Mathf.LerpUnclamped(other._radii[segment - 1], other._radii[segment], fraction);
				float distance = Mathf.Sqrt(closest);
				if (!WithinLimits(target, radius, distance, gap, tolerance))
				{
					continue;
				}
				float at = Mathf.LerpUnclamped(other._distances[segment - 1], other._distances[segment], fraction);
				if (other.Length - at < .001f && distance > .001f)
				{
					continue;
				}
				if (distance > .001f)
				{
					float forward = Vector2.Dot(heading, Planar(target - Mouth)) / distance;
					var tangent = Planar(other._points[segment] - other._points[segment - 1]).normalized;
					bool entering = at < .001f && forward > .9f && Vector2.Dot(tangent, heading) > .5f;
					if (!entering && Mathf.Abs(Vector2.Dot(tangent, heading)) > .95f ||
						forward < .25f && distance > radius)
					{
						continue;
					}
				}
				_receiver = other;
				_segment = segment;
				_fraction = fraction;
				best = closest;
			}
		}

		private bool WithinLimits(Vector3 target, float radius, float distance, float gap, float tolerance)
		{
			return distance <= radius + gap && distance < Length * .5f &&
				Mathf.Abs(target.y - Mouth.y) <= tolerance && target.y <= _points[0].y;
		}

		private bool Join(float gap, float tolerance, ref PcgTerrainWork work)
		{
			var a = _receiver._points[_segment - 1];
			var b = _receiver._points[_segment];
			var target = Vector3.LerpUnclamped(a, b, _fraction);
			float radius = Mathf.LerpUnclamped(_receiver._radii[_segment - 1], _receiver._radii[_segment], _fraction);
			Vector3 delta = target - Mouth;
			float distance = Planar(delta).magnitude;
			if (!WithinLimits(target, radius, distance, gap, tolerance))
			{
				return false;
			}
			float approach = Mathf.Min(Length, Mathf.Max(3 * distance, 4 * radius));
			float grade = Mathf.Min(Length, Mathf.Max(approach, 12 * Mathf.Abs(delta.y)));
			Vector3 downstream = b - a;
			downstream.y = 0;
			downstream.Normalize();
			float bias = Mathf.Min(.12f * approach, Mathf.Min(radius, distance));
			for (int i = _points.Length - 2; i > 0; i--)
			{
				work.Step();
				float toEnd = Length - _distances[i];
				if (toEnd >= grade)
				{
					break;
				}
				float t = Mathf.Clamp01(1 - toEnd / approach);
				float shape = t * t * (3 - 2 * t);
				var shift = shape * delta - downstream * (4 * bias * t * t * (1 - t));
				shift.y = delta.y * Mathf.SmoothStep(0, 1, 1 - toEnd / grade);
				_points[i] += shift;
			}
			_points[_points.Length - 1] = target;
			return true;
		}

		private void Grade(ref PcgTerrainWork work)
		{
			double descent = 0;
			float start = _points[0].y;
			float drop = start - Mouth.y;
			for (int i = 1; i < _points.Length; i++)
			{
				work.Step();
				descent += Math.Max(0, (double)_points[i - 1].y - _points[i].y);
			}
			if (descent <= drop || descent == 0)
			{
				return;
			}
			float blend = Mathf.Clamp01((float)((descent - drop) / descent));
			float last = start;
			double cumulative = 0;
			for (int i = 1; i < _points.Length - 1; i++)
			{
				work.Step();
				float current = _points[i].y;
				cumulative += Math.Max(0, (double)last - current);
				last = current;
				float fraction = Mathf.Lerp((float)(cumulative / descent), _distances[i] / Length, blend);
				_points[i].y = Mathf.Lerp(start, Mouth.y, fraction);
			}
		}

		public static RiverReach[] Reaches(List<WatershedPath> paths, PcgTerrainWork work)
		{
			var reaches = new List<RiverReach>();
			for (int path = 0; path < paths.Count; path++)
			{
				var points = paths[path]._points;
				var radii = paths[path]._radii;
				for (int i = 1; i < points.Length; i++)
				{
					work.Step();
					var a = points[i - 1];
					var b = points[i];
					var incoming = Planar(a - points[Math.Max(i - 4, 0)]).normalized;
					var outgoing = Planar(points[Math.Min(i + 3, points.Length - 1)] - b).normalized;
					float bend = 2 * (incoming.x * outgoing.y - incoming.y * outgoing.x);
					reaches.Add(new RiverReach(a, b, radii[i - 1], radii[i], bend, path));
				}
			}
			return reaches.ToArray();
		}

		private static float3 Tangent(float3 from, float3 to) => (to - from) / 3f;

		public static bool IsSampledEdge(BezierKnot a, BezierKnot b)
		{
			return a.Rotation.Equals(quaternion.identity) && b.Rotation.Equals(quaternion.identity) &&
				a.TangentOut.Equals(Tangent(a.Position, b.Position)) && b.TangentIn.Equals(Tangent(b.Position, a.Position));
		}

		public Spline Channel(PcgTerrainWork work)
		{
			int count = _points.Length - (_closed ? 1 : 0);
			var knots = new BezierKnot[count];
			var widths = new float[count];
			var times = new float[count];
			for (int i = 0; i < count; i++)
			{
				work.Step();
				int j = _reverse ? count - i - 1 : i;
				int previous = _closed ? (j + count - 1) % count : Mathf.Clamp(j + (_reverse ? 1 : -1), 0, count - 1);
				int next = _closed ? (j + 1) % count : Mathf.Clamp(j + (_reverse ? -1 : 1), 0, count - 1);
				var p = _points[j];
				knots[i] = new BezierKnot(p, Tangent(p, _points[previous]), Tangent(p, _points[next]), quaternion.identity);
				widths[i] = 2 * _radii[j];
			}
			var result = new Spline(knots, _closed);
			float length = result.GetLength();
			float offset = 0;
			for (int i = 1; i < count; i++)
			{
				work.Step();
				offset += result.GetCurveLength(i - 1);
				times[i] = offset / length;
			}
			SplineWidthUtility.SetSamples(result, times, widths);
			return result;
		}
	}
}
