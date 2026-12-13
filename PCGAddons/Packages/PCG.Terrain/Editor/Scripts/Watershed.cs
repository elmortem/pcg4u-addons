using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class Watershed
	{
		private readonly WatershedGrid _g;
		private readonly PcgTerrainWork _work;
		private readonly float[] _nearest;
		private readonly int[] _segment;

		public Watershed(WatershedGrid grid, PcgTerrainWork work)
		{
			_g = grid;
			_work = work;
			_nearest = new float[grid.Height.Length];
			_segment = new int[grid.Height.Length];
		}

		private static float Step(float a, float b, float x)
		{
			float t = Mathf.Clamp01((x - a) / (b - a));
			return t * t * (3 - 2 * t);
		}

		public void Erode(RiverReach[] rivers, RiverReach[] old, float depth, float bank, float bend,
			float infill, RockField rock, float scale, float abrasion, float rain, float catchment, float sediment)
		{
			if (!(bank > 0 && depth > 0 && scale > 0 && abrasion >= 0 && rain >= 0 && catchment > 0)
				|| !(infill >= 0 && infill <= 1 && sediment >= 0 && sediment <= 1 && bend >= 0 && bend <= 1)
				|| !float.IsFinite(bank + depth + scale + abrasion + rain + catchment))
			{
				throw new ArgumentException("Check the finite channel dimensions, rain, rock scale and sediment parameters.");
			}
			var before = (float[])_g.Height.Clone();
			var work = _work;
			for (int i = 0; i < before.Length; i++)
			{
				work.Step();
				if (!float.IsFinite(before[i]))
				{
					throw new ArgumentException("The terrain contains non-finite heights.");
				}
				if (rock == null)
				{
					continue;
				}
				float u = (_g.Origin.x + i % _g.N * _g.Dx) / scale;
				float v = (_g.Origin.z + i / _g.N * _g.Dz) / scale;
				float warp = rock.Sample(.24f * u + .13f * v, -.18f * u + .29f * v) - .5f;
				float h = rock.Sample(u * .45f - .18f * v + .23f * warp, v * .45f + .18f * u)
					+ .6f * rock.Sample(.84f * v - .32f * u, .86f * u + .22f * v + warp * .17f);
				_g.Hardness[i] = Step(.13f, .87f, h * .5f + .2f * (warp + .5f));
			}
			var erosion = new Runoff(_g);
			Array.Clear(_g.Change, 0, _g.Change.Length);
			if (rock != null)
			{
				erosion.Smooth(_g.Hardness, scale * .047f, work);
				if (rivers.Length > 0 || old.Length > 0)
				{
					for (int i = 0; i < before.Length; i++)
					{
						work.Step();
						_g.Change[i] = .5f - _g.Hardness[i];
					}
					erosion.Smooth(_g.Change, Mathf.Max(scale * .09f, bank * .08f), work);
				}
			}
			var water = _g.Stone;
			Array.Fill(water, float.NegativeInfinity);
			Cut(old, true, depth, bank, bend, infill, water, before);
			Cut(rivers, false, depth, bank, bend, infill, water, before);
			var ground = _g.Height;
			var baseHeight = _nearest;
			bool weather = rain > 0 || rock != null && abrasion > 0;
			if (weather)
			{
				Array.Copy(ground, baseHeight, ground.Length);
			}
			if (rock != null && abrasion > 0)
			{
				for (int i = 0; i < ground.Length; i++)
				{
					work.Step();
					float slope = _g.Slope(i % _g.N, i / _g.N);
					float exposure = Step(.19f, .88f, slope);
					_g.Change[i] = exposure * (1 - _g.Hardness[i]);
				}
				erosion.Smooth(_g.Change, scale * .07f, work);
				for (int i = 0; i < ground.Length; i++)
				{
					work.Step();
					ground[i] -= abrasion * _g.Change[i] * (1 - _g.River[i]);
				}
			}
			if (rain > 0)
			{
				erosion.Apply(rain, catchment, sediment, work);
			}
			if (weather)
			{
				erosion.Resolve(baseHeight, water, work);
			}
			for (int i = 0; i < ground.Length; i++)
			{
				work.Step();
				float slope = _g.Slope(i % _g.N, i / _g.N);
				float stone = Step(.31f, 1.04f, slope) * (.78f + .26f * _g.Hardness[i]);
				_g.Stone[i] = Mathf.Clamp01(stone + .24f * Step(.16f, .8f, slope) * _g.Hardness[i] - .32f * _g.Silt[i]);
				_g.Change[i] = Mathf.Abs(ground[i] - before[i]) > .00001f ? 1 : 0;
			}
		}

		private void Cut(RiverReach[] reaches, bool abandoned, float depth, float bank, float bias, float fill, float[] waterLevel, float[] original)
		{
			if (reaches.Length == 0)
			{
				return;
			}
			int n = _g.N;
			var work = _work;
			Array.Fill(_nearest, float.PositiveInfinity);
			var touched = new List<int>();
			for (int j = 0; j < reaches.Length; j++)
			{
				work.Step();
				var r = reaches[j];
				if (j > 0 && (r.Path < 0 || reaches[j - 1].Path != r.Path))
				{
					ApplyPath();
				}
				Vector3 a = r.Start - _g.Origin;
				Vector3 b = r.End - _g.Origin;
				float dx = b.x - a.x;
				float dz = b.z - a.z;
				float length2 = dx * dx + dz * dz;
				if (length2 < .000001f)
				{
					continue;
				}
				float radius = Mathf.Max(Mathf.Max(r.Radius, r.EndRadius), RiverReach.MinimumRadius(r.End - r.Start, _g.Dx, _g.Dz));
				float pad = radius + Mathf.Max(bank * 1.38f, BankLimit(radius));
				int left = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - pad) / _g.Dx));
				int right = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + pad) / _g.Dx));
				int bottom = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, b.z) - pad) / _g.Dz));
				int top = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.z, b.z) + pad) / _g.Dz));
				for (int z = bottom; z <= top; z++)
				{
					float v = z * _g.Dz - a.z;
					for (int x = left; x <= right; x++)
					{
						work.Step();
						float u = x * _g.Dx - a.x;
						float t = Mathf.Clamp01((u * dx + v * dz) / length2);
						float px = u - t * dx;
						float pz = v - t * dz;
						float d = px * px + pz * pz;
						int i = z * n + x;
						if (d < _nearest[i])
						{
							if (float.IsPositiveInfinity(_nearest[i]))
							{
								touched.Add(i);
							}
							_nearest[i] = d;
							_segment[i] = j;
						}
					}
				}
			}
			ApplyPath();

			float BankLimit(float radius) => Mathf.Max(Mathf.Max(bank * 3, radius * 5), depth * 8);

			void ApplyPath()
			{
				foreach (int index in touched)
				{
					work.Step();
					Apply(index);
					_nearest[index] = float.PositiveInfinity;
				}
				touched.Clear();
			}

			void Apply(int i)
			{
				var r = reaches[_segment[i]];
				Vector3 a = r.Start - _g.Origin;
				var dir = r.End - r.Start;
				float x = i % n * _g.Dx - a.x;
				float z = i / n * _g.Dz - a.z;
				float t = Mathf.Clamp01((x * dir.x + z * dir.z) / (dir.x * dir.x + dir.z * dir.z));
				float turn = bias * r.Bend * Mathf.Sign(dir.x * z - dir.z * x);
				float radius = Mathf.LerpUnclamped(r.Radius, r.EndRadius, t);
				float hardness = _g.Hardness[i];
				float distance = Mathf.Sqrt(_nearest[i]);
				radius *= (abandoned ? .74f : 1f) * (1 - .114f * hardness);
				radius = Mathf.Max(radius, RiverReach.MinimumRadius(dir, _g.Dx, _g.Dz));
				float spread = bank * (1 - .46f * Mathf.Clamp01(-turn)) * (1 + .74f * _g.Change[i]);
				float water = r.Start.y + dir.y * t;
				float relief = Mathf.Max(0, original[i] - water);
				float transition = Mathf.Min(BankLimit(radius), relief * 1.875f);
				spread = Mathf.Max(spread, transition);
				float u = distance / radius;
				float edge = 1 - Step(radius, radius + spread, distance);
				if (edge <= 0)
				{
					return;
				}
				float inner = Mathf.Clamp01(turn) * Step(.15f, .83f, u);
				float bed = (1 - Step(.26f, 1.04f, u)) * (1 - .58f * inner);
				float bar = inner * (1 - Step(.85f, 1.28f, u));
				float seat = water - depth * bed * (abandoned ? 1 - fill : 1) + depth * .17f * bar;
				float value = Mathf.LerpUnclamped(original[i], seat, edge);
				if (!abandoned && (value < _g.Height[i] || value == _g.Height[i] &&
					(water < waterLevel[i] || float.IsNegativeInfinity(waterLevel[i]))))
				{
					waterLevel[i] = water;
				}
				_g.Height[i] = Mathf.Min(_g.Height[i], value);
				float margin = Step(.5f, .97f, u) * (1 - Step(1, 1.58f, u));
				float channel = 1 - Step(.94f, 1.34f, u);
				_g.Gravel[i] = Mathf.Max(_g.Gravel[i], Mathf.Clamp01((.82f * channel + bar + margin * .42f) * edge));
				_g.Silt[i] = Mathf.Max(_g.Silt[i], edge * Mathf.Max(margin * (.67f - .45f * hardness), abandoned ? fill * channel : 0));
				if (!abandoned)
				{
					_g.River[i] = Mathf.Max(_g.River[i], channel);
				}
			}
		}
	}
}
