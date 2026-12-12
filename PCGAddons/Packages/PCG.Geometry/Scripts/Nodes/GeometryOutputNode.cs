using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Instances;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Create scene meshes for preview or generation. Other geometry nodes only emit data.",
		DisplayName = "Geometry Output",
		Category = "Geometry",
		Tags = new[] { "geometry", "instances", "output" })]
	public sealed class GeometryOutputNode : PcgPreviewNode
	{
		[PcgMemberInfo("Enable mesh creation.")]
		public bool Enabled = true;

		[PcgMemberInfo("Return the mesh instances without creating scene objects. Use this for model subgraphs.")]
		public bool DataOnly;

		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Connect one or more meshes.")]
		public GeometryMesh Geometry;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Name of each generated mesh.")]
		public string Name = "Geometry";

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Material for the generated surfaces.")]
		public Material Material;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Optional material for end caps and annular rims.")]
		public Material CapMaterial;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Optional material for the inside of a hollow extrusion.")]
		public Material InteriorMaterial;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Optional material for bevel faces.")]
		public Material BevelMaterial;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Optional material for raised panel tops.")]
		public Material PanelTopMaterial;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Optional material for panel sides.")]
		public Material PanelEdgeMaterial;

		[PcgMemberInfo("Additional material slots from surface number 6. An empty slot uses the main material.")]
		public List<Material> ExtraMaterials = new();

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use the generated mesh as a mesh collider.")]
		public bool Collider;

		[Output]
		[PcgMemberInfo("Mesh instances supplied to the graph host.")]
		public List<MeshInstanceData> Results => default;
	}
}
