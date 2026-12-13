using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class SegmentSettings
	{
		public MeshAxis Forward;
		public MeshTiling Tiling;
		public MeshSeams Seams;
		public MeshUvMode UvMode;
		public Vector3 Scale = Vector3.one;
		public bool CenterWidth = true;
		public Vector2 Offset;
		public float StartTrim;
		public float EndTrim;
		public float MaxStep = 1;
		public Vector3 Up = Vector3.up;
		public bool Miter = true;
		public float Roll;
		public Vector2 UvScale = Vector2.one;
		public Vector2 UvOffset;

		private Vector3[] _sections;

		public void Sample(AnimationCurve width, AnimationCurve height, AnimationCurve bank)
		{
			_sections = new Vector3[257];
			for (int i = 0; i < _sections.Length; i++)
			{
				float t = i / 256f;
				var v = new Vector3(width.Evaluate(t), height.Evaluate(t), bank.Evaluate(t));
				if (!(v.x > 0 && v.y > 0) || !math.isfinite(v.sqrMagnitude))
				{
					throw new ArgumentException("Use a positive width, a positive height and a finite banking angle at every station.");
				}
				_sections[i] = v;
			}
		}

		internal Vector3 At(double fraction)
		{
			if (_sections == null)
			{
				return new Vector3(1, 1, 0);
			}
			float t = Mathf.Clamp01((float)fraction) * 256;
			int index = Mathf.Min(255, (int)t);
			return Vector3.LerpUnclamped(_sections[index], _sections[index + 1], t - index);
		}

		internal void Validate()
		{
			if (!(MaxStep > 0 && Scale.x > 0 && Scale.y > 0 && Scale.z > 0 && StartTrim >= 0 && EndTrim >= 0)
				|| !math.isfinite(MaxStep + Scale.sqrMagnitude + StartTrim + EndTrim + Offset.sqrMagnitude)
				|| !math.isfinite(Up.sqrMagnitude + UvScale.sqrMagnitude + UvOffset.sqrMagnitude + math.abs(Roll))
				|| Up.sqrMagnitude < 1e-10f)
			{
				throw new ArgumentException("Use finite inputs, positive scale and Max Step, nonnegative trims and a nonzero Up direction.");
			}
		}
	}
}
