using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Splines;
using PCG.Utilities;
using UnityEngine;
using UnityEngine.Splines;

namespace PCG.Terrain
{
	internal static class TerrainChannels
	{
		public static async UniTask<List<TerrainBrush>> ReadAsync(IReadOnlyList<PcgSplineSet> sets, float width,
			float spacingX, float spacingZ, OperationScope scope, CancellationToken ct)
		{
			var brushes = new List<TerrainBrush>();
			foreach (var set in sets)
			{
				if (set == null)
				{
					continue;
				}
				foreach (var spline in set.Splines)
				{
					if (spline.Count < 2)
					{
						continue;
					}
					float length = spline.GetLength();
					if (!float.IsFinite(length) || length <= 0 || !float.IsFinite(width) || width <= 0)
					{
						throw new ArgumentException("Connect channels with positive length and width.");
					}
					float arc = 0;
					float radius = SplineWidthUtility.Evaluate(spline, 0, width) * 0.5f;
					int count = spline.Closed ? spline.Count : spline.Count - 1;
					for (int i = 0; i < count; i++)
					{
						int next = (i + 1) % spline.Count;
						arc += spline.GetCurveLength(i);
						float end = SplineWidthUtility.Evaluate(spline, next == 0 ? 0 : Mathf.Clamp01(arc / length), width) * 0.5f;
						Vector3 a = spline[i].Position;
						Vector3 b = spline[next].Position;
						float minimum = RiverReach.MinimumRadius(b - a, spacingX, spacingZ);
						brushes.Add(new TerrainBrush(a, b, Math.Max(minimum, radius), Math.Max(minimum, end)));
						radius = end;
						if (scope.ShouldYield(ct: ct))
						{
							await scope.YieldAsync(ct);
						}
					}
				}
			}
			return brushes;
		}
	}
}
