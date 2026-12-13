using System.Collections.Generic;
using Clipper2ZLib;
using PCG.Points;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

namespace PCG.Geometry.Examples
{
	internal sealed class StreetPromenade
	{
		private readonly StreetPlan _plan;
		private readonly StreetNetworkNode _settings;
		private readonly List<Rect64> _bounds = new();
		private readonly Dictionary<int2, List<float2>> _occupied = new();
		private Random _random;
		private readonly StreetParking _parking;

		public StreetPromenade(StreetPlan plan)
		{
			_plan = plan;
			_parking = new StreetParking(plan);
			_settings = plan.Settings;
			_random = new Random(math.hash(new int2(_settings.Seed, 419)) | 1u);
		}

		public void Build(Paths64 blocks)
		{
			float inset = _settings.Sidewalk * .68f;
			var rings = new List<float2[]>();
			foreach (var path in StreetShape.Offset(blocks, -inset))
			{
				if (path.Count > 2 && Clipper.IsPositive(path) && Clipper.Area(path) > 100 * StreetShape.Units * StreetShape.Units)
				{
					rings.Add(StreetShape.Positions(path));
					_bounds.Add(Clipper.GetBounds(path));
				}
			}
			var linked = new bool[rings.Count];
			for (int i = 0; i < rings.Count; i++)
			{
				if (linked[i])
				{
					continue;
				}
				var a = rings[i];
				var path = new List<float3>();
				if (!Pair(i, rings, linked, path, inset))
				{
					foreach (var point in a)
					{
						path.Add(At(point));
					}
				}
				Walk(path);
			}
			foreach (var ring in rings)
			{
				Decorate(ring, inset);
			}
		}

		private bool Pair(int i, List<float2[]> rings, bool[] linked, List<float3> path, float inset)
		{
			var a = rings[i];
			float depth = math.min(1.8f, inset * .70f);
			for (int k = 0; k < a.Length; k++)
			{
				var axis = a[(k + 1) % a.Length] - a[k];
				if (math.lengthsq(axis) < 34 * 34)
				{
					continue;
				}
				var along = math.normalize(axis);
				var normal = new float2(along.y, -along.x);
				var p = a[k] + axis * .5f;
				var q = p + normal * (_settings.Width + inset * 2);
				if (!_plan.City.Clear(p, 20) || !_plan.City.Clear(q, 20))
				{
					continue;
				}
				var end = StreetShape.Point(q);
				for (int j = i + 1; j < rings.Count; j++)
				{
					var bounds = _bounds[j];
					if (linked[j] || end.X < bounds.left - 6 || end.X > bounds.right + 6 ||
						end.Y < bounds.top - 6 || end.Y > bounds.bottom + 6)
					{
						continue;
					}
					var b = rings[j];
					for (int m = 0; m < b.Length; m++)
					{
						_plan.Work.Step();
						var d = b[(m + 1) % b.Length] - b[m];
						float length = math.length(d);
						if (length < 24 || math.dot(d, along) > -.999999f * length)
						{
							continue;
						}
						float t = math.dot(q - b[m], d) / length;
						if (t < 10 || t > length - 10 || math.distancesq(q, b[m] + d * (t / length)) > .000036f)
						{
							continue;
						}
						linked[j] = true;
						_plan.CrossingEnds.Add(p);
						_plan.CrossingEnds.Add(q);
						var offset = along * .76f;
						Orbit(a, k, p, offset);
						Cross(p - offset, q - offset, normal);
						Orbit(b, m, q, -offset);
						Cross(q + offset, p + offset, -normal);
						var crossings = _plan.Crossings;
						int row = crossings.Count;
						var center = (p + q) * .5f;
						crossings.Add(new PointData
						{
							Position = new float3(center.x, 0, center.y),
							Angle = math.degrees(math.atan2(along.x, along.y)),
							Normal = math.up(),
							Scale = 1,
							Density = 1
						});
						crossings.Attributes.Set("width", row, _settings.Width);
						crossings.Attributes.Set("sidewalk", row, _settings.Sidewalk);
						crossings.Attributes.Set("paving", row, StreetShape.Paving);
						crossings.Attributes.Set("separate", row, _settings.SeparateMarkings ? 1 : 0);
						_plan.Surface.Zebra(p + normal * inset, normal, along, _settings.Width, depth, _settings.SeparateMarkings);
						return true;
					}
				}
			}
			return false;

			void Orbit(float2[] ring, int start, float2 center, float2 offset)
			{
				path.Add(At(center + offset));
				for (int n = 1; n <= ring.Length; n++)
				{
					path.Add(At(ring[(start + n) % ring.Length]));
				}
				path.Add(At(center - offset));
			}

			void Cross(float2 from, float2 to, float2 direction)
			{
				path.Add(At(from + direction * (inset - depth), .144f));
				path.Add(At(from + direction * inset, .012f));
				path.Add(At(to - direction * inset, .012f));
				path.Add(At(to - direction * (inset - depth), .144f));
			}
		}

