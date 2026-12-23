using System.Collections.Generic;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class RoutePath
	{
		public readonly List<Vector3> Points = new();
		public float Length;
		public float Grade;
	}
}
