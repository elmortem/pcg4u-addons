using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class GeometryOptimization
	{
		public static GeometryMesh Build(GeometryMesh source, bool weld, bool smooth, bool removeDuplicates,
			GeometryAtlasSlot[] slots, int columns, int rows, float padding, GeometryWork work)
		{
			work.Checkpoint();
			if (columns < 1 || rows < 1 || !(padding >= 0 && padding < .5f))
			{
				throw new ArgumentException("Use a positive grid size. Padding must be from zero to less than half a tile.");
			}
			var map = new Dictionary<int, GeometryAtlasSlot>();
			foreach (var slot in slots)
			{
				work.Step();
				if (slot.Source < 0 || slot.Target < 0 || slot.Tile < -1 || slot.Tile >= (long)columns * rows || map.ContainsKey(slot.Source))
				{
					throw new ArgumentException("Map each source once. Use nonnegative surface numbers and a tile inside the grid, or -1 for unchanged UVs.");
				}
				map.Add(slot.Source, slot);
			}
			if (source == null || source.Count == 0)
			{
				return new GeometryMesh();
			}
			GeometryWork.CheckSize(source.Vertices.Length, source.Count);
			if (source.Uvs.Length != source.Vertices.Length || source.Triangles.Length % 3 != 0)
			{
				throw new ArgumentException("Supply one UV per vertex and three indices per face.");
			}

			var tags = source.Attributes.GetColumn<int>(GeometryMesh.Surface);
			var bounds = new Dictionary<int, (Vector2 min, Vector2 max)>();
			var normals = weld && !smooth ? new Vector3[source.Vertices.Length] : null;
			var keep = new bool[source.Count];
			for (int face = 0; face < source.Count; face++)
			{
				work.Step();
				int a = source.Triangles[face * 3];
				int b = source.Triangles[face * 3 + 1];
				int c = source.Triangles[face * 3 + 2];
				if ((uint)a >= source.Vertices.Length || (uint)b >= source.Vertices.Length || (uint)c >= source.Vertices.Length)
				{
					throw new ArgumentException($"Face {face} references an invalid vertex.");
				}
				var normal = Vector3.Cross(source.Vertices[b] - source.Vertices[a], source.Vertices[c] - source.Vertices[a]);
				if (!math.isfinite(normal.sqrMagnitude))
				{
					throw new ArgumentException("Check the vertex positions for nonfinite values.");
				}
				if (normal.sqrMagnitude == 0)
				{
					continue;
				}
				keep[face] = true;
				if (normals != null)
				{
					normals[a] += normal;
					normals[b] += normal;
					normals[c] += normal;
				}
				int surface = tags == null ? 0 : tags.Values[face];
				if (map.TryGetValue(surface, out var slot) && slot.Tile >= 0 && slot.Fit)
				{
					if (!bounds.TryGetValue(surface, out var range))
					{
						range = (source.Uvs[a], source.Uvs[a]);
					}
					for (int corner = 0; corner < 3; corner++)
					{
						var uv = source.Uvs[source.Triangles[face * 3 + corner]];
						range = (Vector2.Min(range.min, uv), Vector2.Max(range.max, uv));
					}
					bounds[surface] = range;
				}
			}

			int capacity = Math.Min(source.Vertices.Length, source.Triangles.Length);
			var vertices = new List<Vector3>(capacity);
			var uvs = new List<Vector2>(capacity);
			var indices = new List<int>(source.Triangles.Length);
			var parents = new List<int>(source.Count);
			var outputs = new List<int>(source.Count);
			var resolved = new int[source.Vertices.Length];
			var buckets = weld && smooth ? new int[Mathf.NextPowerOfTwo(capacity)] : null;
			var links = buckets != null ? new List<int>(capacity) : null;
			var unique = buckets == null ? new Dictionary<(Vector3, Vector2, Vector3, int), int>(capacity) : null;
			var faces = removeDuplicates ? new HashSet<(int, int, int, int)>() : null;
			for (int face = 0; face < source.Count; face++)
			{
				work.Step();
				if (!keep[face])
				{
					continue;
				}
				int surface = tags == null ? 0 : tags.Values[face];
				bool mapped = map.TryGetValue(surface, out var slot);
				int a = Vertex(0);
				int b = Vertex(1);
				int c = Vertex(2);
				if (faces != null)
				{
					var key = a < b && a < c ? (a, b, c, surface) : b < c ? (b, c, a, surface) : (c, a, b, surface);
					if (!faces.Add(key))
					{
						continue;
					}
				}
				indices.Add(a);
				indices.Add(b);
				indices.Add(c);
				parents.Add(face);
				outputs.Add(mapped ? slot.Target : surface);

				int Vertex(int corner)
				{
					int index = source.Triangles[face * 3 + corner];
					var p = source.Vertices[index];
					var uv = source.Uvs[index];
					if (!math.isfinite(uv.x) || !math.isfinite(uv.y))
					{
						throw new ArgumentException($"Vertex {index} has nonfinite UV coordinates.");
					}
					if (mapped && slot.Tile >= 0)
					{
						if (slot.Fit)
						{
							var range = bounds[surface];
							uv = new Vector2(Fit(uv.x, range.min.x, range.max.x), Fit(uv.y, range.min.y, range.max.y));
						}
						else if (uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1)
						{
							throw new ArgumentException($"Surface {surface} has UVs outside the unit square. Enable Fit or use tile -1.");
						}
						uv = new Vector2(padding + (1 - 2 * padding) * uv.x, padding + (1 - 2 * padding) * uv.y);
						uv = new Vector2((uv.x + slot.Tile % columns) / columns, (uv.y + slot.Tile / columns) / rows);
					}
					int cached = resolved[index] - 1;
					if (cached >= 0 && uvs[cached].Equals(uv))
					{
						return cached;
					}
					int next = vertices.Count;
					if (buckets != null)
					{
						uint hash = math.hash(new int4(p.x.GetHashCode(), p.y.GetHashCode(), p.z.GetHashCode(), uv.GetHashCode()));
						hash = unchecked((hash ^ (hash >> 16)) * 0x85ebca6bu);
						int bucket = (int)(hash ^ (hash >> 13)) & (buckets.Length - 1);
						for (int i = buckets[bucket] - 1; i >= 0; i = links[i])
						{
							if (vertices[i].Equals(p) && uvs[i].Equals(uv))
							{
								resolved[index] = i + 1;
								return i;
							}
						}
						links.Add(buckets[bucket] - 1);
						buckets[bucket] = next + 1;
					}
					else
					{
						var n = normals == null ? Vector3.zero : normals[index];
						float length = n.magnitude;
						var key = (p, uv, length > 0 ? n / length : Vector3.zero, length > 0 ? -1 : index);
						if (unique.TryGetValue(key, out int found))
						{
							resolved[index] = found + 1;
							return found;
						}
						unique.Add(key, next);
					}
					GeometryWork.CheckSize(next + 1, source.Count);
					resolved[index] = next + 1;
					vertices.Add(p);
					uvs.Add(uv);
					return next;
				}
			}
			var result = new GeometryMesh { Vertices = vertices.ToArray(), Uvs = uvs.ToArray(), Triangles = indices.ToArray() };
			result.Attributes.AppendRows(source.Attributes, parents);
			if (tags != null || map.ContainsKey(0))
			{
				var target = result.Attributes.EnsureColumn<int>(GeometryMesh.Surface).Values;
				for (int i = 0; i < outputs.Count; i++)
				{
					work.Step();
					target[i] = outputs[i];
				}
			}
			work.Checkpoint();
			return result;
		}

		private static float Fit(float value, float min, float max)
		{
			return max == min ? .5f : (value - min) / (max - min);
		}
	}
}
