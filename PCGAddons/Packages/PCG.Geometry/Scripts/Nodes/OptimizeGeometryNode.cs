using System;
using System.Collections.Generic;
using PCG.GraphModel;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Remove unused vertices, weld matching vertices and map surfaces into an atlas.",
		DisplayName = "Optimize Geometry", Category = "Geometry", Tags = new[] { "geometry", "optimize", "weld", "atlas", "material" })]
	public sealed class OptimizeGeometryNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Geometry to process. The node keeps the input unchanged.")]
		public GeometryMesh Source;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Merge vertices with identical positions, UV coordinates and normal directions.")]
		public bool Weld = true;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Allow equal positions and UVs on hard edges to share a vertex and smooth their normal.")]
		public bool SmoothEdges;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Omit repeated triangles that have the same winding, indices and original surface. Keep the first face attributes.")]
		public bool RemoveDuplicates;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Map a source surface to one output surface. Number tiles from zero in the bottom left, row by row. Tile -1 keeps the original UVs. Enable Fit to fit metric UVs into the tile.")]
		public List<GeometryAtlasSlot> Slots = new();

		[Input(Connection = PcgConnectionType.Override)]
		public int Columns = 1;

		[Input(Connection = PcgConnectionType.Override)]
		public int Rows = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Fraction of each tile reserved on each side for texture bleed protection. Use a value from 0 to less than 0.5.")]
		public float Padding;

		[Output]
		public GeometryMesh Geometry => default;
	}
}
