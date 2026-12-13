using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine.Splines;

namespace PCG.Splines
{
	public static class SplineWidthUtility
	{
		public const string DataKey = "pcg.width";

		public static bool TryEvaluate(Spline spline, float normalizedT, out float width)
		{
			width = 0f;
			if (!spline.TryGetFloatData(DataKey, out var data) || data == null || data.Count == 0)
				return false;

			width = data.Evaluate(spline, math.clamp(normalizedT, 0f, 1f), PathIndexUnit.Normalized, InterpolatorUtility.LerpFloat);
			return math.isfinite(width);
		}

		public static float Evaluate(Spline spline, float normalizedT, float fallback)
		{
			return TryEvaluate(spline, normalizedT, out float width) ? width : fallback;
		}

		public static void SetConstant(Spline spline, float width)
		{
			var data = Reset(spline, PathIndexUnit.Normalized, width);
			data.Add(0f, width);
		}

		public static void SetSamples(Spline spline, IReadOnlyList<float> normalizedTimes, IReadOnlyList<float> widths)
		{
			int count = math.min(normalizedTimes.Count, widths.Count);
			var data = Reset(spline, PathIndexUnit.Normalized, count > 0 ? widths[0] : 0f);
			for (int i = 0; i < count; i++)
			{
				data.Add(math.clamp(normalizedTimes[i], 0f, 1f), widths[i]);
			}
		}

		public static void Copy(Spline source, Spline target)
		{
			if (source == target || !source.TryGetFloatData(DataKey, out var sourceData) || sourceData == null)
			{
				return;
			}

			var targetData = Reset(target, sourceData.PathIndexUnit, sourceData.DefaultValue);
			foreach (var point in sourceData)
			{
				targetData.Add(point);
			}
		}

		private static SplineData<float> Reset(Spline spline, PathIndexUnit unit, float defaultValue)
		{
			var data = spline.GetOrCreateFloatData(DataKey);
			data.Clear();
			data.PathIndexUnit = unit;
			data.DefaultValue = defaultValue;
			return data;
		}

		public static void CopyResampled(Spline source, Spline target, IReadOnlyList<float> normalizedTimes)
		{
			if (!source.TryGetFloatData(DataKey, out var data) || data == null || data.Count == 0)
				return;

			var widths = new float[normalizedTimes.Count];
			for (int i = 0; i < normalizedTimes.Count; i++)
				widths[i] = data.Evaluate(source, normalizedTimes[i], PathIndexUnit.Normalized, InterpolatorUtility.LerpFloat);

			SetSamples(target, normalizedTimes, widths);
		}
	}
}
