using System.Collections.Generic;
using System.Threading;
using PCG.Collections;
using PCG.Masks;
using PCG.Points;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace PCG.SelectPoints
{
	internal sealed class WaterCoveragePreview
	{
		public readonly List<(float2 A, float2 B)> Contour = new();
		private readonly float _level;

		public WaterCoveragePreview(float level)
		{
			_level = level;
		}

		public void TraceMasks(List<PcgMaskPixels> masks, float threshold, CancellationToken ct)
		{
			const int steps = 64;
			foreach (var mask in masks)
			{
				float2 delta = mask.Size / steps;
				float2 x = new float2(delta.x, 0);
				float2 z = new float2(0, delta.y);
				for (int i = 0; i < steps; i++)
				{
					ct.ThrowIfCancellationRequested();
					for (int j = 0; j < steps; j++)
					{
						float2 p = mask.Offset + new float2(i, j) * delta;
						float2 mid = p + delta * 0.5f;
						if (!mask.TrySample(mid, out float value) || value < threshold)
						{
							continue;
						}
						Edge(mid - x, p, p + z);
						Edge(mid + x, p + x, p + delta);
						Edge(mid - z, p, p + x);
						Edge(mid + z, p + z, p + delta);
					}
				}
			}

			void Edge(float2 adjacent, float2 a, float2 b)
			{
				if (!WaterCoverageNodeExecutor.InMasks(adjacent, masks, threshold))
				{
					Contour.Add((a, b));
				}
			}
		}

		public void Draw(Transform transform, PcgCollection above, PcgCollection below, PcgCollection shore, PcgCollection outside)
		{
			using var scope = new Handles.DrawingScope(Color.cyan, Matrix4x4.identity);
			foreach (var (a, b) in Contour)
			{
				Handles.DrawLine(new Vector3(a.x, _level, a.y), new Vector3(b.x, _level, b.y));
			}
			DrawPoints(transform, above, Color.red, true);
			DrawPoints(transform, below, Color.blue, true);
			DrawPoints(transform, shore, Color.green, false);
			DrawPoints(transform, outside, Color.gray, false);
		}

		private static void DrawPoints(Transform transform, PcgCollection collection, Color tint, bool depth)
		{
			foreach (var element in collection.Elements)
			{
				var cloud = (PcgPointCloud)element.Data;
				var column = depth ? cloud.Attributes.GetColumn<float>("waterDepth") : null;
				for (int i = 0; i < cloud.Count; i++)
				{
					var world = transform.TransformPoint(cloud[i].Position);
					Handles.color = depth ? Color.Lerp(Color.cyan, tint, math.saturate(math.abs(column.Values[i]) * 0.2f)) : tint;
					float radius = HandleUtility.GetHandleSize(world) * 0.025f;
					Handles.DrawLine(world - Vector3.right * radius, world + Vector3.right * radius);
					Handles.DrawLine(world - Vector3.forward * radius, world + Vector3.forward * radius);
				}
			}
		}
	}
}
