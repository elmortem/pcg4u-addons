using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Points;
using Unity.Mathematics;

namespace PCG.Grammar.Editors
{
	internal sealed class GrammarContourLayout
	{
		public readonly PcgPointCloud Segments = new();
		public readonly PcgPointCloud Corners = new();
		public readonly PcgPointCloud Incomplete = new();

		public GrammarContourLayout(GrammarRegion input, float offset, float height, float depth,
			float clearance, bool miter, bool holes, CancellationToken ct)
		{
			if (!math.all(math.isfinite(new float4(offset, height, depth, clearance))) || height < 0 || depth < 0 || clearance < 0)
			{
				throw new ArgumentException("Use finite settings and non-negative dimensions.");
			}
			float y = input.Set.PlaneY + offset;
			var polygon = input.Polygon;
			AddRing(polygon.Outer, 0, 0);
			if (holes)
			{
				for (int i = 0; i < polygon.Holes.Count; i++)
				{
					AddRing(polygon.Holes[i], i + 1, polygon.HoleEdgeOffset(i));
				}
			}

			void AddRing(float2[] points, int ringIndex, int edgeOffset)
			{
				var indices = new List<int>();
				double area = 0;
				for (int i = 0; i < points.Length; i++)
				{
					ct.ThrowIfCancellationRequested();
					var a = points[i];
					var b = points[(i + 1) % points.Length];
					if (!math.all(math.isfinite(a)))
					{
						throw new ArgumentException("A region contains a non-finite coordinate.");
					}
					if (math.lengthsq(b - a) > 1e-12f)
					{
						indices.Add(i);
						area += (double)a.x * b.y - (double)b.x * a.y;
					}
				}
				int count = indices.Count;
				if (count < 3 || Math.Abs(area) < 1e-10)
				{
					throw new ArgumentException("A region needs three distinct points and non-zero area.");
				}
				var directions = new float2[count];
				var turns = new float[count];
				var widths = new float[count];
				float winding = (area > 0 ? 1 : -1) * (ringIndex == 0 ? 1 : -1);
				for (int i = 0; i < count; i++)
				{
					directions[i] = math.normalize(points[indices[(i + 1) % count]] - points[indices[i]]);
				}
				for (int i = 0; i < count; i++)
				{
					var a = directions[(i + count - 1) % count];
					var b = directions[i];
					float turn = math.atan2(a.x * b.y - a.y * b.x, math.dot(a, b)) * winding;
					turns[i] = math.degrees(turn);
					widths[i] = miter ? math.max(clearance, depth * 0.5f * math.abs(math.tan(turn * 0.5f))) : clearance;
				}
				for (int i = 0; i < count; i++)
				{
					ct.ThrowIfCancellationRequested();
					int previous = (i + count - 1) % count;
					int next = (i + 1) % count;
					int edge = edgeOffset + indices[i];
					var a = points[indices[i]];
					var b = points[indices[next]];
					float length = math.distance(a, b);
					var tangent = directions[i];
					float available = length - widths[i] - widths[next];
					bool valid = available > 1e-6f;
					var center = (a + b + tangent * (valid ? widths[i] - widths[next] : 0)) * 0.5f;
					var direction = math.normalizesafe(directions[previous] + tangent, tangent);
					Write(Corners, a, direction, 2f * widths[i]);
					Write(valid ? Segments : Incomplete, center, tangent, valid ? available : length);

					void Write(PcgPointCloud cloud, float2 position, float2 axis, float span)
					{
						var point = GrammarSplineFrame.Point(new float3(position.x, y, position.y), Horizontal(axis), math.up(), GrammarAxis.X);
						int row = input.Append(cloud, point, new float3(span, height, depth), edge, true);
						var data = cloud.Attributes;
						data.Set("ringIndex", row, ringIndex);
						data.Set("isHole", row, ringIndex != 0);
						data.Set("segmentIndex", row, i);
						data.Set("prevSegment", row, previous);
						data.Set("nextSegment", row, next);
						data.Set("angleStart", row, math.abs(turns[i]));
						data.Set("angleEnd", row, math.abs(turns[next]));
						data.Set("turnStart", row, turns[i]);
						data.Set("turnEnd", row, turns[next]);
						data.Set("bendStart", row, turns[i] * winding);
						data.Set("bendEnd", row, turns[next] * winding);
						data.Set("clockwise", row, area < 0);
						data.Set("clearanceStart", row, widths[i]);
						data.Set("clearanceEnd", row, widths[next]);
						data.Set("tangentStart", row, Horizontal(tangent));
						data.Set("tangentEnd", row, Horizontal(tangent));
						data.Set("outward", row, Horizontal(new float2(axis.y, -axis.x) * winding));
					}
				}
			}
		}

		private static float3 Horizontal(float2 value)
		{
			return new float3(value.x, 0, value.y);
		}
	}
}
