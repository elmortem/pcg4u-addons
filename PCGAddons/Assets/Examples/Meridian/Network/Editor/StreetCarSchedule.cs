using System;
using System.Collections.Generic;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

namespace PCG.Geometry.Examples
{
	internal static class StreetCarSchedule
	{
		public static void Place(StreetPlan plan, List<float> lengths, ref Random random)
		{
			var settings = plan.Settings;
			int lanes = lengths.Count;
			if (lanes == 0 || settings.Cars.Count == 0 || settings.Traffic <= 0)
			{
				return;
			}
			float total = 0;
			float longest = 0;
			foreach (float length in lengths)
			{
				total += length;
				longest = math.max(longest, length);
			}
			float period = total / (9 * lanes);
			int slots = math.max(32, (int)math.ceil(longest / .75f));
			if ((long)slots * lanes > 262144)
			{
				throw new ArgumentException("Split the street network into smaller traffic districts.");
			}
			float clearance = math.min(5.05f, settings.Width * .5f - .85f);
			float threshold = clearance + longest / slots;
			var points = new float2[slots * lanes];
			var headings = new float[points.Length];
			var blocked = new bool[points.Length];
			var conflicts = new HashSet<int>[lanes];
			var cells = new Dictionary<int2, List<int>>();
			var phases = new float[lanes];
			for (int lane = 0; lane < lanes; lane++)
			{
				conflicts[lane] = new HashSet<int>();
				phases[lane] = random.NextFloat(.32f, .68f);
				var knots = plan.Routes[lane].Knots;
				int segment = 0;
				float station = 0;
				for (int slot = 0; slot < slots; slot++)
				{
					plan.Work.Step();
					float distance = lengths[lane] * slot / slots;
					while (segment + 1 < knots.Length)
					{
						float step = math.distance(knots[segment], knots[segment + 1]);
						if (station + step > distance)
						{
							break;
						}
						station += step;
						segment++;
					}
					var direction = math.normalizesafe(knots[(segment + 1) % knots.Length] - knots[segment]);
					int index = lane * slots + slot;
					points[index] = (knots[segment] + direction * (distance - station)).xz;
					headings[index] = math.degrees(math.atan2(direction.x, direction.z));
					Index(index, lane, slot);
				}
			}
			int rounds = (int)math.floor(longest / settings.CarSpacing);
			for (int round = 0; round < rounds; round++)
			{
				for (int i = 0; i < lanes; i++)
				{
					plan.Work.Step();
					int lane = (round + i) % lanes;
					int count = (int)math.floor(lengths[lane] / settings.CarSpacing);
					if (round >= count || random.NextFloat() >= settings.Traffic)
					{
						continue;
					}
					float stride = (float)slots / count;
					int desired = (int)math.round((round + phases[lane]) * stride);
					int limit = (int)math.floor(stride * .28f);
					for (int j = 0; j <= limit * 2; j++)
					{
						int shift = (j + 1) / 2 * ((j & 1) == 0 ? 1 : -1);
						int slot = (desired + shift + slots) % slots;
						int index = lane * slots + slot;
						if (blocked[index])
						{
							continue;
						}
						int model = settings.Cars[random.NextInt(settings.Cars.Count)];
						plan.Add(model, points[index], 0, headings[index], 1, 1, plan.ExistingRouteCount + lane,
							lengths[lane] * slot / slots, period);
						foreach (int delta in conflicts[lane])
						{
							plan.Work.Step();
							int target = delta / slots;
							blocked[target * slots + (delta % slots + slot) % slots] = true;
						}
						break;
					}
				}
			}

			void Index(int index, int lane, int slot)
			{
				var point = points[index];
				var cell = (int2)math.floor(point / threshold);
				for (int x = -1; x <= 1; x++)
				{
					for (int z = -1; z <= 1; z++)
					{
						if (!cells.TryGetValue(cell + new int2(x, z), out var row))
						{
							continue;
						}
						foreach (int other in row)
						{
							plan.Work.Step();
							if (math.distancesq(points[other], point) >= threshold * threshold)
							{
								continue;
							}
							int next = other / slots;
							int offset = (other % slots - slot + slots) % slots;
							conflicts[lane].Add(next * slots + offset);
							conflicts[next].Add(lane * slots + (slots - offset) % slots);
						}
					}
				}
				if (!cells.TryGetValue(cell, out var bucket))
				{
					bucket = new List<int>();
					cells.Add(cell, bucket);
				}
				bucket.Add(index);
			}
		}
	}
}
