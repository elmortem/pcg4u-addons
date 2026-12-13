using System.Collections.Generic;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

namespace PCG.Geometry.Examples
{
	internal sealed class StreetParking
	{
		private readonly StreetPlan _plan;
		private readonly Dictionary<int2, List<(float2 A, float2 B)>> _lanes = new();
		private readonly Dictionary<int2, List<float2>> _parked = new();

		public StreetParking(StreetPlan plan)
		{
			_plan = plan;
			var settings = plan.Settings;
			if (settings.Parking <= 0 || settings.Traffic <= 0 || settings.Width < 15.5f || settings.Cars.Count == 0)
			{
				return;
			}
			foreach (var route in plan.Routes)
			{
				var knots = route.Knots;
				for (int i = 0; i < knots.Length; i++)
				{
					plan.Work.Step();
					var a = knots[i];
					var b = knots[(i + 1) % knots.Length];
					if (math.min(a.y, b.y) > 3)
					{
						continue;
					}
					int n = math.max(1, (int)math.ceil(math.distance(a, b) / 16));
					for (int j = 0; j < n; j++)
					{
						plan.Work.Step();
						var first = math.lerp(a.xz, b.xz, j / (float)n);
						var last = math.lerp(a.xz, b.xz, (j + 1) / (float)n);
						var key = Cell((first + last) * .5f);
						if (!_lanes.TryGetValue(key, out var list))
						{
							list = new List<(float2 A, float2 B)>();
							_lanes.Add(key, list);
						}
						list.Add((first, last));
					}
				}
			}
		}

		public bool TryPark(float2 curb, float2 forward, float2 towardRoad)
		{
			if (_lanes.Count == 0)
			{
				return false;
			}
			var p = curb + towardRoad * 1.24f;
			var settings = _plan.Settings;
			var rng = new Random(math.hash(new int3((int2)math.round(curb * 10), settings.Seed)) | 1u);
			float edge = math.smoothstep(0, _plan.City.Falloff * 1.5f, math.distance(_plan.City.Downtown, p));
			float density = settings.Parking * settings.Traffic * math.lerp(1, .35f, edge);
			if (rng.NextFloat() >= density || !_plan.City.Clear(p, 9) || !Clear(p, forward, towardRoad))
			{
				return false;
			}
			var key = Cell(p);
			if (!_parked.TryGetValue(key, out var row))
			{
				row = new List<float2>();
				_parked.Add(key, row);
			}
			row.Add(p);
			int id = settings.Cars[rng.NextInt(settings.Cars.Count)];
			_plan.Add(id, p, 0, math.degrees(math.atan2(forward.x, forward.y)));
			for (int sign = -1; sign <= 1; sign += 2)
			{
				var corner = p + towardRoad * 1.32f + forward * (sign * 3.4f);
				_plan.Surface.Paint(corner - towardRoad * .32f, towardRoad * .32f, forward * .05f);
				_plan.Surface.Paint(corner - forward * (.32f * sign), forward * .32f, towardRoad * .05f);
			}
			return true;
		}

		private bool Clear(float2 center, float2 forward, float2 normal)
		{
			var cell = Cell(center);
			bool besideLane = false;
			for (int x = -1; x <= 1; x++)
			{
				for (int z = -1; z <= 1; z++)
				{
					var key = cell + new int2(x, z);
					if (_parked.TryGetValue(key, out var row))
					{
						foreach (var point in row)
						{
							if (math.distancesq(center, point) < 64)
							{
								return false;
							}
						}
					}
					if (!_lanes.TryGetValue(key, out var segments))
					{
						continue;
					}
					foreach (var segment in segments)
					{
						_plan.Work.Step();
						var d = segment.B - segment.A;
						float t = math.dot(center - segment.A, d) / math.max(math.lengthsq(d), .00001f);
						var v = segment.A - center + d * math.saturate(t);
						if (math.lengthsq(v) > 42)
						{
							continue;
						}
						if (math.abs(math.dot(forward, math.normalizesafe(d))) < .997f ||
							math.abs(math.dot(v, normal)) < 2.55f)
						{
							return false;
						}
						besideLane |= t >= 0 && t <= 1 && math.dot(v, normal) > 0 && math.dot(d, forward) > 0;
					}
				}
			}
			return besideLane;
		}

		private static int2 Cell(float2 p)
		{
			return (int2)math.floor(p / 16);
		}
	}
}
