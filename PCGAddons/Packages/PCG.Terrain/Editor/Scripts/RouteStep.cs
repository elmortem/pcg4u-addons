using UnityEngine;

namespace PCG.Terrain
{
	internal readonly struct RouteStep
	{
		public readonly Vector3 Point;
		public readonly int Owner;
		public readonly float Along;

		public RouteStep(Vector3 point, int owner, float along)
		{
			Point = point;
			Owner = owner;
			Along = along;
		}
	}
}
