using System;
using PCG.GraphModel;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Join sections by increasing Z. Sections can have different numbers of points.",
		DisplayName = "Loft Sections",
		Category = "Geometry",
		Tags = new[] { "geometry", "loft", "sections" })]
	public sealed class LoftSectionsNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Connect two or more sections at distinct stations. Align the start points of their outlines.")]
		public GeometrySection Sections;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Close the first and last sections if the outlines are closed.")]
		public bool Caps = true;

		[Output]
		[PcgMemberInfo("Loft mesh data.")]
		public GeometryMesh Geometry => default;
	}
}
