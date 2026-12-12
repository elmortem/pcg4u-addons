using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Instances;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	[Serializable]
	[PcgNodeInfo("Blend surface IDs into an HDRP Layered Lit material. Set Vertex Color Mode to Multiply. Unassigned IDs use the base layer.", DisplayName = "Blend Ground", Category = "Examples/River Valley")]
	public sealed class BlendGroundNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		public GeometryMesh Geometry;
		[Input(Connection = PcgConnectionType.Override)]
		public Material Material;
		public string Name = "Ground";
		public List<int> Layer1 = new() { 1 };
		public List<int> Layer2 = new() { 2 };
		public List<int> Layer3 = new() { 3 };
		[Range(0, 12)]
		public int BlendPasses = 4;
		[Output]
		public List<MeshInstanceData> Results => default;
	}
}
