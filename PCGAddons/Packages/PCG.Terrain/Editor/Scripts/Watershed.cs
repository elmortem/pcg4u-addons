using System;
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
				float h = rock.Sample(u, v) * .69f + rock.Sample(.77f * v - .24f * u, .77f * u + .24f * v) * .31f;
				_g.Hardness[i] = Step(.14f, .84f, h);
			}
			Cut(old, true, depth, bank, bend, infill);
			Cut(rivers, false, depth, bank, bend, infill);
			if (rain > 0)
			{
				new Runoff(_g).Apply(rain, catchment, sediment, work);
			}
			for (int i = 0; i < before.Length; i++)
			{
				work.Step();
				float slope = _g.Slope(i % _g.N, i / _g.N);
				float amount = Step(.18f, .84f, slope) * (1 - _g.River[i]);
				float resistance = _g.Hardness[i];
				float cut = rock == null ? 0 : abrasion * (1 - resistance) * amount;
				_g.Stone[i] = Mathf.Clamp01(Step(.31f, .92f, slope) * (.86f + .26f * resistance)
					+ .35f * amount * resistance);
				_g.Change[i] = cut;
			}
			for (int i = 0; i < before.Length; i++)
			{
				work.Step();
				_g.Height[i] -= _g.Change[i];
				_g.Change[i] = Mathf.Abs(_g.Height[i] - before[i]) > .00001f ? 1 : 0;
			}
		}

		private void Cut(RiverReach[] reaches, bool abandoned, float depth, float bank, float bias, float fill)
		{
			if (reaches.Length == 0)
			{
				return;
			}
			int n = _g.N;
			var work = _work;
			Array.Fill(_nearest, float.PositiveInfinity);
			for (int j = 0; j < reaches.Length; j++)
			{
				work.Step();
				var r = reaches[j];
				Vector3 a = r.Start - _g.Origin;
				Vector3 b = r.End - _g.Origin;
				float dx = b.x - a.x;
				float dz = b.z - a.z;
				float length2 = dx * dx + dz * dz;
				if (length2 < .000001f)
				{
					continue;
				}
				float pad = Mathf.Max(r.Radius, r.EndRadius) * 1.15f + bank;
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
							_nearest[i] = d;
							_segment[i] = j;
						}
					}
				}
			}
			for (int i = 0; i < _nearest.Length; i++)
			{
				work.Step();
				if (float.IsPositiveInfinity(_nearest[i]))
				{
					continue;
				}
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
				float spread = bank * (1 - .46f * Mathf.Clamp01(-turn));
				float u = distance / radius;
				float edge = 1 - Step(radius, radius + spread, distance);
				if (edge <= 0)
				{
					continue;
				}
				float water = r.Start.y + dir.y * t;
				float inner = Mathf.Clamp01(turn) * Step(.15f, .83f, u);
				float bed = (1 - Step(.26f, 1.04f, u)) * (1 - .58f * inner);
				float bar = inner * (1 - Step(.85f, 1.28f, u));
				float seat = water - depth * bed * (abandoned ? 1 - fill : 1) + depth * .17f * bar;
				float bankHeight = Mathf.Clamp01((distance - radius) / spread);
				seat += Mathf.Max(0, _g.Height[i] - water) * bankHeight * (.26f + .15f * hardness);
				float value = Mathf.LerpUnclamped(_g.Height[i], seat, edge);
				_g.Height[i] = Mathf.Min(_g.Height[i], value);
				float margin = Step(.5f, .97f, u) * (1 - Step(1, 1.58f, u));
				float channel = 1 - Step(.94f, 1.34f, u);
				_g.Gravel[i] = Mathf.Max(_g.Gravel[i], Mathf.Clamp01((.82f * channel + bar + margin * .42f) * edge));
				_g.Silt[i] = Mathf.Max(_g.Silt[i], edge * Mathf.Max(margin * (.67f - .45f * hardness), abandoned ? fill * channel : 0));
				if (!abandoned)
				{
					_g.River[i] = channel;
				}
			}
		}
	}
}
