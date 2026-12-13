using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Attributes;
using PCG.Collections;
using PCG.Points;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine.Splines;

namespace PCG.Splines.Tools
{
	internal sealed class PathSampling
	{
		public readonly string Context;
		public readonly string Name;
		public readonly PcgElement Source;
		public readonly List<PathInterval> Intervals = new();
		private readonly int _index;
		private readonly int _row;
		private readonly PcgAttributeSet _attributes;
		private readonly Spline _spline;
		private readonly bool _closed;
		private readonly float _length;
		private readonly List<float> _arcs = new();
		private (float3 Position, float3 Tangent, float3 Up, float Width, float Time)[] _frames;

		public PathSampling(string context, PcgElement source, int row, int index, string key, string name)
		{
			Context = context;
			Source = source;
			_index = index;
			_row = row;
			var set = (PcgSplineSet)source.Data;
			_attributes = set.Attributes;
			if (!string.IsNullOrWhiteSpace(key))
			{
				if (!_attributes.TryGetColumnType(key, out var type) || type != PcgAttributeType.String)
				{
					throw new ArgumentException($"{context} Path Key requires a String column '{key}'.");
				}
				name = _attributes.GetManaged<string>(key, row);
			}
			if (string.IsNullOrWhiteSpace(name))
			{
				throw new ArgumentException($"{context} Path name cannot be empty.");
			}
			Name = name;
			_spline = set[row];
			_length = _spline == null || _spline.Count < 2 ? 0 : _spline.GetLength();
			if (!math.isfinite(_length) || _length <= 0)
			{
				throw new ArgumentException($"{context} Path '{name}' must have a finite positive length.");
			}
			_closed = _spline.Closed;
		}

		public void Plan(float step, CancellationToken ct)
		{
			double spacing = (double)step / _length;
			if (spacing < 1.0 / 16777216)
			{
				throw new ArgumentException($"{Context} Step is too small for distinct Float arc fractions.");
			}
			int regular = 1;
			foreach (var interval in Intervals)
			{
				ct.ThrowIfCancellationRequested();
				interval.StartIndex = _arcs.Count;
				_arcs.Add(interval.Begin);
				while ((float)(regular * spacing) < interval.End)
				{
					ct.ThrowIfCancellationRequested();
					float arc = (float)(regular++ * spacing);
					if (arc > interval.Begin)
					{
						_arcs.Add(arc);
					}
				}
			}
			if (!_closed)
			{
				_arcs.Add(1);
			}
			_frames = new (float3, float3, float3, float, float)[_arcs.Count];
		}

		public async UniTask Snapshot(OperationScope scope, PathProgress progress, float defaultWidth, CancellationToken ct)
		{
			for (int i = 0; i < _arcs.Count; i++)
			{
				float t = _arcs[i];
				if (!_spline.Evaluate(t, out var position, out var tangent, out var up) || !math.all(math.isfinite(position)))
				{
					throw new ArgumentException($"{Context} Invalid position at arc {t}.");
				}
				if (math.lengthsq(tangent) < 1e-12f)
				{
					float before = t - 0.0001f;
					float after = t + 0.0001f;
					float3 a = _spline.EvaluatePosition(_closed ? math.frac(before) : math.max(0, before));
					float3 b = _spline.EvaluatePosition(_closed ? math.frac(after) : math.min(1, after));
					tangent = b - a;
				}
				float width = SplineWidthUtility.Evaluate(_spline, t, defaultWidth);
				_frames[i] = (position, tangent, up, width, progress.Time(t));
				await scope.Step(ct: ct);
			}
		}

