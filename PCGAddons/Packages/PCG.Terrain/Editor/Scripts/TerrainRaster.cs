using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class TerrainRaster
	{
		public const int BandRows = 32;
		public readonly PcgTerrainGrid Grid;
		public readonly RectInt Window;
		public readonly float[] Mask;
		public readonly float[] Meters;
		public int BandCount => (Window.height + BandRows - 1) / BandRows;

		private readonly IReadOnlyList<TerrainBrush> _brushes;
		private readonly RectInt[] _windows;
		private readonly float _falloff;
		private readonly float _reach;
		private readonly TerrainGrading _grading;
		private readonly int _resolution;
		private readonly float _offset;
		private readonly float[] _profile;
		private readonly bool _add;

		public TerrainRaster(PcgTerrainGrid grid, int resolution, IReadOnlyList<TerrainBrush> brushes,
			float falloff, float offset, PcgTerrainHeightMode mode, float[] profile, bool whole, PcgTerrainWork work, TerrainGrading grading = null)
		{
			if (!float.IsFinite(falloff) || falloff < 0 || !float.IsFinite(offset))
			{
				throw new ArgumentException("Use a finite height offset and a nonnegative falloff.");
			}
			Grid = grid;
			_falloff = falloff;
			_grading = grading;
			_resolution = resolution;
			_reach = grading?.Reach(falloff) ?? falloff;
			_offset = offset;
			_profile = profile;
			_add = mode == PcgTerrainHeightMode.Add;
			_brushes = brushes;
			_windows = new RectInt[brushes.Count];
			var min = new Vector2Int(resolution, resolution);
			var max = Vector2Int.zero;
			for (int i = 0; i < brushes.Count; i++)
			{
				work.Step();
				var bounds = brushes[i].Window(grid, resolution, _reach);
				_windows[i] = bounds;
				if (bounds.width == 0 || bounds.height == 0)
				{
					continue;
				}
				min = Vector2Int.Min(min, bounds.min);
				max = Vector2Int.Max(max, bounds.max);
			}
			if (whole)
			{
				Window = new RectInt(0, 0, resolution, resolution);
			}
			else if (min.x < max.x && min.y < max.y)
			{
				Window = new RectInt(min, max - min);
			}
			Mask = new float[PcgTerrainMath.Area(Window)];
			Meters = grid.CellCentered ? Array.Empty<float>() : new float[Mask.Length];
		}

		public void PaintBand(int band, PcgTerrainWork work)
		{
			int start = Window.y + band * BandRows;
			int end = Math.Min(Window.yMax, start + BandRows);
			var distances = new float[(end - start) * Window.width];
			var edges = _reach > _falloff ? new float[distances.Length] : null;
			for (int i = 0; i < _brushes.Count; i++)
			{
				work.Step();
				var brush = _brushes[i];
				var rect = _windows[i];
				var a = brush.A;
				var span = brush.B - a;
				float length2 = span.x * span.x + span.z * span.z;
				for (int z = Math.Max(start, rect.y); z < Math.Min(end, rect.yMax); z++)
				{
					float dz = (float)(Grid.WorldZ(z) - a.z);
					for (int x = rect.x; x < rect.xMax; x++)
					{
						work.Step();
						float dx = (float)(Grid.WorldX(x) - a.x);
						float t = length2 > 0 ? Math.Clamp((dx * span.x + dz * span.z) / length2, 0, 1) : 0;
						float radius = brush.RadiusA + (brush.RadiusB - brush.RadiusA) * t;
						float sx = dx - span.x * t;
						float sz = dz - span.z * t;
						float distance = MathF.Sqrt(sx * sx + sz * sz);
						float weight = Feather(distance - radius, _reach);
						int index = (z - Window.y) * Window.width + x - Window.x;
						int local = (z - start) * Window.width + x - Window.x;
						if (weight <= 0 || weight < Mask[index] || weight == Mask[index] && distance >= distances[local])
						{
							continue;
						}
						distances[local] = distance;
						if (edges != null)
						{
							edges[local] = distance - radius;
						}
						Mask[index] = weight;
						if (Meters.Length > 0)
						{
							float side = span.x * dz - span.z * dx < 0 ? -distance : distance;
							float profile = Profile(radius > 0 ? side / radius : 0);
							Meters[index] = (_add ? 0 : a.y + span.y * t) + _offset + profile;
						}
					}
				}
			}
			if (edges != null)
			{
				for (int z = start; z < end; z++)
				{
					for (int x = Window.x; x < Window.xMax; x++)
					{
						work.Step();
						int local = (z - start) * Window.width + x - Window.x;
						if (edges[local] > 0)
						{
							int index = (z - Window.y) * Window.width + x - Window.x;
							float width = _grading.Width(x, z, Meters[index], _add, _falloff);
							Mask[index] = Feather(edges[local], width);
						}
					}
				}
			}
			_grading?.Protect(this, _resolution, start, end, work);
		}

		public void SlopeBand(int band, float[,] heights, Vector3 size, Vector2 degrees, float feather, PcgTerrainWork work)
		{
			if (!(degrees.x >= 0 && degrees.y <= 90 && degrees.x <= degrees.y && feather >= 0 && float.IsFinite(feather)))
			{
				throw new ArgumentException("Use an increasing slope interval in [0,90] and a nonnegative feather.");
			}
			int max = heights.GetLength(0) - 1;
			int end = Math.Min(Window.height, (band + 1) * BandRows);
			for (int z = band * BandRows; z < end; z++)
			{
				float v = (z + 0.5f) * max / Window.height;
				int iz = Math.Min((int)v, max - 1);
				for (int x = 0; x < Window.width; x++)
				{
					work.Step();
					float u = (x + 0.5f) * max / Window.width;
					int ix = Math.Min((int)u, max - 1);
					float h00 = heights[iz, ix];
					float h10 = heights[iz, ix + 1];
					float h01 = heights[iz + 1, ix];
					float h11 = heights[iz + 1, ix + 1];
					float d = h11 - h10 - h01 + h00;
					float dx = (h10 - h00 + (v - iz) * d) * max * size.y / size.x;
					float dz = (h01 - h00 + (u - ix) * d) * max * size.y / size.z;
					float angle = MathF.Atan(MathF.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
					Mask[z * Window.width + x] = Feather(Math.Max(degrees.x - angle, angle - degrees.y), feather);
				}
			}
		}

		private float Profile(float side)
		{
			if (_profile.Length == 0)
			{
				return 0;
			}
			float n = Math.Clamp((side + 1) * 0.5f, 0, 1) * (_profile.Length - 1);
			int index = Math.Min((int)n, _profile.Length - 2);
			return _profile[index] + (_profile[index + 1] - _profile[index]) * (n - index);
		}

		internal static float Feather(float distance, float width)
		{
			if (distance <= 0)
			{
				return 1;
			}
			if (distance >= width)
			{
				return 0;
			}
			float t = distance / width;
			return 1f - t * t * (3f - 2f * t);
		}
	}
}
