using System;
using PCG.Attributes;
using PCG.GraphModel;
using PCG.Points;
using PCG.Terrains;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Measure the join between a mesh and the visible terrain along a closed ring.",
		DisplayName = "Check Surface Seam", Category = "Geometry", Tags = new[] { "holes", "terrain", "gap", "check" })]
	public sealed class CheckSurfaceSeamNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, MultipleEdges = true)]
		[PcgMemberInfo("Terrain sources in world space. Check both tiles on a common edge.")]
		public PcgTerrainSource Tiles;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Single terrain to use when Tiles has no connection.")]
		public TerrainData Terrain;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("World position of the lower terrain corner.")]
		public Vector3 Offset;

		[Input(Connection = PcgConnectionType.Override, Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Ordered points of a simple ring in graph coordinates. Omit the repeated end point.")]
		public PcgPointCloud Ring;

		[NodeEnum]
		[PcgMemberInfo("Choose the insert type. Disconnect the other input.")]
		public GeometrySurfaceInput Source;

		[Input(Connection = PcgConnectionType.Override, Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Triangle surface in graph coordinates.")]
		public GeometryMesh Surface;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Triangle mesh in graph coordinates.")]
		public Mesh Patch;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum distance between sections in world meters.")]
		public float Step = 0.5f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Check this distance on each side of the ring in world meters.")]
		public float SearchRadius = 2f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum difference between heights in meters.")]
		public float MaxHeightGap = 0.01f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum horizontal separation in meters.")]
		public float MaxLateralGap = 0.01f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Required width of common coverage in meters.")]
		public float MinOverlap;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum angle between upward normals in degrees.")]
		public float MaxNormalAngle = 30f;

		[Output]
		[PcgMemberInfo("Ring samples within all limits.")]
		public PcgPointCloud Passed => default;

		[Output]
		[PcgMemberInfo("Ring samples that require attention.")]
		public PcgPointCloud Failed => default;

		[Output]
		[PcgMemberInfo("One row per section in arc order. The worst tile sets the reason at a common edge.")]
		public PcgAttributeSet Metrics => default;

		[Output]
		[PcgMemberInfo("True when the input is valid and every section passes.")]
		public bool Valid => default;
	}
}
