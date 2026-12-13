using System;
using Clipper2ZLib;
using PCG.Polygons;
using PCG.Polygons.City;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

namespace PCG.Geometry.Examples
{
	internal sealed class StreetParcels
	{
		private readonly StreetPlan _plan;
		private readonly StreetNetworkNode _settings;
		private int _candidates;

		public StreetParcels(StreetPlan plan)
		{
			_plan = plan;
			_settings = plan.Settings;
		}

		public void Subdivide(Paths64 inset)
		{
			foreach (var block in StreetShape.Islands(inset))
			{
				_plan.Work.Step();
				var outer = block[0];
				var edge = new float2(1, 0);
				for (int i = 0; i < outer.Count; i++)
				{
					_plan.Work.Step();
					var v = StreetShape.Position(outer[(i + 1) % outer.Count]) - StreetShape.Position(outer[i]);
					if (math.lengthsq(v) > math.lengthsq(edge))
					{
						edge = v;
					}
				}
				var dir = math.normalize(edge);
				var normal = new float2(-dir.y, dir.x);
				var min = new float2(float.MaxValue);
				var max = new float2(float.MinValue);
				foreach (var p in outer)
				{
					var v = StreetShape.Position(p);
					var local = new float2(math.dot(v, dir), math.dot(v, normal));
					min = math.min(min, local);
					max = math.max(max, local);
				}
				var span = max - min;
				var tiles = math.max(new int2(1), (int2)math.round(span / _settings.LotSize));
				if (_candidates + (long)tiles.x * tiles.y > 8192)
				{
					throw new ArgumentException("Increase Lot Size or reduce the district. Limit the candidate grid to 8192 parcels.");
				}
				_candidates += tiles.x * tiles.y;
				var step = span / tiles;
				for (int x = 0; x < tiles.x; x++)
				{
					for (int z = 0; z < tiles.y; z++)
					{
						_plan.Work.Step();
						var c = min + step * new float2(x + .5f, z + .5f);
						var cell = StreetShape.Rectangle(dir * c.x + normal * c.y, dir * step.x * .5f, normal * step.y * .5f);
						var pieces = StreetShape.Intersection(block, new Paths64 { cell });
						foreach (var lot in StreetShape.Islands(pieces))
						{
							Place(lot, dir, normal);
						}
					}
				}
			}
		}

		private void Place(Paths64 lot, float2 dir, float2 normal)
		{
			float area = (float)(Math.Abs(Clipper.Area(lot)) / (StreetShape.Units * StreetShape.Units));
			if (area < 4)
			{
				return;
			}
			var polygon = StreetShape.Polygon(lot);
			int row = _plan.Lots.AddRegion(polygon);
			_plan.Lots.Attributes.Set(CityAttributes.LotId, row, row);
			_plan.Lots.Attributes.Set(CityAttributes.LotArea, row, area);
			float minimum = _settings.Footprint * _settings.BuildingScale.x + 2 * _settings.Setback;
			if (_settings.Buildings.Count > 0 && area >= minimum * minimum && Fit(polygon, dir, normal, minimum, out var center, out float size))
			{
				var key = (int2)math.round(center * 10);
				var rng = new Random(math.hash(new int3(key, _settings.Seed)) | 1u);
				var choices = _settings.Buildings;
				float edge = 1;
				if (_settings.WholeCity && _settings.DowntownBuildings.Count > 0)
				{
					edge = math.smoothstep(0, _plan.City.Falloff, math.distance(_plan.City.Downtown, center));
					if (rng.NextFloat() >= edge)
					{
						choices = _settings.DowntownBuildings;
					}
				}
				int model = choices[rng.NextInt(choices.Count)];
				float height = rng.NextFloat(_settings.HeightScale.x, _settings.HeightScale.y) * math.lerp(1.18f, 1, edge);
				float yaw = math.degrees(math.atan2(normal.x, normal.y)) + 90 * rng.NextInt(4);
				_plan.Add(model, center, StreetShape.Paving - .1f * size, yaw, size, height);
				_plan.Lots.Attributes.Set("model", row, model);
			}
			else
			{
				_plan.Lots.Attributes.Set("model", row, -1);
				var lawn = StreetShape.Offset(lot, -.4f);
				_plan.Surface.Grass(lawn);
				if (_settings.WholeCity && _settings.TreeModel >= 0)
				{
					Plant(lawn);
				}
			}
		}

		private void Plant(Paths64 lawn)
		{
			foreach (var bed in StreetShape.Islands(StreetShape.Offset(lawn, -4)))
			{
				var planting = StreetShape.Polygon(bed);
				planting.GetBounds(out var min, out var max);
				var start = (int2)math.floor(min / 13);
				var end = (int2)math.ceil(max / 13);
				for (int x = start.x; x < end.x; x++)
				{
					for (int z = start.y; z < end.y; z++)
					{
						_plan.Work.Step();
						var rng = new Random(math.hash(new int3(x, z, _settings.Seed)) | 1u);
						var p = new float2(x, z) * 13 + rng.NextFloat2(new float2(3.5f), new float2(9.5f));
						if (planting.Contains(p) && _plan.City.Clear(p, 6))
						{
							_plan.Add(_settings.TreeModel, p, StreetShape.Paving, rng.NextFloat(360), rng.NextFloat(.66f, 1.03f));
						}
					}
				}
			}
		}

		private bool Fit(Polygon2D lot, float2 x, float2 z, float minimum, out float2 center, out float scale)
		{
			lot.GetBounds(out var min, out var max);
			center = default;
			scale = 0;
			float maximum = _settings.Footprint * _settings.BuildingScale.y + 2 * _settings.Setback;
			for (int i = 0; i < 9; i++)
			{
				_plan.Work.Step();
				float2 anchor = math.lerp(min, max, .5f + (new float2(i % 3, i / 3) - 1) * .17f);
				if (!lot.Contains(anchor))
				{
					continue;
				}
				float radius = Radius(lot.Outer, anchor, maximum * .5f);
				foreach (var hole in lot.Holes)
				{
					radius = Radius(hole, anchor, radius);
				}
				if (radius * 2 < minimum)
				{
					continue;
				}
				float low = minimum;
				float high = maximum;
				for (int j = 0; j < 10; j++)
				{
					float mid = (low + high) * .5f;
					if (mid <= radius * 2)
					{
						low = mid;
					}
					else
					{
						high = mid;
					}
				}
				float size = (low - 2 * _settings.Setback) / _settings.Footprint;
				if (size > scale)
				{
					center = anchor;
					scale = size;
				}
			}
			return scale > 0;

			float Radius(float2[] ring, float2 anchor, float half)
			{
				var a = Local(ring[^1] - anchor);
				foreach (var vertex in ring)
				{
					_plan.Work.Step();
					var b = Local(vertex - anchor);
					var separation = math.max(math.min(a, b), -math.max(a, b));
					float edge = math.cmax(separation);
					if (edge < half)
					{
						var d = b - a;
						float divisor = math.abs(d.x) + math.abs(d.y);
						float diagonal = divisor > 0 ? math.abs(a.x * d.y - a.y * d.x) / divisor : 0;
						half = math.min(half, math.max(edge, diagonal));
					}
					a = b;
				}
				return half;
			}

			float2 Local(float2 p)
			{
				return new float2(math.dot(p, x), math.dot(p, z));
			}
		}
	}
}
