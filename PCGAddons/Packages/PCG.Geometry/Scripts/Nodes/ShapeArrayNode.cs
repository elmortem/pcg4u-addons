using System;
using System.Collections.Generic;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Build a two-axis array of parametric shapes with metric UVs and per-face material slots.",
		DisplayName = "Shape Array", Category = "Geometry", Tags = new[] { "geometry", "array", "shape", "solid" })]
	public sealed class ShapeArrayNode : PcgPreviewNode
	{
		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Local shape arrays. Set the center, full dimensions and Euler angles in degrees. A zero repeat count gives one shape.")]
		public List<ShapeGrid> Shapes = new();

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Uniform size factor about the local origin.")]
		public float Scale = 1f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Seed for size variation and irregular surfaces.")]
		public int Seed = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Number of sides on curved shapes.")]
		public int Segments = 12;

		[Output]
		[PcgMemberInfo("Mesh with a surface number on each triangle.")]
		public GeometryMesh Geometry => default;
	}
}