		public void Fill(PcgPointCloud samples, CancellationToken ct)
		{
			float3 previous = math.up();
			int interval = 0;
			for (int i = 0; i < _frames.Length; i++)
			{
				ct.ThrowIfCancellationRequested();
				if (interval + 1 < Intervals.Count && Intervals[interval + 1].StartIndex == i)
				{
					interval++;
				}
				var frame = _frames[i];
				float3 tangent = math.normalizesafe(frame.Tangent);
				if (!math.all(math.isfinite(tangent)) || math.lengthsq(tangent) < 0.5f)
				{
					throw new ArgumentException($"{Context} Degenerate tangent on '{Name}' at arc {_arcs[i]}.");
				}
				if (frame.Width <= 0 || !math.isfinite(frame.Width))
				{
					throw new ArgumentException($"{Context} Expected a positive width at arc {_arcs[i]}.");
				}
				var up = math.normalizesafe(frame.Up - tangent * math.dot(frame.Up, tangent));
				if (!math.all(math.isfinite(up)) || math.lengthsq(up) < 0.5f)
				{
					var axis = math.abs(tangent.y) < 0.9f ? math.up() : math.right();
					var fallback = math.normalize(axis - tangent * math.dot(axis, tangent));
					up = math.normalizesafe(previous - tangent * math.dot(previous, tangent), fallback);
				}
				if (i > 0 && math.dot(previous, up) < 0)
				{
					up = -up;
				}
				previous = up;
				AngleUtility.FromQuaternion(quaternion.LookRotationSafe(tangent, up), out var normal, out var angle);
				samples.Points.Add(new PointData
				{
					Position = frame.Position,
					Angle = angle,
					Normal = normal,
					Scale = frame.Width,
					Density = 1
				});
				samples.Attributes.AppendRow(_attributes, _row);
				Describe(samples.Attributes, i, i, Intervals[interval].Segment, tangent, up);
			}
		}

		private void Describe(PcgAttributeSet table, int row, int index, int segment, float3 tangent, float3 up)
		{
			var frame = _frames[index];
			table.SetManaged("path", row, Name);
			table.Set("segment", row, segment);
			table.Set("arc01", row, _arcs[index]);
			table.Set("timeSeconds", row, frame.Time);
			table.Set("tangent", row, tangent);
			table.Set("up", row, up);
			table.Set(SplineAttributes.SplineIndex, row, _index);
			table.Set(SplineAttributes.SplineT, row, _arcs[index]);
			table.Set(SplineAttributes.SplineDistance, row, _arcs[index] * _length);
			table.Set(SplineAttributes.SplineWidth, row, frame.Width);
			table.Set(SplineAttributes.Closed, row, _closed);
		}

		public void Collect(PcgPointCloud samples, PcgAttributeSet segments, PcgPointCloud markers, float finish, CancellationToken ct)
		{
			for (int i = 0; i < Intervals.Count; i++)
			{
				ct.ThrowIfCancellationRequested();
				var interval = Intervals[i];
				int next = i + 1 < Intervals.Count ? Intervals[i + 1].StartIndex : _frames.Length;
				int row = segments.AddRow();
				segments.SetManaged("path", row, Name);
				segments.Set("segment", row, interval.Segment);
				segments.Set("begin", row, interval.Begin);
				segments.Set("end", row, interval.End);
				segments.Set("beginTime", row, _frames[interval.StartIndex].Time);
				segments.Set("endTime", row, next == _frames.Length ? finish : _frames[next].Time);
				segments.Set(SplineAttributes.SplineIndex, row, _index);
				segments.Set(SplineAttributes.Closed, row, _closed);
				segments.Set("startIndex", row, interval.StartIndex);
				segments.Set("endIndex", row, next < _frames.Length ? next : _closed ? 0 : _frames.Length - 1);
				Marker(samples, markers, interval.StartIndex, interval.Segment, false);
			}
			if (!_closed)
			{
				Marker(samples, markers, _frames.Length - 1, Intervals[^1].Segment, true);
			}
		}

		private void Marker(PcgPointCloud samples, PcgPointCloud markers, int index, int segment, bool last)
		{
			int row = markers.Count;
			markers.Add(samples[index]);
			Describe(markers.Attributes, row, index, segment, samples.Attributes.Get<float3>("tangent", index), samples.Attributes.Get<float3>("up", index));
			markers.Attributes.Set("isEnd", row, last);
		}
	}
}
