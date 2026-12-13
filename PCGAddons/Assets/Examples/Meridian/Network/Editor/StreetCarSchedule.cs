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
			if (settings.WholeCity)
			{
				period = math.max(period, longest / 16);
			}
			int slots = math.max(32, (int)math.ceil(longest / (settings.WholeCity ? 1.55f : .75f)));
			if ((long)slots * lanes > 524288)
			{
				throw new ArgumentException("Split the street network into smaller traffic districts.");
			}
			float clearance = math.min(5.05f, settings.Width * .5f - .85f);
			float threshold = clearance + longest / slots;
			var points = new float3[slots * lanes];
			var grades = new float[points.Length];
			var headings = new float[points.Length];
			var blocked = new bool[points.Length];
			var conflicts = new HashSet<int>[lanes];
			var heads = new int[math.ceilpow2(points.Length)];
			var chain = new int[points.Length];
			var guard = new int[lanes];
			var phases = new float[lanes];
			for (int lane = 0; lane < lanes; lane++)
			{
				conflicts[lane] = new HashSet<int>();
				if (settings.WholeCity)
				{
					int count = math.max(1, (int)math.floor(lengths[lane] / settings.CarSpacing));
					guard[lane] = (int)math.ceil(slots / (float)count * .75f);
				}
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
					points[index] = knots[segment] + direction * (distance - station);
					grades[index] = -math.degrees(math.asin(math.clamp(direction.y, -1, 1)));
					headings[index] = math.degrees(math.atan2(direction.x, direction.z));
					Index(index, lane, slot);
				}
			}
			int rounds = (int)math.floor(longest / settings.CarSpacing);
			int[] full = new int[lanes];
			for (int round = 0; round < rounds; round++)
			{
				for (int i = 0; i < lanes; i++)
				{
					plan.Work.Step();
					int lane = (round + i) % lanes;
					int count = (int)math.floor(lengths[lane] / settings.CarSpacing);
					if (full[lane] != 0 || round >= count || random.NextFloat() >= settings.Traffic)
					{
						continue;
					}
					float stride = (float)slots / count;
					int desired = (int)math.round((round + phases[lane]) * stride);
					int limit = settings.WholeCity ? slots / 2 : (int)math.floor(stride * .28f);
					for (int j = 0; j <= limit * 2; j++)
					{
						if (j == limit * 2 && settings.WholeCity)
						{
							full[lane] = 1;
						}
						int shift = (j + 1) / 2 * ((j & 1) == 0 ? 1 : -1);
						int slot = (desired + shift + slots) % slots;
						int index = lane * slots + slot;
						if (blocked[index])
						{
							continue;
						}
						int model = settings.Cars[random.NextInt(settings.Cars.Count)];
						plan.Add(model, points[index].xz, points[index].y, headings[index], 1, 1, plan.ExistingRouteCount + lane,
							lengths[lane] * slot / slots, period, grades[index]);
						if (settings.WholeCity)
						{
							int separation = guard[lane];
							for (int j2 = -separation; j2 <= separation; j2++)
							{
								blocked[lane * slots + (slot + slots + j2) % slots] = true;
							}
						}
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
				int u = (int)math.floor(point.x / threshold);
				int v = (int)math.floor(point.z / threshold);
				int first = lane * slots;
				int skip = guard[lane];
				for (int x = -1; x <= 1; x++)
				{
					for (int z = -1; z <= 1; z++)
					{
						int bucket = Hash(u + x, v + z);
						for (int other = heads[bucket] - 1; other >= 0; other = chain[other])
						{
							if (other >= first && (index - other <= skip || index - other >= slots - skip))
							{
								continue;
							}
							int next = other / slots;
							float limit = clearance + (lengths[lane] + lengths[next]) * (.5f / slots);
							var q = points[other];
							float dx = q.x - point.x;
							float dy = q.y - point.y;
							float dz = q.z - point.z;
							if (dx * dx + dy * dy + dz * dz >= limit * limit)
							{
								continue;
							}
							int offset = (other % slots - slot + slots) % slots;
							conflicts[lane].Add(next * slots + offset);
							conflicts[next].Add(lane * slots + (slots - offset) % slots);
						}
					}
				}
				int key = Hash(u, v);
				chain[index] = heads[key] - 1;
				heads[key] = index + 1;
			}

			int Hash(int x, int z)
			{
				return unchecked((x * 73856093 ^ z * 19349663) & (heads.Length - 1));
			}
		}
	}
}
