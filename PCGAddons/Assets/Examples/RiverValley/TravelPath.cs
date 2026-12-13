using System;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	[Serializable]
	public sealed class TravelPath
	{
		public Vector3[] Points;
		public float[] Stations;

		public float Length => Stations[^1];

		public void Evaluate(float distance, out Vector3 position, out Quaternion rotation)
		{
			float s = Mathf.Repeat(distance, Length);
			int lo = 0;
			int hi = Stations.Length - 1;
			while (hi - lo > 1)
			{
				int mid = (lo + hi) / 2;
				if (Stations[mid] <= s)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
				}
			}
			float u = Mathf.InverseLerp(Stations[lo], Stations[hi], s);
			position = Vector3.LerpUnclamped(Points[lo], Points[hi], u);
			var forward = (Points[hi] - Points[lo]).normalized;
			float ease = Mathf.Min(.95f, .5f * (Stations[hi] - Stations[lo]));
			bool loop = Points[0] == Points[^1];
			if (s - Stations[lo] < ease && (lo > 0 || loop))
			{
				int previous = lo > 0 ? lo - 1 : Points.Length - 2;
				float t = .5f * (1 - (s - Stations[lo]) / ease);
				forward = Vector3.LerpUnclamped(forward, (Points[lo] - Points[previous]).normalized, t);
			}
			else if (Stations[hi] - s < ease && (hi < Points.Length - 1 || loop))
			{
				int next = hi < Points.Length - 1 ? hi + 1 : 1;
				float t = .5f * (1 - (Stations[hi] - s) / ease);
				forward = Vector3.LerpUnclamped(forward, (Points[next] - Points[hi]).normalized, t);
			}
			rotation = Quaternion.LookRotation(forward.sqrMagnitude > .0001f ? forward : Points[hi] - Points[lo], Vector3.up);
		}
	}
}
