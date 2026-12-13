using System.Collections.Generic;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	internal readonly struct PedestrianCrossing
	{
		public readonly float Entry;
		public readonly float Length;
		public readonly Vector3 Origin;
		public readonly Vector3 Across;

		private PedestrianCrossing(float entry, float length, Vector3 origin, Vector3 exit)
		{
			Entry = entry;
			Length = length;
			Origin = origin;
			Across = Vector3.ProjectOnPlane(exit - origin, Vector3.up).normalized;
		}

		public static PedestrianCrossing[] Collect(TravelPath path, float curb)
		{
			var found = new List<PedestrianCrossing>();
			var points = path.Points;
			int count = points.Length - 1;
			for (int i = 0; i < count; i++)
			{
				if (points[i].y < curb || points[i + 1].y >= curb)
				{
					continue;
				}
				int j = (i + 1) % count;
				while (j != i && points[j].y < curb)
				{
					j = (j + 1) % count;
				}
				if (j != i)
				{
					float length = Mathf.Repeat(path.Stations[j] - path.Stations[i], path.Length);
					found.Add(new PedestrianCrossing(path.Stations[i], length, points[i], points[j]));
				}
			}
			return found.ToArray();
		}
	}
}
