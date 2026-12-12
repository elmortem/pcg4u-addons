using System;
using PCG.GraphModel;
using PCG.Points;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Lay out equal cells on a planar mesh. Trim panels at edges and openings.",
		DisplayName = "Panel Grid",
		Category = "Geometry",
		Tags = new[] { "geometry", "panel", "grid", "stagger", "tile" })]
	public sealed class PanelGridNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Select coplanar faces with the same winding. Use a sheet or one cap.")]
		public GeometryMesh Source;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set the row direction. Its projection on the plane must be nonzero.")]
		public Vector3 Right = Vector3.right;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set the cell width and row height, including gaps.")]
		public Vector2 CellSize = Vector2.one;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Offset the grid in its two planar axes. This is the lower left corner of cell (0, 0).")]
		public Vector2 GridOrigin;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Shift odd rows by this fraction of a cell width. Use 0.5 for a staggered grid.")]
		public float RowShift;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set the gap between adjacent panels. Keep it below both cell dimensions.")]
		public float Gap = 0.02f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set the positive distance from the base to the panel top.")]
		public float Height = 0.03f;

		[Output]
		[PcgMemberInfo("One attachment point per connected panel. Read panelId, panelRow, panelColumn and panelArea.")]
		public PcgPointCloud Centers => default;

		[Output]
		[PcgMemberInfo("Clipped panel tops and sides. Merge with the support to retain the base.")]
		public GeometryMesh Geometry => default;
	}
}
