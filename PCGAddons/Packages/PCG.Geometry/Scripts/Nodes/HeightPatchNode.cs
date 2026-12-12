using System;
using System.Collections.Generic;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Build a sampled height field. Blend oriented regions with slopes, edge falloff, noise and surface indices.",
		DisplayName = "Height Patch", Category = "Geometry", Tags = new[] { "geometry", "height", "terrain" })]
	public sealed class HeightPatchNode : PcgPreviewNode
	{
		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Patch center in world units.")]
		public Vector3 Center;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Width along X and length along Z.")]
		public Vector2 Size = new(10f, 10f);

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Number of cells on each axis.")]
		public int Resolution = 64;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Seed for height and boundary noise.")]
		public int Seed = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Blend in list order. Use a negative surface to keep the previous material. Set Relative to add height.")]
		public List<HeightBand> Layers = new();

		[Output]
		[PcgMemberInfo("Indexed surface with shared vertices, metric UVs and triangle material slots.")]
		public GeometryMesh Geometry => default;
	}
}