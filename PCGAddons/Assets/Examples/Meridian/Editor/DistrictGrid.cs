using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Points;
using PCG.Splines;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace PCG.Geometry.Examples
{
	public static class DistrictGrid
	{
		public static Vector2[] Sample(PcgSplineSet input)
		{
			if (input == null || input.Count == 0)
			{
				return Array.Empty<Vector2>();
			}
			if (input.Count != 1 || !input[0].Closed || input[0].Count < 3)
			{
				throw new ArgumentException("Connect one closed district outline with at least three knots.");
			}
			var spline = input[0];
			var path = new List<Vector2>();
			for (int i = 0; i < spline.Count; i++)
			{
				var curve = spline.GetCurve(i);
				int samples = Mathf.Clamp(Mathf.CeilToInt(spline.GetCurveLength(i) / 4), 8, 1024);
				for (int j = 0; j < samples; j++)
				{
					var p = CurveUtility.EvaluatePosition(curve, (float)j / samples);
					path.Add(new Vector2(p.x, p.z));
				}
			}
			return path.ToArray();
		}

		public static void Build(Vector2[] polygon, int seed, Vector2 origin, float pitch, int radius, Vector2 center,
			float falloff, DistrictRule[] rules, PcgPointCloud cloud, CancellationToken ct, DistrictPaths paths = null)
		{
			if (polygon.Length < 3)
			{
				return;
			}
			if (!(pitch > 0) || !(falloff > 0) || radius < 0 || radius > 32)
			{
				throw new ArgumentException("Use positive spacing and falloff. Set a hub radius from 0 to 32 blocks.");
			}
			var min = polygon[0];
			var max = min;
			foreach (var p in polygon)
			{
				min = Vector2.Min(min, p);
				max = Vector2.Max(max, p);
			}
			var extent = (max - min) / pitch;
			var start = (min - origin) / pitch;
			if (!(extent.x <= 16384 && extent.y <= 16384 && Mathf.Abs(start.x) < 1000000 && Mathf.Abs(start.y) < 1000000))
			{
				throw new ArgumentException("Keep the district in range of the grid origin.");
			}
			var first = Vector2Int.CeilToInt((min - origin) / pitch);
			var last = Vector2Int.FloorToInt((max - origin) / pitch);
			if ((long)(last.x - first.x + 1) * (last.y - first.y + 1) > 16384 || polygon.Length > 16384)
			{
				throw new ArgumentException("Reduce the outline or increase the block spacing.");
			}
			var cells = new HashSet<Vector2Int>();
			for (int z = first.y; z <= last.y; z++)
			{
				for (int x = first.x; x <= last.x; x++)
				{
					ct.ThrowIfCancellationRequested();
					var index = new Vector2Int(x, z);
					if (Contains(polygon, origin + (Vector2)index * pitch, pitch * .5f))
					{
						cells.Add(index);
					}
				}
			}

			bool crossing = radius > 0;
			for (int x = -radius; x <= radius && crossing; x++)
			{
				for (int z = -radius; z <= radius; z++)
				{
					crossing &= cells.Contains(new Vector2Int(x, z));
				}
			}
			int exit = radius + 1;
			crossing &= cells.Contains(Vector2Int.right * exit) && cells.Contains(Vector2Int.left * exit)
				&& cells.Contains(Vector2Int.up * exit) && cells.Contains(Vector2Int.down * exit);
			var routes = new Dictionary<Vector2Int, DistrictZone>();
			if (crossing)
			{
				Trace(Vector2Int.right, DistrictZone.EastWest, DistrictZone.ExitX);
				Trace(Vector2Int.left, DistrictZone.EastWest, DistrictZone.ExitX);
				Trace(Vector2Int.up, DistrictZone.NorthSouth, DistrictZone.ExitZ);
				Trace(Vector2Int.down, DistrictZone.NorthSouth, DistrictZone.ExitZ);
			}
			var ids = cloud.Attributes.EnsureColumn<int>("model").Values;
			var slopes = cloud.Attributes.EnsureColumn<float>("pitchDegrees").Values;
			var heights = cloud.Attributes.EnsureColumn<float>("heightScale").Values;
			Emit(Vector2Int.zero, DistrictZone.Ground);
			if (crossing)
			{
				Emit(Vector2Int.zero, DistrictZone.Hub);
			}
			foreach (var index in cells)
			{
				ct.ThrowIfCancellationRequested();
				Emit(index, DistrictZone.Block);
				if (routes.TryGetValue(index, out var route))
				{
					Emit(index, route);
				}
				else if (crossing && Math.Max(Math.Abs(index.x), Math.Abs(index.y)) <= radius)
				{
					Emit(index, DistrictZone.Reserve);
				}
				else
				{
					Emit(index, DistrictZone.Parcel);
				}
			}

			void Trace(Vector2Int dir, DistrictZone line, DistrictZone end)
			{
				var p = dir * (radius + 1);
				while (cells.Contains(p))
				{
					routes.Add(p, cells.Contains(p + dir) ? line : end);
					p += dir;
				}
				if (paths != null)
				{
					paths.Approaches.Register(origin, dir, Mathf.Abs(p.x + p.y) - 1, pitch);
				}
			}

			void Emit(Vector2Int index, DistrictZone zone)
			{
				var pos = origin + (Vector2)index * pitch;
				float edge = Mathf.SmoothStep(0, 1, Vector2.Distance(pos, center) / falloff);
				for (int i = 0; i < rules.Length; i++)
				{
					var rule = rules[i];
					if (rule.Zone != zone || rule.Probability <= 0)
					{
						continue;
					}
					if (rule.SkipAtExit && routes.TryGetValue(index, out var lane)
						&& (lane == DistrictZone.ExitX || lane == DistrictZone.ExitZ))
					{
						continue;
					}
					if (rule.Models == null || rule.Models.Length == 0 || rule.Copies > 128 || rule.Repeats > 128)
					{
						throw new ArgumentException("Set model IDs and use at most 128 copies per rule.");
					}
					uint hash = math.hash(new int4(index.x, index.y, seed, i));
					var rng = new Unity.Mathematics.Random(hash | 1u);
					int copies = Math.Max(1, rule.Copies);
					int repeats = Math.Max(1, rule.Repeats);
					for (int item = 0; item < copies * repeats; item++)
					{
						if (rng.NextFloat() >= rule.Probability)
						{
							continue;
						}
						var choices = rule.OuterModels is { Length: > 0 } && rng.NextFloat() < edge ? rule.OuterModels : rule.Models;
						int id = choices[rng.NextInt(choices.Length)];
						float yaw = 360f * (item % copies) / copies;
						if (zone == DistrictZone.ExitX && index.x < 0 || zone == DistrictZone.ExitZ && index.y < 0)
						{
							yaw += 180;
						}
						var offset = rule.Offset + rule.Step * (item / copies) + new Vector3(rng.NextFloat(-1, 1) * rule.Jitter.x, 0, rng.NextFloat(-1, 1) * rule.Jitter.y);
						var p = new Vector3(pos.x, 0, pos.y) + Quaternion.Euler(0, yaw, 0) * offset;
						int row = cloud.Count;
						if (row >= 250000)
						{
							throw new ArgumentException("Reduce the district or the number of copies.");
						}
						cloud.Add(new PointData
						{
							Position = new float3(p.x, p.y, p.z),
							Scale = Range(rule.SizeRange),
							Angle = yaw + rule.Yaw + (rule.QuarterTurn ? rng.NextInt(4) * 90 : 0),
							Normal = math.up(),
							Density = 1
						});
						if (paths != null)
						{
							paths.Emit(rule, pos, p, yaw + rule.Yaw);
							if (paths.Approaches.SurfaceLinks)
							{
								if (zone == DistrictZone.Ground)
								{
									cloud.Attributes.Set("downtown", row, (float2)(center - origin));
									cloud.Attributes.Set("falloff", row, falloff);
								}
								if (rule.Traffic && rule.Path is { Length: > 1 })
								{
									cloud.Attributes.Set("feeder", row, 1);
								}
								else if (!rule.Traffic && zone != DistrictZone.Ground)
								{
									bool exitTile = zone is DistrictZone.ExitX or DistrictZone.ExitZ;
									float half = pitch * .5f;
									var extent = zone switch
									{
										DistrictZone.Hub => new float2((radius + .5f) * pitch),
										DistrictZone.EastWest => new float2(half, 18),
										DistrictZone.NorthSouth => new float2(18, half),
										_ => new float2(half)
									};
									cloud.Attributes.Set("clearance", row, extent);
									if (exitTile)
									{
										cloud.Attributes.Set("apron", row, 1);
									}
								}
							}
						}
						ids[row] = id;
						slopes[row] = rule.Slope;
						heights[row] = Range(rule.HeightRange) * Mathf.Lerp(1, rule.EdgeHeight > 0 ? rule.EdgeHeight : 1, edge);
					}
					float Range(Vector2 range)
					{
						return range.x > 0 && range.y >= range.x ? rng.NextFloat(range.x, range.y) : 1;
					}
				}
			}
		}

		private static bool Contains(Vector2[] path, Vector2 center, float half)
		{
			bool inside = false;
			var a = path[path.Length - 1] - center;
			foreach (var vertex in path)
			{
				var b = vertex - center;
				if ((a.y > 0) != (b.y > 0) && (b.x - a.x) * -a.y / (b.y - a.y) + a.x > 0)
				{
					inside = !inside;
				}
				if (Mathf.Min(a.x, b.x) < half && Mathf.Max(a.x, b.x) > -half &&
					Mathf.Min(a.y, b.y) < half && Mathf.Max(a.y, b.y) > -half)
				{
					var d = b - a;
					if (Mathf.Abs(a.x * d.y - a.y * d.x) < half * (Mathf.Abs(d.x) + Mathf.Abs(d.y)) || d == Vector2.zero && Mathf.Abs(a.x) < half && Mathf.Abs(a.y) < half)
					{
						return false;
					}
				}
				a = b;
			}
			return inside;
		}
	}
}
