using UnityEngine;

namespace PCG.Geometry.Examples
{
	internal sealed class WalkingPose
	{
		private readonly Vector3[] _points;
		private readonly Vector3[] _normals;
		private readonly Vector3[] _deformed;
		private readonly Vector3[] _directions;
		private readonly int[] _joint;
		private readonly float[] _blend;
		private readonly Matrix4x4[] _bones = new Matrix4x4[16];
		private readonly float _scale;
		private readonly float _stride;

		public WalkingPose(Mesh mesh, float scale, float stride)
		{
			_scale = scale;
			_stride = stride;
			_points = mesh.vertices;
			_normals = mesh.normals;
			_deformed = new Vector3[_points.Length];
			_directions = new Vector3[_points.Length];
			_joint = new int[_points.Length];
			_blend = new float[_points.Length];
			var uv = mesh.uv;
			for (int i = 0; i < _points.Length; i++)
			{
				var p = _points[i] / scale;
				int side = p.x < 0 ? 0 : 8;
				int band = Mathf.FloorToInt(uv[i].y * 8);
				if (band == 0)
				{
					_joint[i] = side + (p.y > .75f ? 0 : 1);
					_blend[i] = p.y > .75f ? Fade(p.y, .92f, .75f) : Fade(p.y, .57f, .435f);
				}
				else if (band == 1 || band == 2)
				{
					_joint[i] = side + (p.y > 1.28f && band == 1 ? 4 : 5);
					_blend[i] = band == 2 ? 1 : p.y > 1.28f ? Fade(p.y, 1.49f, 1.28f) : Fade(p.y, 1.19f, 1.046f);
				}
				else if (band == 3)
				{
					_joint[i] = side + 3;
				}
				else
				{
					_joint[i] = band == 7 || band == 6 && uv[i].x >= .875f ? 7 : 4;
				}
			}
		}

		private static float Fade(float y, float high, float low)
		{
			float f = Mathf.InverseLerp(high, low, y);
			return f * f * (3 - 2 * f);
		}

		private Matrix4x4 Around(Vector3 origin, float pitch, float yaw)
		{
			var q = Quaternion.Euler(pitch, yaw, 0);
			return Matrix4x4.TRS((origin - q * origin) * _scale, q, Vector3.one);
		}

		public void Apply(Mesh mesh, float phase)
		{
			float swing = Mathf.Sin(phase);
			float rise = .001f - .063f * swing * swing;
			var hips = Matrix4x4.Translate(new Vector3(-.023f * Mathf.Cos(phase), rise, 0) * _scale);
			var chest = hips * Around(new Vector3(0, 1.12f, 0), 1.6f, swing * 7);
			for (int side = 0; side < 2; side++)
			{
				int k = 8 * side;
				float sign = 2 * side - 1;
				float t = Mathf.Repeat(phase / (2 * Mathf.PI) + .25f + (1 - side) * .5f, 1);
				float u = Mathf.Min(1, 2 * t);
				float lift = Mathf.Sin(Mathf.PI * u);
				float z = (t <= .5f ? Mathf.SmoothStep(0, 1, u) - .5f : (1.5f - 2 * t)) * _stride / _scale;
				float y = .82f + rise - lift * .117f;
				float length = Mathf.Clamp(Mathf.Sqrt(y * y + z * z), .12f, .835f);
				float bend = Mathf.Acos(length / .836f) * Mathf.Rad2Deg;
				float pitch = -Mathf.Atan2(z, y) * Mathf.Rad2Deg;
				var hip = new Vector3(.098f * sign, .92f, 0);
				var knee = new Vector3(.109f * sign, .502f, .018f);
				var ankle = new Vector3(.108f * sign, .10f, -.014f);
				_bones[k] = hips;
				_bones[k + 1] = hips * Around(hip, pitch - bend + 2.4f, 0);
				_bones[k + 2] = _bones[k + 1] * Around(knee, 2 * bend - 6.8f, 0);
				_bones[k + 3] = _bones[k + 2] * Around(ankle, 4.4f - pitch - bend + lift * 17, 0);
				float push = sign * swing;
				_bones[k + 4] = chest;
				_bones[k + 5] = chest * Around(new Vector3(sign * .207f, 1.405f, 0), push * 16 + 2, 0);
				_bones[k + 6] = _bones[k + 5] * Around(new Vector3(sign * .263f, 1.117f, -.018f), -7 + 5 * push, 0);
				_bones[k + 7] = chest * Around(new Vector3(0, 1.52f, 0), -1.6f, -swing * 5);
			}
			for (int i = 0; i < _points.Length; i++)
			{
				int joint = _joint[i];
				var position = _bones[joint].MultiplyPoint3x4(_points[i]);
				var normal = _bones[joint].MultiplyVector(_normals[i]);
				if (_blend[i] > 0)
				{
					position = Vector3.LerpUnclamped(position, _bones[joint + 1].MultiplyPoint3x4(_points[i]), _blend[i]);
					normal = Vector3.LerpUnclamped(normal, _bones[joint + 1].MultiplyVector(_normals[i]), _blend[i]).normalized;
				}
				_deformed[i] = position;
				_directions[i] = normal;
			}
			mesh.vertices = _deformed;
			mesh.normals = _directions;
		}
	}
}
