using System;
using System.Collections.Generic;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Terrain
{
	internal sealed class BiomeScatter
	{
		private const int BandSize = 1024;
		private readonly float[,] _heights;
		private readonly bool[,] _surface;
		private readonly float[,,] _paint;
		private readonly float3 _origin;
		private readonly float3 _size;
		private readonly float2 _step;
		private readonly float2 _sun;
		private readonly uint _seed;
		private readonly float _spacing;
		private readonly float _level;
		private readonly float _falloff;
		private readonly float _patchSize;
		private readonly float _strength;
		private readonly float _cell;
		private readonly PcgPointCloud _candidates;
		private readonly BiomeRule[] _rules;
		private readonly int[] _layers;
		private readonly BiomeProposal[] _proposals;
		private readonly int _width;

		public BiomeWater Water { get; }
		public int Bands => (_proposals.Length + BandSize - 1) / BandSize;

		public BiomeScatter(TerrainData terrain, Vector3 offset, PcgPointCloud candidates, BiomeRule[] rules,
			int seed, float spacing, float waterLevel, float heightFalloff, float distance, float bearing, float patchSize, float strength)
		{
			if (!(spacing > 0 && heightFalloff > 0 && distance >= 0 && patchSize > 0 && strength >= 0 && strength <= 1)
				|| !math.all(math.isfinite((float3)offset)) || !math.all(math.isfinite(new float4(spacing, waterLevel, heightFalloff, distance)))
				|| !math.all(math.isfinite(new float2(bearing, patchSize))))
			{
				throw new ArgumentException("Check the biome offset, spacing, moisture, sunlight and group settings.");
			}
			_origin = offset;
			_size = terrain.size;
			_step = _size.xz / (terrain.heightmapResolution - 1);
			_seed = (uint)seed;
			_spacing = spacing;
			_level = waterLevel;
			_falloff = heightFalloff;
			_patchSize = patchSize;
			_strength = strength;
			_cell = spacing;
			math.sincos(math.radians(bearing % 360), out float x, out float z);
			_sun = new float2(x, z);
			_candidates = candidates;
			_rules = rules;
			var layers = terrain.terrainLayers;
			bool paint = false;
			_layers = new int[rules.Length];
			for (int i = 0; i < rules.Length; i++)
			{
				var rule = rules[i];
				Validate(rule);
				_layers[i] = -1;
				if (rule.Layer != null)
				{
					_layers[i] = Array.IndexOf(layers, rule.Layer);
					if (_layers[i] < 0)
					{
						throw new ArgumentException($"Terrain does not contain the layer for biome rule {i + 1}.");
					}
					paint = true;
					_rules[i].Layer = null;
				}
				_cell = math.max(_cell, rule.Radius * 2);
			}
			double width = Math.Ceiling((double)_size.x / spacing);
			double count = candidates?.Count ?? width * Math.Ceiling((double)_size.z / spacing);
			if (count > 4_000_000 || math.any(_size.xz <= 0) || math.any(_size.xz / _cell > 1e9f)
				|| math.any((math.abs(_origin.xz) + _size.xz) / patchSize > 1e9f))
			{
				throw new ArgumentException("Increase Spacing or Patch Size, or split the terrain into smaller tiles. Use at most 4,000,000 candidates.");
			}
			_width = candidates == null ? (int)width : 0;
			_proposals = new BiomeProposal[(int)count];
			_heights = terrain.GetHeights(0, 0, terrain.heightmapResolution, terrain.heightmapResolution);
			_surface = terrain.GetHoles(0, 0, terrain.holesResolution, terrain.holesResolution);
			if (paint)
			{
				_paint = terrain.GetAlphamaps(0, 0, terrain.alphamapWidth, terrain.alphamapHeight);
			}
			if (distance > 0)
			{
				Water = new BiomeWater(_heights, _step, (waterLevel - _origin.y) / _size.y, distance);
			}
		}

		private static void Validate(BiomeRule rule)
		{
			if (!Valid(rule.Height) || !Valid(rule.Slope, 0, 90) || !Valid(rule.Moisture, 0, 1)
				|| !Valid(rule.Exposure, -1, 1) || !Valid(rule.Scale, 0) || rule.Scale.x == 0 && rule.Scale.y != 0
				|| rule.MaxCount < 0 || rule.Weight < 0 || rule.Radius < 0 || !(rule.Grouping >= 0 && rule.Grouping <= 1)
				|| !math.all(math.isfinite(new float4(rule.Weight, rule.Radius, rule.YawOffset, rule.RootOffset))))
			{
				throw new ArgumentException($"Check ranges, scale, count, weight and radius on model {rule.ModelId}.");
			}

			static bool Valid(Vector2 r, float min = float.MinValue, float max = float.MaxValue)
			{
				return r.x >= min && r.x <= r.y && r.y <= max;
			}
		}

		private static float Unit(uint key, uint salt)
		{
			return (math.hash(new uint2(key, salt)) >> 8) * (1f / 16777216f);
		}

		private static bool Accept(float value, Vector2 range)
		{
			return range.x == 0 && range.y == 0 || value >= range.x && value <= range.y;
		}

		private uint Group(float2 position, float2[] centers, uint[] ids, ref int2 previous, out float density)
		{
			float2 q = position / _patchSize;
			int2 cell = (int2)math.floor(q);
			if (math.any(previous != cell))
			{
				previous = cell;
				int i = 0;
				for (int z = -1; z <= 1; z++)
				{
					for (int x = -1; x <= 1; x++)
					{
						int2 p = cell + new int2(x, z);
						uint id = math.hash(new uint3((uint)p.x, (uint)p.y, _seed));
						ids[i] = id;
						centers[i++] = (float2)p + .23f + new float2(Unit(id, 11), Unit(id, 17)) * .54f;
					}
				}
			}
			uint group = 0;
			float d = float.PositiveInfinity;
			for (int i = 0; i < centers.Length; i++)
			{
				float u = centers[i].x - q.x;
				float v = centers[i].y - q.y;
				float r = u * u + v * v;
				if (r < d)
				{
					d = r;
					group = ids[i];
				}
			}
			density = 1 - math.smoothstep(.005f, .38f, d);
			return group;
		}

		private float Paint(float2 uv, int layer)
		{
			float2 last = new float2(_paint.GetLength(1) - 1, _paint.GetLength(0) - 1);
			float2 p = math.clamp(uv * (last + 1) - .5f, 0, last);
			int2 cell = math.min((int2)p, (int2)last - 1);
			float2 t = p - cell;
			float a = math.lerp(_paint[cell.y, cell.x, layer], _paint[cell.y, cell.x + 1, layer], t.x);
			float b = math.lerp(_paint[cell.y + 1, cell.x, layer], _paint[cell.y + 1, cell.x + 1, layer], t.x);
			return math.lerp(a, b, t.y);
		}

		public void Propose(int band, PcgTerrainWork work)
		{
			int end = math.min((band + 1) * BandSize, _proposals.Length);
			var weights = new double[_rules.Length];
			var centers = new float2[9];
			var ids = new uint[9];
			var previous = new int2(int.MinValue, int.MinValue);
			for (int i = band * BandSize; i < end; i++)
			{
				work.Step();
				float2 p;
				float scale = 1;
				float density = 1;
				float yaw = 0;
				uint key;
				if (_candidates == null)
				{
					int2 site = new int2(i % _width, i / _width);
					key = math.hash(new uint3((uint)site.x, (uint)site.y, _seed));
					p = ((float2)site + new float2(Unit(key, 1), Unit(key, 2))) * _spacing;
				}
				else
				{
					var candidate = _candidates[i];
					p = candidate.Position.xz - _origin.xz;
					density = math.saturate(candidate.Density);
					scale = candidate.Scale;
					yaw = candidate.Angle;
					if (!math.all(math.isfinite(new float4(p, scale, yaw))) || !math.isfinite(candidate.Density))
					{
						throw new ArgumentException("Use finite candidate positions, density, scale and angle.");
					}
					key = math.hash(new uint3(math.asuint(candidate.Position.xz), _seed));
				}
				if (density <= 0 || math.any(p < 0) || math.any(p > _size.xz))
				{
					continue;
				}
				float2 uv = p / _size.xz;
				int last = _heights.GetLength(0) - 1;
				float2 coord = uv * last;
				int2 cell = math.min((int2)coord, last - 1);
				if (!_surface[cell.y, cell.x])
				{
					continue;
				}
				float2 t = coord - cell;
				float h = _heights[cell.y, cell.x];
				float dx = _heights[cell.y, cell.x + 1] - h;
				float dz = _heights[cell.y + 1, cell.x] - h;
				float cross = _heights[cell.y + 1, cell.x + 1] - h - dx - dz;
				float y = _origin.y + _size.y * (h + dx * t.x + dz * t.y + cross * t.x * t.y);
				float2 gradient = (new float2(dx, dz) + t.yx * cross) * _size.y / _step;
				float3 normal = math.normalize(new float3(-gradient.x, 1, -gradient.y));
				float slope = math.degrees(math.atan(math.length(gradient)));
				float exposure = math.clamp(math.dot(normal.xz, _sun), -1, 1);
				float moisture = 1 - math.smoothstep(0, _falloff, y - _level);
				if (Water != null && y > _level)
				{
					moisture *= Water.Sample(cell, t);
				}
				uint group = Group(p + _origin.xz, centers, ids, ref previous, out float presence);
				double sum = 0;
				for (int j = 0; j < _rules.Length; j++)
				{
					work.Step();
					ref readonly var r = ref _rules[j];
					if (r.Weight > 0 && Accept(y, r.Height) && Accept(slope, r.Slope) && Accept(moisture, r.Moisture) && Accept(exposure, r.Exposure))
					{
						float local = presence * 2 * Unit(group, (uint)r.ModelId);
						float mask = _layers[j] < 0 ? 1 : Paint(uv, _layers[j]);
						sum += (double)r.Weight * mask * math.lerp(1, local, _strength * r.Grouping);
					}
					weights[j] = sum;
				}
				double roll = Unit(key, 3) * Math.Max(sum, 1) / density;
				if (roll >= sum)
				{
					continue;
				}
				int index = 0;
				while (weights[index] <= roll)
				{
					index++;
				}
				var rule = _rules[index];
				yaw += 360 * Unit(key, 4);
				if (rule.AlignToSlope)
				{
					yaw = slope > .001f ? math.degrees(math.atan2(normal.x, normal.z)) : _candidates == null ? 0 : _candidates[i].Angle;
				}
				float factor = rule.Scale.y == 0 ? 1 : math.lerp(rule.Scale.x, rule.Scale.y, Unit(key, 5));
				var point = new PointData
				{
					Position = new float3(p.x + _origin.x, y + rule.RootOffset, p.y + _origin.z),
					Normal = rule.UseSurfaceNormal ? normal : math.up(),
					Density = density,
					Scale = factor * scale,
					Angle = yaw + rule.YawOffset
				};
				if (!math.all(math.isfinite(point.Position)) || !math.isfinite(point.Scale) || !math.isfinite(point.Angle))
				{
					throw new ArgumentException("Reduce the scale, angle or offset of the biome rules.");
				}
				_proposals[i] = new BiomeProposal
				{
					Key = math.hash(new uint2(key, 6)), Rule = index + 1, Point = point, Group = (int)group,
					Exposure = exposure, Slope = slope, Moisture = moisture, WaterHeight = y - _level
				};
			}
		}

		public void Select(PcgPointCloud output, PcgTerrainWork work)
		{
			var next = new int[_proposals.Length];
			var heads = new int[4096];
			for (int i = 0; i < _proposals.Length; i++)
			{
				work.Step();
				var proposal = _proposals[i];
				if (proposal.Rule != 0)
				{
					int key = (int)(proposal.Key & 4095);
					next[i] = heads[key];
					heads[key] = i + 1;
				}
			}
			var counts = new int[_rules.Length];
			int pending = 0;
			foreach (var rule in _rules)
			{
				if (rule.Weight > 0)
				{
					pending++;
				}
			}
			var cells = new Dictionary<int2, int>();
			var ids = output.Attributes.EnsureColumn<int>("model").Values;
			var groups = output.Attributes.EnsureColumn<int>("group").Values;
			var yaws = output.Attributes.EnsureColumn<float>("yaw").Values;
			var slopes = output.Attributes.EnsureColumn<float>("slope").Values;
			var exposures = output.Attributes.EnsureColumn<float>("exposure").Values;
			var moistures = output.Attributes.EnsureColumn<float>("moisture").Values;
			var heights = output.Attributes.EnsureColumn<float>("waterHeight").Values;
			foreach (int first in heads)
			{
				int index = first;
				while (index != 0)
				{
					work.Step();
					int row = index - 1;
					index = next[row];
					var value = _proposals[row];
					int id = value.Rule - 1;
					var rule = _rules[id];
					if (rule.MaxCount > 0 && counts[id] >= rule.MaxCount)
					{
						continue;
					}
					float2 p = value.Point.Position.xz;
					int2 cell = (int2)math.floor((p - _origin.xz) / _cell);
					if (!Available(cell, p, rule.Radius))
					{
						continue;
					}
					cells.TryGetValue(cell, out int previous);
					next[row] = previous;
					cells[cell] = row + 1;
					counts[id]++;
					int n = output.Count;
					if (_candidates == null)
					{
						output.Add(value.Point);
					}
					else
					{
						output.AppendFrom(_candidates, row, value.Point);
					}
					ids[n] = rule.ModelId;
					groups[n] = value.Group;
					yaws[n] = value.Point.Angle;
					slopes[n] = value.Slope;
					exposures[n] = value.Exposure;
					moistures[n] = value.Moisture;
					heights[n] = value.WaterHeight;
					if (counts[id] == rule.MaxCount && --pending == 0)
					{
						return;
					}
				}
			}

			bool Available(int2 cell, float2 p, float radius)
			{
				for (int z = -1; z <= 1; z++)
				{
					for (int x = -1; x <= 1; x++)
					{
						cells.TryGetValue(cell + new int2(x, z), out int other);
						while (other != 0)
						{
							work.Step();
							var q = _proposals[other - 1];
							float distance = math.max(_spacing, radius + _rules[q.Rule - 1].Radius);
							if (math.distancesq(p, q.Point.Position.xz) < distance * distance)
							{
								return false;
							}
							other = next[other - 1];
						}
					}
				}
				return true;
			}
		}
	}
}
