using System;
using PCG.GraphModel;
using PCG.Splines;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Tile and bend a mesh along splines. Keep the source submeshes and texture coordinates.",
		DisplayName = "Mesh Along Spline", Category = "Geometry",
		Tags = new[] { "mesh", "spline", "road", "tile", "deform", "rail", "bridge" })]
	public sealed class MeshAlongSplineNode : PcgPreviewNode
	{
		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Select the Mesh subasset of a model. The first and last vertices along Forward define one tile.")]
		public Mesh Source;

		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Connect one or more paths from Spline. Each path starts a new sequence of tiles.")]
		public PcgSplineSet Splines = new();

		[NodeEnum]
		[PcgMemberInfo("Choose the direction of travel in the source mesh. Y is up for X and Z. Z is up for Y.")]
		public MeshAxis Forward = MeshAxis.PositiveZ;

		[NodeEnum]
		[PcgMemberInfo("Fit rounds the tile count and scales all tiles. Trim clips the last tile. Whole uses only complete tiles. Stretch uses one tile.")]
		public MeshTiling Tiling = MeshTiling.Fit;

		[NodeEnum]
		[PcgMemberInfo("Remove faces on tile end planes at internal joints, at both ends, or keep every source face.")]
		public MeshSeams Seams = MeshSeams.RemoveInternal;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Scale width, height and nominal tile length along local X, Y and Z after axis selection.")]
		public Vector3 Scale = Vector3.one;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Center the section between its left and right limits. Disable to use the source pivot.")]
		public bool CenterWidth = true;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Move the section to the right and up in path metres.")]
		public Vector2 Offset;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Leave this many metres clear at the start of each path.")]
		public float StartTrim;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Leave this many metres clear at the end of each path.")]
		public float EndTrim;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum section spacing in metres. Smaller values add triangles to long faces on bends.")]
		public float MaxStep = 1f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Initial up direction. A vertical path uses a perpendicular fallback.")]
		public Vector3 Up = Vector3.up;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Extend the cross section at corners to keep the width on both sides of a turn.")]
		public bool Miter = true;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Turn the section around the direction of travel in degrees.")]
		public float Roll;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Multiply width along the used path. Use positive values from time 0 to 1.")]
		public AnimationCurve WidthByT = AnimationCurve.Linear(0, 1, 1, 1);

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Multiply height along the used path. Use positive values from time 0 to 1.")]
		public AnimationCurve HeightByT = AnimationCurve.Linear(0, 1, 1, 1);

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Add banking in degrees along the used path, from time 0 to 1.")]
		public AnimationCurve BankByT = AnimationCurve.Linear(0, 0, 1, 0);

		[NodeEnum]
		[PcgMemberInfo("Keep UV0, add one U or V per tile, or replace U or V with distance in metres.")]
		public MeshUvMode UvMode;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Multiply the final U and V coordinates.")]
		public Vector2 UvScale = Vector2.one;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Add an offset to the final U and V coordinates.")]
		public Vector2 UvOffset;

		[Output]
		[PcgMemberInfo("Connect to Geometry Output. Surface is the source submesh index. Each face also stores spline and tile.")]
		public GeometryMesh Geometry => default;
	}
}
