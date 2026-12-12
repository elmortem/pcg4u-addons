using System;
using UnityEngine;

namespace PCG.Geometry
{
	public static class ShapeArrays
	{
		private static readonly Vector2[] Square =
		{
			new(-.5f, -.5f), new(.5f, -.5f), new(.5f, .5f), new(-.5f, .5f)
		};

		private static readonly Vector2[] Triangle = { new(-.5f, -.5f), new(.5f, -.5f), new(0f, .5f) };
		private static readonly Vector2[] Ramp = { new(-.5f, -.5f), new(.5f, -.5f), new(.5f, .5f) };

		public static GeometryMesh Build(ShapeGrid[] shapes, float scale, int seed, int sides, GeometryWork work)
		{
			if (!(scale > 0) || float.IsInfinity(scale) || sides < 3 || sides > 256)
			{
				throw new ArgumentException("Set a positive scale and use 3 to 256 sides.");
			}
			work.Checkpoint();
			var random = new System.Random(seed);
			var result = new GeometryDraft(work);
			foreach (var shape in shapes)
			{
				if (!(shape.Size.x > 0 && shape.Size.y > 0 && shape.Size.z > 0) || shape.Surface < 0
					|| float.IsInfinity(shape.Size.sqrMagnitude) || !(shape.Variation >= 0f && shape.Variation < 1f) || shape.Columns < 0 || shape.Rows < 0)
				{
					throw new ArgumentException("Check the positive dimensions, slot, variation and repeat counts.");
				}
				int rows = Math.Max(1, shape.Rows);
				int columns = Math.Max(1, shape.Columns);
				GeometryWork.CheckSize((long)columns * rows, 0);
				var rotation = Quaternion.Euler(shape.Rotation);
				var surface = (GeometrySurface)shape.Surface;
				for (int j = 0; j < rows; j++)
				{
					for (int i = 0; i < columns; i++)
					{
						work.Step();
						var center = (shape.Center + shape.ColumnStep * i + shape.RowStep * j) * scale;
						float variation = shape.Variation * (float)(random.NextDouble() * 2 - 1);
						var size = shape.Size * (scale * (1 + variation));
						var transform = Matrix4x4.TRS(center, rotation, size);
						switch (shape.Shape)
						{
							case SolidShape.Box:
								Prism(Square);
								break;
							case SolidShape.Gable:
								Prism(Triangle);
								break;
							case SolidShape.Wedge:
								Prism(Ramp);
								break;
							case SolidShape.Card:
								result.Quad(At(-.5f, -.5f, -.5f), At(.5f, -.5f, -.5f),
									At(.5f, .5f, .5f), At(-.5f, .5f, .5f), 0, 1, 0, 1, surface, true);
								break;
							case SolidShape.Blade:
								var tip = At(0, .5f, .5f);
								var ridge = At(0, -.1f, -.2f);
								var a = At(-.5f, -.5f, -.5f);
								var b = At(.5f, -.5f, -.5f);
								result.Face(a, ridge, tip, new(0, 0), new(.5f, .4f), new(.5f, 1), surface, true);
								result.Face(ridge, b, tip, new(.5f, .4f), new(1, 0), new(.5f, 1), surface, true);
								break;
							case SolidShape.Cylinder:
							case SolidShape.Cone:
							case SolidShape.Oval:
							case SolidShape.Rock:
								Round(result, transform, size, sides, shape.Shape, surface, random);
								break;
							default:
								throw new ArgumentOutOfRangeException(nameof(shape.Shape));
						}

						Vector3 At(float x, float y, float z)
						{
							return transform.MultiplyPoint3x4(new Vector3(x, y, z));
						}

						void Prism(Vector2[] profile)
						{
							var o = (Vector2)center;
							for (int k = 0; k < profile.Length; k++)
							{
								var p = profile[k];
								var q = profile[(k + 1) % profile.Length];
								float width = Vector2.Distance(Vector2.Scale(p, size), Vector2.Scale(q, size));
								var l = At(p.x, p.y, -.5f);
								var r = At(q.x, q.y, -.5f);
								var u = At(p.x, p.y, .5f);
								var v = At(q.x, q.y, .5f);
								if (Mathf.Approximately(p.x, q.x))
								{
									result.Quad(l, u, v, r, center.z, center.z + size.z, o.y, o.y + width, surface, true);
								}
								else
								{
									result.Quad(l, r, v, u, o.x, o.x + width, center.z, center.z + size.z, surface);
								}
							}
							for (int side = -1; side <= 1; side += 2)
							{
								Vector3 V(int k)
								{
									var p = profile[Math.Min(k, profile.Length - 1)];
									return At(p.x, p.y, side * .5f);
								}

								if (profile.Length == 3)
								{
									result.Face(V(0), V(1), V(2), o, o + new Vector2(size.x, 0),
										o + new Vector2((profile[2].x + .5f) * size.x, size.y), surface, side < 0);
								}
								else
								{
									result.Quad(V(0), V(1), V(2), V(3), o.x, o.x + size.x, o.y, o.y + size.y, surface, side < 0);
								}
							}
						}
					}
				}
			}
			return result.Finish();
		}

		private static void Round(GeometryDraft draft, Matrix4x4 transform, Vector3 size, int sides, SolidShape shape,
			GeometrySurface surface, System.Random random)
		{
			bool round = shape == SolidShape.Oval || shape == SolidShape.Rock;
			int steps = round ? Math.Max(3, sides / 2) : shape == SolidShape.Cone ? 2 : 3;
			var previous = new Vector3[sides];
			var current = new Vector3[sides];
			float circumference = Mathf.PI * Mathf.Max(size.x, size.z);
			for (int j = 0; j <= steps; j++)
			{
				float angle = Mathf.PI * (j / (float)steps - .5f);
				float radius = j == 0 || j == steps ? 0 : round ? Mathf.Cos(angle) : 1;
				float y = round ? Mathf.Sin(angle) : j < 2 ? -1 : 1;
				for (int i = 0; i < sides; i++)
				{
					float phase = 2 * Mathf.PI * i / sides;
					float r = radius;
					if (shape == SolidShape.Rock)
					{
						r *= .76f + .40f * (float)random.NextDouble();
					}
					current[i] = transform.MultiplyPoint3x4(.5f * new Vector3(Mathf.Cos(phase) * r, y, Mathf.Sin(phase) * r));
				}
				if (j != 0)
				{
					for (int i = 0; i < sides; i++)
					{
						int next = (i + 1) % sides;
						float from = i * circumference / sides;
						float to = (i + 1) * circumference / sides;
						float low = round ? size.y * (j - 1) / steps : j >= 3 ? size.y : 0f;
						float high = round ? size.y * j / steps : j >= 2 ? size.y : 0f;
						if (j == 1)
						{
							draft.Face(current[i], current[next], previous[i], new(from, high), new(to, high),
								new((from + to) / 2, round ? low : -size.z * .5f), surface, false);
						}
						else
						{
							draft.Quad(previous[i], previous[next], current[next], current[i], from, to, low,
								j == 3 && !round ? low + size.z * .5f : high, surface, true);
						}
					}
				}
				(previous, current) = (current, previous);
			}
		}
	}
}
