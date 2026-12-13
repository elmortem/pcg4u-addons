using System;
using PCG.Geometry;
using PCG.GraphModel;
using PCG.Points;
using PCG.Terrain;
using UnityEngine;

namespace PCG.GeometryTerrain
{
	[Serializable]
	[PcgNodeInfo("Sample a mesh in world space on the terrain height grid. Apply the layer through Terrain Stack Source.",
		DisplayName = "Geometry Heights Layer", Category = "Terrain", Tags = new[] { "mesh", "geometry", "height", "terrain", "raster" })]
	public sealed class GeometryHeightsLayerNode : TerrainLayerNode
	{
		[NodeEnum]
		[PcgMemberInfo("Select the source for height samples. Disconnect the other input.")]
		public GeometrySurfaceInput Source;

		[Input(Connection = PcgConnectionType.Override, Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Triangle surface in graph coordinates.")]
		public GeometryMesh Surface;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Mesh in graph coordinates. All submeshes must contain triangles.")]
		public Mesh Mesh;

		[NodeEnum]
		[PcgMemberInfo("Use a complete rectangular height grid or interpolate the actual triangles.")]
		public HeightSampling Sampling;

		[NodeEnum]
		[PcgMemberInfo("Skip samples with different heights, or choose the highest or lowest height.")]
		public HeightOverlap Overlap;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Blend factor from zero to one.")]
		public float Opacity = 1f;

		[NodeEnum]
		[PcgMemberInfo("Stop at an invalid height or limit it to the terrain height range.")]
		public HeightOutOfRange OutOfRange;

		[Output]
		[PcgMemberInfo("Grid samples excluded for overlap or limited to the supported height range.")]
		public PcgPointCloud Problems => default;
	}
}
