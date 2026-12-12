using System.Collections.Generic;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	[System.Obsolete("Open the example scene and use its PCG graph. Existing recipes are retained for reference.")]
	public sealed class LandscapeExample : ScriptableObject
	{
		public GameObject Lighting;
		public PcgSubGraph Layout;
		public List<PcgSubGraph> Models = new();
		public int Layer;
	}
}
