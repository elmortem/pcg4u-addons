using System;
using System.Collections.Generic;
using PCG.GraphModel;

namespace PCG.Geometry.Examples
{
	[Serializable]
	[PcgNodeInfo("Interpolate a grid of control points as a set of curved surface patches.", DisplayName = "Surface Patches", Category = "Examples/Meridian")]
	public sealed class SkinNode : PcgPreviewNode
	{
		public List<SkinPatch> Patches = new();

		[Input]
		public float Scale = 1f;

		[Output]
		public GeometryMesh Geometry => default;
	}
}
