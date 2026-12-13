using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class SkinNodeExecutor : GeometryProducer<SkinNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var patches = Data.Patches.ToArray();
			for (int i = 0; i < patches.Length; i++)
			{
				patches[i].Points = patches[i].Points.ToArray();
			}
			float scale = GetInputValue(nameof(Data.Scale), Data.Scale);
			return work => Build(patches, scale, work);
		}

		public static GeometryMesh Build(SkinPatch[] patches, float scale, GeometryWork work)
		{
			if (!(scale > 0) || float.IsInfinity(scale))
			{
				throw new ArgumentException("Use a finite positive scale.");
			}
			var vertices = new List<Vector3>();
			var uv = new List<Vector2>();
			var indices = new List<int>();
			var materials = new List<int>();
			foreach (var patch in patches)
			{
				int w = patch.Columns;
				if (w < 2 || patch.Points.Length % w != 0 || patch.Points.Length / w < 2 || patch.Surface < 0)
				{
					throw new ArgumentException("Provide a rectangular grid with at least two rows and two columns.");
				}
				int h = patch.Points.Length / w;
				int u = Mathf.Clamp(patch.USteps, 1, 32);
				int v = Mathf.Clamp(patch.VSteps, 1, 32);
				int width = checked((w - 1) * u + 1);
				int height = checked((h - 1) * v + 1);
				GeometryWork.CheckSize(vertices.Count + (long)width * height, materials.Count + 2L * (width - 1) * (height - 1));
				for (int j = 0; j < height; j++)
				{
					for (int i = 0; i < width; i++)
					{
						work.Step();
						int x = i / u;
						int y = j / v;
						float a = (float)(i % u) / u;
						float b = (float)(j % v) / v;
						Vector3 Row(int r)
						{
							int k = Mathf.Clamp(r, 0, h - 1) * w;
							return Curve(patch.Points[k + Mathf.Max(0, x - 1)], patch.Points[k + x],
								patch.Points[k + Mathf.Min(w - 1, x + 1)], patch.Points[k + Mathf.Min(w - 1, x + 2)], a);
						}
						int n = vertices.Count;
						var p = (b == 0 ? Row(y) : Curve(Row(y - 1), Row(y), Row(y + 1), Row(y + 2), b)) * scale;
						if (float.IsInfinity(p.sqrMagnitude) || float.IsNaN(p.sqrMagnitude))
						{
							throw new ArgumentException("Control points must be finite.");
						}
						vertices.Add(p);
						uv.Add(new Vector2((float)i / (width - 1), (float)j / (height - 1)));
						if (i > 0 && j > 0)
						{
							Face(n - width - 1, n - width, n);
							Face(n - width - 1, n, n - 1);
						}
					}
				}

				void Face(int a, int b, int c)
				{
					if (Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).sqrMagnitude < 1e-15f)
					{
						return;
					}
					indices.Add(a);
					indices.Add(patch.Reverse ? c : b);
					indices.Add(patch.Reverse ? b : c);
					materials.Add(patch.Surface);
				}
			}
			var mesh = new GeometryMesh { Vertices = vertices.ToArray(), Uvs = uv.ToArray(), Triangles = indices.ToArray() };
			mesh.Attributes.EnsureCount(materials.Count);
			var slots = mesh.Attributes.EnsureColumn<int>(GeometryMesh.Surface).Values;
			for (int i = 0; i < materials.Count; i++)
			{
				slots[i] = materials[i];
			}
			return mesh;
		}

		private static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
		{
			return b + .5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
		}
	}
}
