using System;
using PCG.GraphModel;
using PCG.Masks;
using PCG.Points;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace PCG.SelectPoints
{
	[Serializable]
	[PcgNodeInfo("Classifies points by still water depth inside a plane, paint masks or projected HDRP meshes.",
		DisplayName = "Water Coverage",
		Category = "Select Points",
		Tags = new[] { "water", "depth", "shore", "coverage", "hdrp" })]
	public sealed class WaterCoverageNode : PcgPreviewNode
	{
		[Input]
		[PcgMemberInfo("Point clouds to classify in world space.")]
		public PcgPointCloud Points = new();

		[Input]
		[PcgMemberInfo("HDRP surface that sets the still water level. Required for nonempty point clouds.")]
		public WaterSurface WaterSurface;

		[NodeEnum]
		[PcgMemberInfo("Test all XZ positions, the painted areas or the triangles of the active custom surface meshes.")]
		public WaterCoverageMode Coverage;

		[Input(MultipleEdges = true)]
		[PcgMemberInfo("Masks in world XZ. The largest value at the point determines coverage.")]
		public PaintMaskData Mask = new(null, Vector3.zero, new Vector2(100, 100));

		[Input]
		[PcgMemberInfo("Minimum mask value for coverage, from zero to one. A point must also be inside a mask rectangle.")]
		public float Threshold = 0.5f;

		[Input]
		[PcgMemberInfo("Height in metres to add to the world Y of the surface.")]
		public float Offset;

		[Input]
		[PcgMemberInfo("Vertical distance in metres from the water level on each side of the shore. Zero disables Shore.")]
		public float Band;

		[Output]
		[PcgMemberInfo("Covered points above the shore band. Includes exact contact when Band is zero.")]
		public PcgPointCloud Above => default;

		[Output]
		[PcgMemberInfo("Covered points below the shore band with positive waterDepth in metres.")]
		public PcgPointCloud Below => default;

		[Output]
		[PcgMemberInfo("Covered points with absolute waterDepth at most Band when Band is positive.")]
		public PcgPointCloud Shore => default;

		[Output]
		[PcgMemberInfo("Uncovered input points with their original attributes.")]
		public PcgPointCloud Outside => default;
	}
}
