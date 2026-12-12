using System;
using System.Collections.Generic;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class SurfaceScatter
	{
		public static void Build(GeometryMesh source, int seed, SurfaceScatterRule[] rules, PcgPointCloud output, GeometryWork work)
		{
			work.Checkpoint();
			long attempts = 0;
			float cellSize = .001f;
			foreach (var rule in rules)
			{
				work.Step();
				if (rule.Attempts < 0 || rule.Spacing < 0 || !math.isfinite(rule.Spacing)
					|| !math.all(math.isfinite((float3)rule.Center)) || !math.all(math.isfinite((float2)rule.Size))
					|| math.any((float2)rule.Size < 0) || !math.all(math.isfinite((float2)rule.ScaleRange))
					|| !math.all(math.isfinite((float2)rule.YawRange)) || !rule.Absolute &&
						(rule.Surface < -1 || !math.isfinite(rule.MinUp) || rule.MinUp < 0 || rule.MinUp > 1
						|| !math.all(math.isfinite((float2)rule.HeightRange)) || rule.HeightRange.x > rule.HeightRange.y))
				{
					throw new ArgumentException("Check scatter dimensions, attempts, surface, slope, spacing and ranges.");
				}
				attempts += rule.Attempts;
				if (attempts > GeometryWork.MaxVertices)
				{
					throw new ArgumentException("Reduce the total number of scatter attempts to the mesh vertex budget.");
				}
				cellSize = math.max(cellSize, rule.Spacing * 2);
			}

			var random = new System.Random(seed);
			var cells = new Dictionary<int2, List<float3>>();
			SurfaceHeightIndex index = null;
			var surfaces = source?.Attributes.GetColumn<int>(GeometryMesh.Surface)?.Values;
			var ids = output.Attributes.EnsureColumn<int>("model").Values;
			var yaws = output.Attributes.EnsureColumn<float>("yaw").Values;
			foreach (var rule in rules)
			{
				if (rule.Attempts == 0 || !rule.Absolute && (source == null || source.Count == 0))
				{
					continue;
				}
				if (!rule.Absolute)
				{
					index ??= new SurfaceHeightIndex(source, new double3(0, 1, 0), Vector3.zero, work);
				}
				bool limit = rule.HeightRange.x != 0 || rule.HeightRange.y != 0;
				var scale = rule.ScaleRange.x == 0 && rule.ScaleRange.y == 0 ? Vector2.one : rule.ScaleRange;
				for (int i = 0; i < rule.Attempts; i++)
				{
					work.Step();
					var position = rule.Center;
					position.x += ((float)random.NextDouble() - .5f) * rule.Size.x;
					position.z += ((float)random.NextDouble() - .5f) * rule.Size.y;
					float size = math.lerp(scale.x, scale.y, (float)random.NextDouble());
					float yaw = math.lerp(rule.YawRange.x, rule.YawRange.y, (float)random.NextDouble());
					if (!math.all(math.isfinite((float3)position)) || !math.isfinite(size) || !math.isfinite(yaw))
					{
						throw new ArgumentException("The scatter range exceeds the precision of the point data.");
					}
					if (!rule.Absolute)
					{
						if (!index.TrySample(position, out double height, out int triangle)
							|| limit && (height < rule.HeightRange.x || height > rule.HeightRange.y)
							|| rule.Surface >= 0 && rule.Surface != (surfaces == null ? 0 : surfaces[triangle])
							|| rule.MinUp > 0 && Up(source, triangle) < rule.MinUp)
						{
							continue;
						}
						position.y += (float)height;
					}
					if (rule.Spacing > 0 && !Reserve(cells, cellSize, position, rule.Spacing, work))
					{
						continue;
					}
					int row = output.Count;
					output.Add(new PointData
					{
						Position = position,
						Normal = math.up(),
						Scale = size,
						Angle = yaw,
						Density = 1
					});
					ids[row] = rule.Id;
					yaws[row] = yaw;
				}
			}
			work.Checkpoint();
		}

		private static float Up(GeometryMesh source, int triangle)
		{
			int offset = triangle * 3;
			var vertices = source.Vertices;
			var indices = source.Triangles;
			float3 a = vertices[indices[offset]];
			float3 b = vertices[indices[offset + 1]];
			float3 c = vertices[indices[offset + 2]];
			return math.normalizesafe(math.cross(b - a, c - a)).y;
		}

		private static bool Reserve(Dictionary<int2, List<float3>> cells, float size, Vector3 position, float radius, GeometryWork work)
		{
			var xz = new float2(position.x, position.z);
			var cell = (int2)math.floor(xz / size);
			for (int x = -1; x <= 1; x++)
			{
				for (int z = -1; z <= 1; z++)
				{
					if (!cells.TryGetValue(cell + new int2(x, z), out var nearby))
					{
						continue;
					}
					foreach (var point in nearby)
					{
						work.Step();
						float distance = point.z + radius;
						if (math.distancesq(xz, point.xy) < distance * distance)
						{
							return false;
						}
					}
				}
			}
			if (!cells.TryGetValue(cell, out var bucket))
			{
				bucket = new List<float3>();
				cells.Add(cell, bucket);
			}
			bucket.Add(new float3(xz, radius));
			return true;
		}
	}
}
