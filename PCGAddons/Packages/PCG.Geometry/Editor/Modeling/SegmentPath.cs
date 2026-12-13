using System;
using PCG.Points;
using PCG.Splines;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	internal sealed class SegmentPath
	{
		private readonly SweepTransport _frames;
		private readonly SegmentSettings _settings;
		private readonly double _start;

		public double[] Stations => _frames.Distance;
		public double Length { get; }
		public bool Closed { get; }

		private SegmentPath(SweepTransport frames, SegmentSettings settings, bool closed)
		{
			_frames = frames;
			_settings = settings;
			_start = settings.StartTrim;
			Length = frames.Distance[^1] - settings.EndTrim - _start;
			Closed = closed && _start == 0 && settings.EndTrim == 0;
		}

		public static SegmentPath Create(SplineSnapshot spline, SegmentSettings settings, GeometryWork work)
		{
			var path = new PcgPointCloud();
			double error = Math.Min(.006, settings.MaxStep * .025);
			foreach (var curve in spline.Curves)
			{
				Append(curve.P0);
				Sample(curve.P0, curve.P1, curve.P2, curve.P3, 0);
			}
			if (path.Count < 2)
			{
				return null;
			}
			if (spline.Closed)
			{
				if (path.Count < 4)
				{
					throw new ArgumentException("Use three distinct points or a curved path for a closed spline.");
				}
				var loop = new PcgPointCloud();
				for (int i = 0; i < path.Count - 1; i++)
				{
					work.Step();
					loop.Add(path[i]);
				}
				path = loop;
			}
			var up = settings.Up.normalized;
			Vector3 direction = (Vector3)(path[1].Position - path[0].Position);
			if (spline.Closed)
			{
				Vector3 previous = (Vector3)(path[0].Position - path[path.Count - 1].Position);
				direction = direction.normalized + previous.normalized;
			}
			if (Vector3.Cross(up, direction.normalized).sqrMagnitude < 1e-8f)
			{
				up = Math.Abs(direction.normalized.z) < .8f ? Vector3.forward : Vector3.right;
			}
			var frames = new SweepTransport(path, up, spline.Closed, settings.Miter, false, settings.Roll, 0, work);
			return new SegmentPath(frames, settings, spline.Closed);

			void Append(Vector3 point)
			{
				work.Step();
				if (!math.isfinite(point.sqrMagnitude))
				{
					throw new ArgumentException("A spline coordinate is not finite.");
				}
				if (path.Count == 0 || ((Vector3)path[path.Count - 1].Position - point).sqrMagnitude > 1e-10f)
				{
					GeometryWork.CheckSize(path.Count + 1L, 0);
					path.Add(new PointData { Position = point, Normal = math.up(), Scale = 1, Density = 1 });
				}
			}

			void Sample(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int depth)
			{
				work.Step();
				var chord = d - a;
				float length = chord.magnitude;
				double excess = (a - b).magnitude + (b - c).magnitude + (c - d).magnitude - length;
				double deviation = Math.Max(Vector3.Cross(chord, b - a).magnitude, Vector3.Cross(chord, c - a).magnitude);
				if (!math.isfinite(excess) || !math.isfinite(deviation))
				{
					throw new ArgumentException("Check the spline knot handles.");
				}
				if (depth >= 20 || excess <= error && deviation <= error * length)
				{
					Append(d);
					return;
				}
				var ab = (a + b) * .5f;
				var bc = (b + c) * .5f;
				var cd = (c + d) * .5f;
				var left = (ab + bc) * .5f;
				var right = (bc + cd) * .5f;
				var mid = (left + right) * .5f;
				Sample(a, ab, left, mid, depth + 1);
				Sample(mid, right, cd, d, depth + 1);
			}
		}

		public void Axes(double distance, double used, out Vector3 center, out Vector3 across, out Vector3 vertical)
		{
			double station = Math.Min(_frames.Distance[^1], distance + _start);
			if (Closed && distance == Length)
			{
				station = 0;
			}
			int index = Array.BinarySearch(_frames.Distance, station);
			if (index < 0)
			{
				index = ~index - 1;
			}
			index = Math.Clamp(index, 0, _frames.Distance.Length - 2);
			int next = (index + 1) % _frames.Positions.Length;
			double from = _frames.Distance[index];
			float fraction = (float)((station - from) / (_frames.Distance[index + 1] - from));
			center = Vector3.Lerp(_frames.Positions[index], _frames.Positions[next], fraction);
			var x = Vector3.Lerp(_frames.X[index], _frames.X[next], fraction);
			var y = Vector3.Lerp(_frames.Y[index], _frames.Y[next], fraction);
			var section = _settings.At(station == 0 ? 0 : distance / used);
			float angle = section.z * Mathf.Deg2Rad;
			float cos = Mathf.Cos(angle);
			float sin = Mathf.Sin(angle);
			var right = x * cos + y * sin;
			var up = y * cos - x * sin;
			center += right * _settings.Offset.x + up * _settings.Offset.y;
			across = right * (_settings.Scale.x * section.x);
			vertical = up * (_settings.Scale.y * section.y);
		}
	}
}
