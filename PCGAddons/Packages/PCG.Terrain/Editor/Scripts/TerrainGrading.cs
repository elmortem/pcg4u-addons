using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class TerrainGrading
	{
		private readonly List<TerrainBrush> _water;
		private readonly float _blend;
		private readonly float _floodDistance;
		private readonly float _freeboard;
		private readonly float _slope;
		private readonly float _limit;
		private readonly float[,] _heights;
		private readonly float _origin;
		private readonly float _height;

		public TerrainGrading(List<TerrainBrush> water, float blend, float floodDistance, float freeboard,
			float slope, float limit, float[,] heights, float origin, float height)
		{
			if (!float.IsFinite(blend + floodDistance + freeboard + slope + limit) ||
				blend < 0 || floodDistance < 0 || freeboard < 0 || slope < 0 || limit < 0)
			{
				throw new ArgumentException("Use finite, nonnegative grading distances, slope and freeboard.");
			}
			_water = water;
			_blend = blend;
			_floodDistance = floodDistance;
			_freeboard = freeboard;
			_slope = slope;
			_limit = limit;
			_heights = heights;
			_origin = origin;
			_height = height;
		}

		public float Reach(float falloff)
		{
			return _slope > 0 && falloff > 0 ? Math.Max(falloff, _limit) : falloff;
		}

		public float Width(int x, int z, float target, bool add, float falloff)
		{
			if (_slope == 0 || falloff == 0 || _limit <= falloff)
			{
				return falloff;
			}
			float delta = add ? target : target - (_origin + _height * _heights[z, x]);
			return Math.Clamp(1.5f * Math.Abs(delta) / _slope, falloff, _limit);
		}

		public void FitSites(List<TerrainBrush> sites, float offset, PcgTerrainWork work)
		{
			for (int i = 0; i < sites.Count; i++)
			{
				var site = sites[i];
				var center = site.A;
				foreach (var river in _water)
				{
					work.Step();
					float distance = Shore(river, center.x, center.z, out float level);
					if (distance <= site.RadiusA + _floodDistance)
					{
						center.y = Math.Max(center.y, level + _freeboard - offset);
					}
				}
				sites[i] = new TerrainBrush(center, center, site.RadiusA, site.RadiusB);
			}
		}

		public void Protect(TerrainRaster raster, int resolution, int start, int end, PcgTerrainWork work)
		{
			if (_water.Count == 0)
			{
				return;
			}
			var window = raster.Window;
			var dry = new float[(end - start) * window.width];
			Array.Fill(dry, 1f);
			foreach (var river in _water)
			{
				work.Step();
				var rect = river.Window(raster.Grid, resolution, _blend);
				for (int z = Math.Max(start, rect.y); z < Math.Min(end, rect.yMax); z++)
				{
					for (int x = Math.Max(rect.x, window.x); x < Math.Min(rect.xMax, window.xMax); x++)
					{
						work.Step();
						int local = (z - start) * window.width + x - window.x;
						if (dry[local] == 0)
						{
							continue;
						}
						float d = Shore(river, (float)raster.Grid.WorldX(x), (float)raster.Grid.WorldZ(z), out _);
						float weight = 1 - TerrainRaster.Feather(d, _blend);
						dry[local] = Math.Min(dry[local], weight);
					}
				}
			}
			int first = (start - window.y) * window.width;
			for (int i = 0; i < dry.Length; i++)
			{
				work.Step();
				raster.Mask[first + i] *= dry[i];
			}
		}

		private static float Shore(TerrainBrush river, float x, float z, out float level)
		{
			var span = river.B - river.A;
			float dx = x - river.A.x;
			float dz = z - river.A.z;
			float length2 = span.x * span.x + span.z * span.z;
			float t = length2 > 0 ? Math.Clamp((dx * span.x + dz * span.z) / length2, 0, 1) : 0;
			level = river.A.y + span.y * t;
			dx -= span.x * t;
			dz -= span.z * t;
			return MathF.Sqrt(dx * dx + dz * dz) - (river.RadiusA + (river.RadiusB - river.RadiusA) * t);
		}
	}
}
