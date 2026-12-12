using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class HeightPatch
	{
		public static GeometryMesh Build(Vector3 center, Vector2 size, int resolution, int seed, HeightBand[] layers, GeometryWork work)
		{
			if (resolution < 1 || resolution > 1000 || !(size.x > 0 && size.y > 0)
				|| !math.all(math.isfinite((float2)size)) || !math.all(math.isfinite((float3)center)))
			{
				throw new ArgumentException("Set a finite center, positive extents and 1 to 1000 cells.");
			}
			int stride = resolution + 1;
			work.Checkpoint();
			var result = new GeometryMesh
			{
				Vertices = new Vector3[stride * stride],
				Uvs = new Vector2[stride * stride],
				Triangles = new int[resolution * resolution * 6]
			};
			result.Attributes.EnsureCount(result.Count);
			var tags = result.Attributes.EnsureColumn<int>(GeometryMesh.Surface).Values;
			float2 step = (float2)size / resolution;
			float2 start = new float2(center.x, center.z) - (float2)size * .5f;
			if (!math.all(math.isfinite(start + (float2)size)) || math.any(start == start + step))
			{
				throw new ArgumentException("Use a representable cell size at this center.");
			}
			for (int z = 0; z < stride; z++)
			{
				for (int x = 0; x < stride; x++)
				{
					work.Step();
					int i = z * stride + x;
					float2 p = start + step * new float2(x, z);
					if (x > 0 && p.x <= result.Uvs[i - 1].x || z > 0 && p.y <= result.Uvs[i - stride].y)
					{
						throw new ArgumentException("Adjacent grid points have identical coordinates.");
					}
					result.Vertices[i] = new Vector3(p.x, center.y, p.y);
					result.Uvs[i] = p;
					if (z == resolution || x == resolution)
					{
						continue;
					}
					int t = (z * resolution + x) * 6;
					var a = result.Triangles;
					a[t] = i;
					a[t + 1] = i + stride;
					a[t + 2] = i + 1;
					a[t + 3] = i + 1;
					a[t + 4] = i + stride;
					a[t + 5] = i + stride + 1;
				}
			}
			float2 offset = new float2(seed % 1543, seed % 499) * .27f;
			foreach (var band in layers)
			{
				float2 half = (float2)band.Size * .5f;
				if (!math.all(half > 0) || !math.all(math.isfinite(half)) || !math.all(math.isfinite((float2)band.Center))
					|| !math.all(math.isfinite((float2)band.Slope)) || !math.isfinite(band.Wavelength) || !math.isfinite(band.WarpLength)
					|| !math.isfinite(band.Rotation + band.Height + band.Feather + band.Roundness + band.Amplitude + band.Warp)
					|| band.Feather < 0 || band.Roundness < 0 || band.Amplitude != 0 && !(band.Wavelength > 0)
					|| band.Warp != 0 && !(band.WarpLength > 0))
				{
					throw new ArgumentException("Check layer dimensions, noise wavelengths and falloff.");
				}
				float radius = math.min(band.Roundness, math.cmin(half));
				math.sincos(math.radians(band.Rotation), out float sin, out float cos);
				float2 center2 = band.Center;
				float2 bounds = math.abs(new float2(cos, sin)) * half.x + math.abs(new float2(sin, cos)) * half.y;
				bounds += band.Feather + math.abs(band.Warp) * 1.5f;
				int2 lo = (int2)math.clamp(math.floor((center2 - bounds - start) / step), 0, resolution);
				int2 hi = (int2)math.clamp(math.ceil((center2 + bounds - start) / step), 0, resolution);
				for (int z = lo.y; z <= hi.y; z++)
				{
					for (int x = lo.x; x <= hi.x; x++)
					{
						work.Step();
						int i = z * stride + x;
						float2 p = result.Uvs[i];
						float2 delta = p - center2;
						var q = new float2(cos * delta.x - sin * delta.y, sin * delta.x + cos * delta.y);
						if (band.Warp != 0)
						{
							q.x += band.Warp * noise.snoise(new float2(q.y / band.WarpLength, offset.x));
						}
						float2 d = math.abs(q) - half + radius;
						float distance = math.length(math.max(d, 0)) + math.min(math.cmax(d), 0) - radius;
						if (distance > band.Feather)
						{
							continue;
						}
						float blend = distance <= 0 ? 1 : 1 - math.smoothstep(0, band.Feather, distance);
						float h = band.Height + math.dot(q, (float2)band.Slope);
						if (band.Amplitude != 0)
						{
							float2 uv = p / band.Wavelength + offset;
							h += band.Amplitude * (noise.snoise(uv) + .44f * noise.snoise(uv * 2.12f) + .19f * noise.snoise(uv * 4.51f));
						}
						ref var y = ref result.Vertices[i].y;
						y = math.lerp(y, (band.Relative ? y : center.y) + h, blend);
						if (!math.isfinite(y))
						{
							throw new ArgumentException("Height is not finite.");
						}
						if (band.Surface >= 0 && blend >= .5f && x < resolution && z < resolution)
						{
							int f = (z * resolution + x) * 2;
							tags[f] = tags[f + 1] = band.Surface;
						}
					}
				}
			}
			return result;
		}
	}
}
