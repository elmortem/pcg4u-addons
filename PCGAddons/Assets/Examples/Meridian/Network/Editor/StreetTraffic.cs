using System;
using System.Collections.Generic;
using Clipper2ZLib;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

namespace PCG.Geometry.Examples
{
	internal sealed class StreetTraffic
	{
		private readonly StreetPlan _plan;
		private readonly StreetNetworkNode _settings;
		private readonly List<float> _lengths = new();
		private Random _random;

		public StreetTraffic(StreetPlan plan)
		{
			_plan = plan;
			_settings = plan.Settings;
			_random = new Random(math.hash(new int2(_settings.Seed, 921)) | 1u);
		}

		public void AddLanes(StreetLine[] streets, Paths64 region)
		{
			float radius = _settings.Width * .25f;
			var area = StreetShape.Offset(region, -radius - 1.5f);
			var fragments = new Paths64();
			if (_settings.WholeCity)
			{
				area = StreetShape.Remove(area, _plan.City.Barriers);
			}
			foreach (var street in streets)
			{
				_plan.Work.Step();
				var axis = StreetShape.Path(street);
				if (axis.Count < 2)
				{
					continue;
				}
				if (street.Closed)
				{
					axis.Add(axis[0]);
				}
				var clip = new Clipper64();
				clip.AddOpenSubject(axis);
				clip.AddClip(area);
				var paths = new Paths64();
				if (!clip.Execute(ClipType.Intersection, FillRule.NonZero, new Paths64(), paths))
				{
					throw new ArgumentException("Cannot trim lanes to the selected district.");
				}
				if (street.Closed && paths.Count > 1)
				{
					int start = paths.FindIndex(p => p[0] == axis[0]);
					int end = paths.FindIndex(p => p[^1] == axis[0]);
					if (start >= 0 && end >= 0 && start != end)
					{
						paths[end].AddRange(paths[start]);
						paths.RemoveAt(start);
					}
				}
				foreach (var path in paths)
				{
					if (path.Count > 1)
					{
						fragments.Add(path);
					}
				}
			}
			if (_settings.WholeCity)
			{
				StreetJunctions.Connect(_plan, fragments);
				if (_plan.Feeder != null)
				{
					var lane = _plan.Feeder;
					float length = 0;
					for (int i = 0; i < lane.Length; i++)
					{
						length += math.distance(lane[i], lane[(i + 1) % lane.Length]);
					}
					_plan.Routes.Add((lane, true));
					_lengths.Add(length);
				}
			}
			foreach (var path in fragments)
			{
				AddCircuits(path, radius);
			}
			StreetCarSchedule.Place(_plan, _lengths, ref _random);
		}

		private void AddCircuits(Path64 path, float radius)
		{
			bool closed = path[0] == path[^1];
			var line = StreetShape.Positions(Clipper.StripDuplicates(path, closed));
			if (line.Length < 2)
			{
				return;
			}
			var forward = new Path64(line.Length);
			var reverse = new Path64(line.Length);
			for (int i = 0; i < line.Length; i++)
			{
				_plan.Work.Step();
				int prev = i == 0 ? closed ? line.Length - 1 : i : i - 1;
				int next = i + 1 == line.Length ? closed ? 0 : i : i + 1;
				var before = math.normalizesafe(line[i] - line[prev]);
				var after = math.normalizesafe(line[next] - line[i]);
				var direction = math.normalizesafe(before + after, after);
				var offset = new float2(direction.y, -direction.x) * radius;
				forward.Add(StreetShape.Point(line[i] + offset));
				reverse.Add(StreetShape.Point(line[i] - offset));
			}
			reverse.Reverse();
			if (closed)
			{
				Follow(reverse, 0, _settings.CarSpacing, false, false);
			}
			else
			{
				Turn(line[^1], line[^2]);
				forward.AddRange(reverse);
				Turn(line[0], line[1]);
			}
			Follow(forward, 0, _settings.CarSpacing, false, false);

			void Turn(float2 end, float2 previous)
			{
				var direction = math.normalize(end - previous);
				var right = new float2(direction.y, -direction.x);
				for (int i = 1; i < 18; i++)
				{
					float angle = i * math.PI / 18;
					var p = end + (right * math.cos(angle) + direction * math.sin(angle)) * radius;
					forward.Add(StreetShape.Point(p));
				}
			}
		}

		public void AddFootpaths(Paths64 blocks)
		{
			if (_settings.WholeCity)
			{
				new StreetPromenade(_plan).Build(blocks);
				return;
			}
			if (_settings.WalkerModel >= 0)
			{
				foreach (var ring in StreetShape.Offset(blocks, -_settings.Sidewalk * .68f))
				{
					Follow(ring, StreetShape.Paving, _settings.WalkerSpacing, true, false);
				}
			}
			if (_settings.TreeModel >= 0)
			{
				foreach (var ring in StreetShape.Offset(blocks, -_settings.Sidewalk * .25f))
				{
					Follow(ring, StreetShape.Paving, _settings.TreeSpacing, false, true);
				}
			}
		}

		private void Follow(Path64 input, float y, float spacing, bool walk, bool trees)
		{
			var samples = Clipper.StripDuplicates(input, true);
			var path = new Path64();
			for (int i = 0; i < samples.Count; i++)
			{
				path.Add(samples[i]);
				var a = StreetShape.Position(samples[i]);
				var b = StreetShape.Position(samples[(i + 1) % samples.Count]);
				int steps = (int)math.ceil(math.distance(a, b) / 8);
				for (int j = 1; j < steps; j++)
				{
					_plan.Work.Step();
					path.Add(StreetShape.Point(math.lerp(a, b, j / (float)steps)));
				}
			}
			if (path.Count < 3)
			{
				return;
			}
			var knots = new float3[path.Count];
			float length = 0;
			for (int i = 0; i < path.Count; i++)
			{
				_plan.Work.Step();
				var p = StreetShape.Position(path[i]);
				knots[i] = new float3(p.x, y, p.y);
				length += math.distance(p, StreetShape.Position(path[(i + 1) % path.Count]));
			}
			if (length < spacing || _settings.WholeCity && !walk && !trees && length < 84)
			{
				return;
			}
			int route = _plan.ExistingRouteCount + _plan.Routes.Count;
			if (!trees)
			{
				_plan.Routes.Add((knots, true));
			}
			if (!trees && !walk)
			{
				_lengths.Add(length);
				return;
			}
			int count = math.max(1, (int)math.floor(length / spacing));
			float step = length / count;
			float offset = step * _random.NextFloat(.32f, .68f);
			float distance = 0;
			int segment = 0;
			for (int i = 0; i < count; i++)
			{
				_plan.Work.Step();
				float t = i * step + offset;
				while (segment + 1 < knots.Length)
				{
					var l = math.distance(knots[segment], knots[segment + 1]);
					if (distance + l > t)
					{
						break;
					}
					distance += l;
					segment++;
				}
				var direction = math.normalizesafe(knots[(segment + 1) % knots.Length] - knots[segment]);
				float yaw = math.degrees(math.atan2(direction.x, direction.z));
				var p = (knots[segment] + direction * (t - distance)).xz;
				if (walk)
				{
					_plan.Add(_settings.WalkerModel, p, y, yaw, _random.NextFloat(.94f, 1.06f), 1, route, t);
				}
				else if (trees)
				{
					_plan.Add(_settings.TreeModel, p, y, _random.NextFloat(360f), _random.NextFloat(.6f, .95f));
				}
			}
		}
	}
}
