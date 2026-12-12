using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class ExtendGroundNodeExecutor : GeometryProducer<ExtendGroundNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var source = GetInputValue(nameof(Data.Grid), Data.Grid);
			int rings = Data.Rings;
			float distance = Data.Distance;
			float relief = Data.Relief;
			float frequency = Data.Frequency;
			int surface = Data.Surface;
			int seed = Data.Seed;
			return work => Extend(source, rings, distance, relief, frequency, surface, seed, work);
		}

		public static GeometryMesh Extend(GeometryMesh source, int rings, float distance, float relief, float frequency, int surface, int seed, GeometryWork work)
		{
			if (source == null || source.Count == 0 || rings == 0)
			{
				return source;
			}
			int width = (int)Math.Sqrt(source.Vertices.Length);
			int cells = width - 1;
			int perimeter = cells * 4;
			if (cells < 1 || width * width != source.Vertices.Length || source.Count != 2 * cells * cells ||
				rings < 0 || distance <= 0 || frequency <= 0 || !math.isfinite(distance + relief + frequency))
			{
				throw new ArgumentException("Connect a square Height Patch and set positive ring spacing and frequency.");
			}
			long extra = (long)perimeter * rings;
			GeometryWork.CheckSize(source.Vertices.Length + extra, source.Count + 2 * extra);
			int count = source.Vertices.Length + (int)extra;
			var result = new GeometryMesh
			{
				Vertices = new Vector3[count],
				Uvs = new Vector2[count],
				Triangles = new int[source.Triangles.Length + 6 * (int)extra]
			};
			source.Vertices.CopyTo(result.Vertices, 0);
			source.Uvs.CopyTo(result.Uvs, 0);
			source.Triangles.CopyTo(result.Triangles, 0);
			result.Attributes.EnsureCount(result.Count);
			var tags = result.Attributes.EnsureColumn<int>(GeometryMesh.Surface).Values;
			var original = source.Attributes.GetColumn<int>(GeometryMesh.Surface);
			for (int i = 0; i < source.Count; i++)
			{
				work.Step();
				tags[i] = original == null ? 0 : original.Values[i];
			}
			var previous = new int[perimeter];
			for (int i = 0; i < cells; i++)
			{
				previous[i] = i;
				previous[i + cells] = cells + i * width;
				previous[i + cells * 2] = width * width - 1 - i;
				previous[i + cells * 3] = (cells - i) * width;
			}
			var edge = (int[])previous.Clone();
			var center = (source.Vertices[0] + source.Vertices[^1]) * .5f;
			float radius = (center.x - source.Vertices[0].x);
			if (radius <= 0)
			{
				throw new ArgumentException("Expected an XZ height grid.");
			}
			int t = source.Triangles.Length;
			for (int ring = 1; ring <= rings; ring++)
			{
				float f = (float)ring / rings;
				float d = distance * f * (.055f + .945f * f);
				int start = source.Vertices.Length + (ring - 1) * perimeter;
				for (int i = 0; i < perimeter; i++)
				{
					work.Step();
					var initial = source.Vertices[edge[i]];
					var p = initial + (initial - center) * (d / radius);
					float2 q = new float2(p.x, p.z) * frequency + seed % 137;
					float n = noise.snoise(q) + .37f * noise.snoise(q * 2.27f) + .16f * noise.snoise(q * 5.7f);
					p.y = math.lerp(initial.y, center.y + relief * (.28f + n * .19f), math.smoothstep(0, 95, d))
						+ relief * math.smoothstep(50, 410, d) * (.72f + n * .36f);
					result.Vertices[start + i] = p;
					result.Uvs[start + i] = new Vector2(p.x, p.z);
					int j = (i + 1) % perimeter;
					tags[t / 3] = tags[t / 3 + 1] = surface;
					result.Triangles[t++] = previous[i];
					result.Triangles[t++] = previous[j];
					result.Triangles[t++] = start + i;
					result.Triangles[t++] = start + i;
					result.Triangles[t++] = previous[j];
					result.Triangles[t++] = start + j;
				}
				for (int i = 0; i < perimeter; i++)
				{
					previous[i] = start + i;
				}
			}
			return result;
		}
	}
}
