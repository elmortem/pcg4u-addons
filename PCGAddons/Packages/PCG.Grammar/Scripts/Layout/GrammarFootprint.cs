using System;
using System.Collections.Generic;
using PCG.Polygons;
using PCG.Polygons.City;
using Unity.Mathematics;

namespace PCG.Grammar
{
	public sealed class GrammarFootprint
	{
		private readonly float2[] _outline;
		private readonly float _rotation;
		private readonly float _setback;
		private readonly int[] _gables;

		public GrammarFootprint(float2[] outline, float2 scale, float2 offset, float rotation, float setback, int[] gables)
		{
			if (setback < 0 || !math.all(math.isfinite(new float4(scale, offset))) || !math.isfinite(rotation) || !math.isfinite(setback))
			{
				throw new ArgumentException("Use finite dimensions and a non-negative setback.");
			}
			if (outline != null)
			{
				int count = outline.Length;
				if (count > 1 && math.all(outline[0] == outline[count - 1]))
				{
					count--;
				}
				if (count < 3)
				{
					throw new ArgumentException("Supply at least three outline vertices.");
				}
				_outline = new float2[count];
				for (int i = 0; i < count; i++)
				{
					_outline[i] = outline[i] * scale + offset;
					if (!math.all(math.isfinite(_outline[i])))
					{
						throw new ArgumentException("The outline contains a non-finite point.");
					}
				}
				if (math.abs(SignedArea(_outline)) < 1e-6)
				{
					throw new ArgumentException("The outline needs a non-zero area.");
				}
			}
			_rotation = math.radians(rotation);
			_setback = setback;
			_gables = gables;
		}

		public List<Polygon2D> Build(Polygon2D lot, int index, RegionSet roads)
		{
			var inward = new float2(math.sin(_rotation), math.cos(_rotation));
			float2 center = default;
			List<Polygon2D> pieces = null;
			if (lot != null)
			{
				var settings = new LotFrontageSettings { MaxRoadDistance = float.MaxValue };
				if (roads != null && roads.Count > 0 && LotFrontage.TryCompute(lot, index, roads, settings, out var front))
				{
					float angle = math.radians(front.AngleDegrees);
					inward = -new float2(math.sin(angle), math.cos(angle));
				}
				lot.GetBounds(out var min, out var max);
				center = (min + max) * 0.5f;
				pieces = _setback > 0 ? PolygonClipper.Inflate(new[] { lot }, -_setback) : new List<Polygon2D> { lot.Clone() };
			}
			if (_outline != null)
			{
				var ring = new float2[_outline.Length];
				var right = new float2(inward.y, -inward.x);
				for (int i = 0; i < ring.Length; i++)
				{
					ring[i] = center + right * _outline[i].x + inward * _outline[i].y;
				}
				var mask = new List<Polygon2D> { new() { Outer = ring } };
				pieces = pieces == null ? mask : PolygonClipper.Intersection(pieces, mask);
			}
			if (pieces == null)
			{
				throw new ArgumentException("Supply a lot or outline.");
			}
			foreach (var polygon in pieces)
			{
				var ring = polygon.Outer;
				int selected = -1;
				float winding = SignedArea(ring) > 0 ? 1 : -1;
				float best = float.NegativeInfinity;
				float distance = float.PositiveInfinity;
				for (int i = 0; i < ring.Length; i++)
				{
					var a = ring[i];
					var b = ring[(i + 1) % ring.Length];
					var tangent = math.normalizesafe(b - a);
					float score = math.dot(inward, new float2(-tangent.y, tangent.x)) * winding;
					float depth = math.dot((a + b) * 0.5f, inward);
					if (score > best + 1e-5f || math.abs(score - best) < 1e-5f && depth < distance)
					{
						selected = i;
						best = score;
						distance = depth;
					}
				}
				for (int i = 0; i < ring.Length; i++)
				{
					polygon.SetEdge("frontage", i, i == selected);
					if (_gables.Length > 0 || !polygon.EdgeAttributes.HasColumn("gable"))
					{
						polygon.SetEdge("gable", i, Array.IndexOf(_gables, i) >= 0);
					}
				}
			}
			return pieces;
		}

		private static double SignedArea(float2[] ring)
		{
			double area = 0;
			for (int i = 0; i < ring.Length; i++)
			{
				var a = ring[i];
				var b = ring[(i + 1) % ring.Length];
				area += (double)a.x * b.y - (double)b.x * a.y;
			}
			return area * 0.5;
		}
	}
}
