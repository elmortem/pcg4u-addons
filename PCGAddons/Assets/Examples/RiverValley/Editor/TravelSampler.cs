using System;
using System.Collections.Generic;
using PCG.Splines;
using UnityEngine;
using UnityEngine.Splines;

namespace PCG.Geometry.Examples
{
	internal sealed class TravelSampler
	{
		private readonly List<TravelItem> _items = new();
		private readonly List<TravelPath> _paths = new();
		private readonly Dictionary<int, int> _indices = new();

		public void Append(PcgSplineSet lanes, int route, float start, float period)
		{
			if (route < 0)
			{
				_items.Add(new TravelItem { Path = -1 });
				return;
			}
			if (route >= lanes.Count)
			{
				throw new ArgumentException("Connect the lanes that supplied the site route indices.");
			}
			if (!_indices.TryGetValue(route, out int index))
			{
				index = _paths.Count;
				_indices.Add(route, index);
				var spline = lanes[route];
				var points = new List<Vector3>();
				var stations = new List<float>();
				float length = 0;
				for (int i = 0; i < spline.Count - (spline.Closed ? 0 : 1); i++)
				{
					var curve = spline.GetCurve(i);
					int count = spline.GetTangentMode(i) == TangentMode.Linear && spline.GetTangentMode((i + 1) % spline.Count) == TangentMode.Linear
						? 1 : Mathf.Clamp(Mathf.CeilToInt(spline.GetCurveLength(i) * 1.5f), 3, 1024);
					for (int k = i == 0 ? 0 : 1; k <= count; k++)
					{
						Vector3 p = CurveUtility.EvaluatePosition(curve, (float)k / count);
						if (points.Count > 0)
						{
							float step = Vector3.Distance(p, points[^1]);
							if (step < .0001f)
							{
								continue;
							}
							length += step;
						}
						points.Add(p);
						stations.Add(length);
					}
				}
				if (length < .001f)
				{
					throw new ArgumentException("A travel path needs two distinct points.");
				}
				_paths.Add(new TravelPath { Points = points.ToArray(), Stations = stations.ToArray() });
			}
			_items.Add(new TravelItem { Path = index, Start = start, Period = period });
		}

		public void Store(GroupBatch batch, float speed, float stride)
		{
			if (_paths.Count > 0)
			{
				batch.Paths = _paths.ToArray();
				batch.Travel = _items.ToArray();
				batch.Speed = speed;
				batch.Stride = stride;
			}
		}
	}
}
