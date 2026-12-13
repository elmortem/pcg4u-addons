using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Splines;

namespace PCG.Splines.Tools
{
	internal sealed class SplineWidthPreview
	{
		public readonly Spline Source;
		private readonly Vector3[] _left;
		private readonly Vector3[] _right;
		private readonly string _label;

		public SplineWidthPreview(Spline spline)
		{
			Source = spline;
			int steps = math.clamp(spline.Count * 16, 32, 2048);
			_left = new Vector3[steps + 1];
			_right = new Vector3[steps + 1];
			float width = SplineWidthUtility.Evaluate(spline, 0, 0);
			_label = $"{width:0.###} m";
			float3 side = math.right();
			for (int i = 0; i <= steps; i++)
			{
				float t = (float)i / steps;
				spline.Evaluate(t, out var point, out var tangent, out var up);
				if (math.lengthsq(tangent) < 1e-10f)
				{
					tangent = spline.EvaluatePosition(math.min(1, t + 0.001f)) - spline.EvaluatePosition(math.max(0, t - 0.001f));
				}
				side = math.normalizesafe(math.cross(up, tangent), side);
				_left[i] = point - side * (width * 0.5f);
				_right[i] = point + side * (width * 0.5f);
			}
		}

		public void Draw(Transform transform)
		{
			using var scope = new Handles.DrawingScope(Color.cyan, transform.localToWorldMatrix);
			Handles.DrawPolyLine(_left);
			Handles.DrawPolyLine(_right);
			int middle = _left.Length / 2;
			Handles.DrawLine(_left[middle], _right[middle]);
			Handles.Label((_left[middle] + _right[middle]) * 0.5f, _label);
		}
	}
}
