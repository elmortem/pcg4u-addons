using System;
using PCG.Points;
using PCG.Sweep;
using UnityEngine;

namespace PCG.Geometry
{
	public static class PointPathSweep
	{
		public static GeometryMesh Build(SweepProfile profile, PcgPointCloud path, Vector3 up, bool closed,
			bool caps, bool miter, bool pointScale, float roll, float twist, GeometryWork work)
		{
			if (profile == null || profile.Points.Length == 0 || path == null || path.Count == 0)
			{
				return new GeometryMesh();
			}
			if (path.Count < (closed ? 3 : 2))
			{
				throw new ArgumentException("Use at least two path points or three points for a closed path.");
			}
			var ring = SectionMath.Read(profile, work);
			int edges = profile.Closed ? ring.Length : ring.Length - 1;
			int segments = closed ? path.Count : path.Count - 1;
			bool capped = caps && !closed && profile.Closed;
			long quads = (long)edges * segments;
			GeometryWork.CheckSize(quads * 4 + (capped ? ring.Length * 2 : 0),
				quads * 2 + (capped ? (ring.Length - 2) * 2 : 0));
			var frame = new SweepTransport(path, up, closed, miter, pointScale, roll, twist, work);
			var u = new float[edges + 1];
			for (int i = 0; i < edges; i++)
			{
				work.Step();
				u[i + 1] = u[i] + Vector2.Distance(ring[i], ring[(i + 1) % ring.Length]);
			}
			var draft = new GeometryDraft(work);
			var a = new Vector3[ring.Length];
			var b = new Vector3[ring.Length];
			Section(0, a);
			if (capped)
			{
				draft.Cap(ring, 0, true, a);
			}
			int firstSide = draft.FaceCount;
			for (int i = 0; i < segments; i++)
			{
				Section((i + 1) % path.Count, b);
				for (int j = 0; j < edges; j++)
				{
					int k = (j + 1) % ring.Length;
					if (Vector3.Dot(b[j] - a[j], frame.Directions[i]) <= 0
						|| Vector3.Dot(b[k] - a[k], frame.Directions[i]) <= 0)
					{
						throw new ArgumentException($"The profile folds over at path segment {i}. Reduce the profile or soften the turn.");
					}
					draft.Quad(a[j], a[k], b[k], b[j], u[j], u[j + 1], (float)frame.Distance[i],
						(float)frame.Distance[i + 1], GeometrySurface.Side, !profile.Closed);
				}
				(a, b) = (b, a);
			}
			int afterSide = draft.FaceCount;
			if (capped)
			{
				draft.Cap(ring, 0, false, a);
			}
			var result = draft.Finish();
			var stations = result.Attributes.EnsureColumn<int>("pathSegment").Values;
			var sides = result.Attributes.EnsureColumn<int>("profileEdge").Values;
			for (int i = 0; i < result.Count; i++)
			{
				work.Step();
				bool side = i >= firstSide && i < afterSide;
				int quad = (i - firstSide) / 2;
				stations[i] = side ? quad / edges : -1;
				sides[i] = side ? quad % edges : -1;
			}
			return result;

			void Section(int index, Vector3[] points)
			{
				for (int i = 0; i < points.Length; i++)
				{
					work.Step();
					points[i] = frame.Positions[index] + frame.X[index] * ring[i].x + frame.Y[index] * ring[i].y;
				}
			}
		}
	}
}
