using System.Collections.Generic;
using Clipper2ZLib;
using PCG.Points;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

namespace PCG.Geometry.Examples
{
	internal sealed class StreetGardens
	{
		private readonly StreetPlan _plan;
		private readonly Dictionary<int2, List<float2>> _plants = new();

		public StreetGardens(StreetPlan plan)
		{
			_plan = plan;
		}

		public void Plant(Paths64 areas, PcgPointCloud sites, int first)
		{
			var settings = _plan.Settings;
			if (settings.TreeModel >= 0 && sites.Count > first)
			{
				var models = sites.Attributes.GetColumn<int>("model").Values;
				for (int i = first; i < sites.Count; i++)
				{
					_plan.Work.Step();
					if (models[i] == settings.TreeModel)
					{
						Reserve(sites[i].Position.xz);
					}
				}
			}
			var candidates = new List<(float2 Position, float Yaw, float Scale, uint Key)>();
			foreach (var path in StreetShape.Offset(areas, -2.1f))
			{
				var a = StreetShape.Position(path[^1]);
				foreach (var vertex in path)
				{
					_plan.Work.Step();
					var b = StreetShape.Position(vertex);
					float length = math.distance(a, b);
					if (length > 8)
					{
						var axis = (b - a) / length;
						float yaw = math.degrees(math.atan2(axis.y, -axis.x));
						int count = (int)math.ceil(length / 15);
						for (int k = 0; k < count; k++)
						{
							_plan.Work.Step();
							var seed = math.hash(new int4((int2)math.round(a * 10), k, settings.Seed));
							var rng = new Random(seed | 1u);
							var p = math.lerp(a, b, (k + rng.NextFloat(.27f, .73f)) / count);
							if (_plan.City.OpenVerge(p, settings))
							{
								candidates.Add((p, yaw + rng.NextFloat(-8, 8), rng.NextFloat(.75f, 1), rng.NextUInt()));
							}
						}
					}
					a = b;
				}
			}
			candidates.Sort((a, b) => a.Key.CompareTo(b.Key));
			int remaining = 600;
			foreach (var candidate in candidates)
			{
				_plan.Work.Step();
				if (!Available(candidate.Position))
				{
					continue;
				}
				_plan.Add(settings.ShrubModel, candidate.Position, StreetShape.Paving, candidate.Yaw, candidate.Scale);
				Reserve(candidate.Position);
				if (--remaining == 0)
				{
					return;
				}
			}
		}

		private bool Available(float2 p)
		{
			var cell = (int2)math.floor(p / 4);
			for (int x = -1; x <= 1; x++)
			{
				for (int z = -1; z <= 1; z++)
				{
					if (_plants.TryGetValue(cell + new int2(x, z), out var row))
					{
						foreach (var other in row)
						{
							if (math.distancesq(p, other) < 16)
							{
								return false;
							}
						}
					}
				}
			}
			return true;
		}

		private void Reserve(float2 p)
		{
			var key = (int2)math.floor(p / 4);
			if (!_plants.TryGetValue(key, out var row))
			{
				row = new List<float2>();
				_plants.Add(key, row);
			}
			row.Add(p);
		}
	}
}
