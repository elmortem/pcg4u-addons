using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Splines.Tools
{
	internal sealed class PathProgress
	{
		private readonly AnimationCurve _curve;
		public readonly float Delay;
		public readonly float Duration;

		public PathProgress(string address, AnimationCurve curve, float delay, float duration)
		{
			if (!math.isfinite(delay) || !math.isfinite(duration) || !math.isfinite(delay + duration) || duration < 0)
			{
				throw new ArgumentException($"{address} Delay and Duration must give finite times. Duration cannot be negative.");
			}
			Delay = delay;
			Duration = duration;
			var keys = curve?.keys;
			if (keys == null || keys.Length < 2 || keys[0].time != 0 || keys[0].value != 0
				|| keys[^1].time != 1 || keys[^1].value != 1)
			{
				throw new ArgumentException($"{address} Progress must start at (0, 0) and end at (1, 1).");
			}
			for (int i = 1; i < keys.Length; i++)
			{
				var a = keys[i - 1];
				var b = keys[i];
				double span = (double)b.time - a.time;
				double rise = (double)b.value - a.value;
				double left = (a.weightedMode & WeightedMode.Out) != 0 ? a.outWeight : 1.0 / 3;
				double right = (b.weightedMode & WeightedMode.In) != 0 ? b.inWeight : 1.0 / 3;
				if (!(span > 0 && rise >= 0 && left >= 0 && left <= 1 && right >= 0 && right <= 1)
					|| !math.isfinite(a.outTangent) || !math.isfinite(b.inTangent)
					|| !Increasing(left, right, 1)
					|| !Increasing(a.outTangent * left * span, b.inTangent * right * span, rise))
				{
					throw new ArgumentException($"{address} Progress must be continuous and nondecreasing between keys {i - 1} and {i}.");
				}
			}
			_curve = new AnimationCurve(keys);
		}

		private static bool Increasing(double left, double right, double range)
		{
			if (left < 0 || right < 0)
			{
				return false;
			}
			double middle = range - left - right;
			if (middle >= 0)
			{
				return true;
			}
			return left * right >= middle * middle;
		}

		public float Time(float arc) => Delay + Duration * _curve.Evaluate(arc);
	}
}