		private void Walk(List<float3> path)
		{
			if (_settings.Walkers.Count == 0 && _settings.WalkerModel < 0)
			{
				return;
			}
			float length = 0;
			for (int i = 0; i < path.Count; i++)
			{
				length += math.distance(path[i], path[(i + 1) % path.Count]);
			}
			int count = (int)math.floor(length / _settings.WalkerSpacing);
			if (count == 0)
			{
				return;
			}
			int route = _plan.ExistingRouteCount + _plan.Routes.Count;
			_plan.Routes.Add((path.ToArray(), true));
			float start = _random.NextFloat(.1f, .9f);
			float station = 0;
			int segment = 0;
			for (int i = 0; i < count; i++)
			{
				_plan.Work.Step();
				float d = (i + start) * length / count;
				while (segment + 1 < path.Count)
				{
					float step = math.distance(path[segment], path[segment + 1]);
					if (station + step > d)
					{
						break;
					}
					segment++;
					station += step;
				}
				var dir = math.normalizesafe(path[(segment + 1) % path.Count] - path[segment]);
				var p = path[segment] + dir * (d - station);
				if (p.y < .14f || !_plan.City.Clear(p.xz, .5f))
				{
					continue;
				}
				int model = _settings.Walkers.Count > 0 ? _settings.Walkers[_random.NextInt(_settings.Walkers.Count)] : _settings.WalkerModel;
				_plan.Add(model, p.xz, p.y, math.degrees(math.atan2(dir.x, dir.z)), _random.NextFloat(.94f, 1.07f), 1, route, d);
			}
		}

		private void Decorate(float2[] ring, float inset)
		{
			for (int i = 0; i < ring.Length; i++)
			{
				var axis = ring[(i + 1) % ring.Length] - ring[i];
				float length = math.length(axis);
				if (length < 12)
				{
					continue;
				}
				var tangent = axis / length;
				var outward = new float2(tangent.y, -tangent.x);
				int n = math.max(1, (int)math.round(length / math.max(6, _settings.TreeSpacing * .60f)));
				int parked = 0;
				for (int j = 0; j < n; j++)
				{
					_plan.Work.Step();
					var p = ring[i] + axis * ((j + .5f) / n) + outward * (inset - 1.22f);
					if (!_plan.City.Clear(p, 7) || !Vacant(p))
					{
						continue;
					}
					int model = j switch
					{
						0 when _settings.SignModel >= 0 && length > 34 => math.abs(tangent.x) >= math.abs(tangent.y)
							? _settings.SignModel : _settings.BinModel,
						1 when _settings.LampModel >= 0 => _settings.LampModel,
						2 when _settings.ShelterModel >= 0 && length > 60 && _random.NextFloat() < .16f => _settings.ShelterModel,
						_ when _settings.BinModel >= 0 && j % 5 == 4 => _settings.BinModel,
						_ when _settings.LampModel >= 0 && j % 4 == 1 => _settings.LampModel,
						_ => _settings.TreeModel
					};
					if (j > 0 && j < n - 1 && parked < 2 && (model < 0 || model != _settings.ShelterModel) &&
						!_plan.NearCrossing(p, 9) && _parking.TryPark(p + outward * 1.22f, -tangent, outward))
					{
						parked++;
					}
					if (model >= 0 && inset >= (model == _settings.ShelterModel ? 2.6f : 2.2f))
					{
						bool tree = model == _settings.TreeModel;
						float yaw = tree ? _random.NextFloat(360f) : math.degrees(math.atan2(outward.x, outward.y));
						_plan.Add(model, p, StreetShape.Paving, yaw, tree ? _random.NextFloat(.68f, .96f) : 1);
					}
				}
			}
		}

		private bool Vacant(float2 point)
		{
			if (_plan.NearCrossing(point, 6))
			{
				return false;
			}
			var cell = (int2)math.floor(point / 6);
			for (int x = -1; x <= 1; x++)
			{
				for (int z = -1; z <= 1; z++)
				{
					if (_occupied.TryGetValue(cell + new int2(x, z), out var row))
					{
						foreach (var other in row)
						{
							if (math.distancesq(point, other) < 36)
							{
								return false;
							}
						}
					}
				}
			}
			if (!_occupied.TryGetValue(cell, out var bucket))
			{
				bucket = new List<float2>();
				_occupied.Add(cell, bucket);
			}
			bucket.Add(point);
			return true;
		}

		private static float3 At(float2 p, float height = StreetShape.Paving)
		{
			return new float3(p.x, height, p.y);
		}
	}
}
