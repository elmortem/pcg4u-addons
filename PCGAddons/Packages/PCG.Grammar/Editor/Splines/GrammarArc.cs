using System.Collections.Generic;
using System.Threading;
using PCG.Splines;
using Unity.Mathematics;
using UnityEngine.Splines;

namespace PCG.Grammar.Editors
{
	internal sealed class GrammarArc
	{
		private const int Samples = 64;
		private readonly SplineSnapshot _source;
		private readonly DistanceToInterpolation[][] _tables;
		private readonly CancellationToken _ct;
		internal readonly List<float> Breaks = new() { 0f };
		internal float Length => _source.Length;

		public GrammarArc(SplineSnapshot source, float cornerAngle, CancellationToken ct)
		{
			_source = source;
			_ct = ct;
			_tables = new DistanceToInterpolation[source.CurveCount][];
			for (int i = 0; i < source.CurveCount; i++)
			{
				ct.ThrowIfCancellationRequested();
				var curve = source.Curves[i];
				var table = new DistanceToInterpolation[Samples + 1];
				float3 previousPosition = curve.P0;
				float distance = 0;
				for (int j = 1; j <= Samples; j++)
				{
					float t = (float)j / Samples;
					var position = CurveUtility.EvaluatePosition(curve, t);
					distance += math.distance(previousPosition, position);
					table[j] = new DistanceToInterpolation { T = t, Distance = distance };
					previousPosition = position;
				}
				_tables[i] = table;
				if (i == 0 || cornerAngle >= 180 || source.PrefixLengths[i] <= Breaks[Breaks.Count - 1])
				{
					continue;
				}
				var previous = source.Curves[i - 1];
				var incoming = math.normalizesafe(previous.P3 - previous.P2, previous.P3 - previous.P0);
				var outgoing = math.normalizesafe(curve.P1 - curve.P0, curve.P3 - curve.P0);
				if (GrammarSplineFrame.Angle(incoming, outgoing) > cornerAngle)
				{
					Breaks.Add(source.PrefixLengths[i]);
				}
			}
			Breaks.Add(source.Length);
		}

		private int CurveAt(float distance)
		{
			int lo = 0;
			int hi = _source.CurveCount;
			while (lo + 1 < hi)
			{
				int mid = (lo + hi) / 2;
				if (_source.PrefixLengths[mid] <= distance)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
				}
			}
			return lo;
		}

		private float Parameter(int curve, float distance)
		{
			float length = _source.CurveLengths[curve];
			if (length <= 0)
			{
				return 0;
			}
			var table = _tables[curve];
			float t = math.saturate((distance - _source.PrefixLengths[curve]) / length);
			return CurveUtility.GetDistanceToInterpolation(table, t * table[Samples].Distance);
		}

		public float3 Position(float distance)
		{
			int curve = CurveAt(distance);
			return CurveUtility.EvaluatePosition(_source.Curves[curve], Parameter(curve, distance));
		}

		public float3 Up(float distance)
		{
			int curve = CurveAt(distance);
			var a = _source.Knots[curve].Rotation;
			var b = _source.Knots[(curve + 1) % _source.Knots.Length].Rotation;
			return math.mul(math.slerp(a, b, Parameter(curve, distance)), math.up());
		}

		public bool Next(float start, float limit, float chord, float tolerance, out float next)
		{
			next = start;
			if (start >= limit)
			{
				return false;
			}
			var origin = Position(start);
			float low = start;
			int curve = CurveAt(start);
			while (curve < _source.CurveCount)
			{
				_ct.ThrowIfCancellationRequested();
				var table = _tables[curve];
				float curveLength = _source.CurveLengths[curve];
				float prefix = _source.PrefixLengths[curve];
				float scale = table[Samples].Distance > 0 ? curveLength / table[Samples].Distance : 0;
				for (int i = 1; i <= Samples; i++)
				{
					float high = math.min(limit, i == Samples ? prefix + curveLength : prefix + table[i].Distance * scale);
					if (high <= low)
					{
						continue;
					}
					float length = math.distance(origin, Position(high));
					if (length >= chord)
					{
						for (int step = 0; step < 24; step++)
						{
							float mid = (high + low) * 0.5f;
							if (mid <= low || mid >= high)
							{
								break;
							}
							if (math.distance(origin, Position(mid)) < chord)
							{
								low = mid;
							}
							else
							{
								high = mid;
							}
						}
						next = high;
						return math.abs(math.distance(origin, Position(next)) - chord) <= tolerance;
					}
					if (high >= limit)
					{
						next = limit;
						return length > 0 && chord - length <= tolerance;
					}
					low = high;
				}
				curve++;
			}
			return false;
		}
	}
}
