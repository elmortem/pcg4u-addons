using System;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class RockField
	{
		private readonly float[] _samples;
		private readonly int _width;
		private readonly int _height;

		public RockField(int width, int height, Color[] source)
		{
			if (width <= 0 || height <= 0 || (long)width * height != source.Length)
			{
				throw new ArgumentException("Use one sample per height texel.");
			}
			_samples = new float[source.Length];
			_width = width;
			_height = height;
			for (int i = 0; i < source.Length; i++)
			{
				float value = source[i].r;
				if (!float.IsFinite(value))
				{
					throw new ArgumentException("The rock height map contains invalid samples.");
				}
				_samples[i] = Mathf.Clamp01(value);
			}
		}

		public float Sample(float u, float v)
		{
			float x = (u - Mathf.Floor(u)) * _width - .5f;
			float y = (v - Mathf.Floor(v)) * _height - .5f;
			int i = Mathf.FloorToInt(x);
			int j = Mathf.FloorToInt(y);
			float tx = x - i;
			float ty = y - j;
			i = (i + _width) % _width;
			j = (j + _height) % _height;
			int k = (i + 1) % _width;
			int a = j * _width;
			int b = (j + 1) % _height * _width;
			return Mathf.LerpUnclamped(Mathf.LerpUnclamped(_samples[a + i], _samples[a + k], tx),
				Mathf.LerpUnclamped(_samples[b + i], _samples[b + k], tx), ty);
		}
	}
}
