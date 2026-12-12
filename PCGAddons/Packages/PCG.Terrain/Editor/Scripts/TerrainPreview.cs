using System;
using UnityEngine;

namespace PCG.Terrain
{
	internal sealed class TerrainPreview
	{
		private readonly Vector3[] _lines;
		private int _count;

		public TerrainPreview(TerrainData terrain, Vector3 offset, PcgTerrainGrid grid, RectInt window, PcgTerrainLayerPayload layer)
		{
			int stride = Math.Max(1, (int)Math.Ceiling(Math.Max(window.width, window.height) / 56.0));
			_lines = new Vector3[57 * 57 * 4];
			Vector3 size = terrain.size;
			int bottom = window.y;
			int left = window.x;
			for (int z = bottom; z < window.yMax; z += stride)
			{
				for (int x = left; x < window.xMax; x += stride)
				{
					int index = (z - bottom) * window.width + x - left;
					if (layer != null && layer.Weight(index) <= 0)
					{
						continue;
					}
					var point = Point(x, z, index);
					if (layer == null)
					{
						if (x > left)
						{
							Line(point, Point(x - stride, z, 0));
						}
						if (z > bottom)
						{
							Line(point, Point(x, z - stride, 0));
						}
					}
					else
					{
						float scale = 0.4f * stride * layer.Weight(index);
						var dx = Vector3.right * (float)grid.SpacingX * scale;
						var dz = Vector3.forward * (float)grid.SpacingZ * scale;
						Line(point - dx, point + dx);
						Line(point - dz, point + dz);
					}
				}
			}

			Vector3 Point(int x, int z, int index)
			{
				double wx = grid.WorldX(x);
				double wz = grid.WorldZ(z);
				float h = offset.y + terrain.GetInterpolatedHeight((float)((wx - offset.x) / size.x), (float)((wz - offset.z) / size.z));
				if (layer != null && layer.Channel == PcgTerrainChannel.Height)
				{
					h = PcgTerrainMath.Blend(h, layer.Value(index), layer.Weight(index), layer.HeightMode);
				}
				return new Vector3((float)wx, h + 0.05f, (float)wz);
			}
		}

		private void Line(Vector3 a, Vector3 b)
		{
			_lines[_count++] = a;
			_lines[_count++] = b;
		}

		public void Draw(Color color)
		{
			var previousColor = Gizmos.color;
			var matrix = Gizmos.matrix;
			try
			{
				Gizmos.color = color;
				Gizmos.matrix = Matrix4x4.identity;
				Gizmos.DrawLineList(_lines.AsSpan(0, _count));
			}
			finally
			{
				Gizmos.color = previousColor;
				Gizmos.matrix = matrix;
			}
		}
	}
}
