using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Points;
using UnityEngine;

namespace PCG.BRG
{
	[Serializable]
	[PcgNodeInfo("Builds BatchRendererGroup containers from points or grouped instances.",
		DisplayName = "BRG Output", Category = "Instances",
		Tags = new[] { "brg", "instances", "batch", "render", "output" })]
	public sealed class BrgOutputNode : PcgPreviewNode
	{
		[PcgMemberInfo("Select one source for this output.")]
		public BrgOutputMode Mode;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Disable to clear the containers of this output.")]
		public bool Enabled = true;

		[Input(MultipleEdges = true)]
		[PcgMemberInfo("Point clouds in graph space for Points mode.")]
		public PcgPointCloud Points;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("One prefab for all points. Leave empty to use Prefab Selector.")]
		public GameObject Prefab;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Name of an AssetRef column that specifies the prefab for each point.")]
		public string PrefabSelector;

		[Input(MultipleEdges = true)]
		[PcgMemberInfo("Groups of instances for Batches mode.")]
		public List<BrgInstanceData> Batches = new();

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Optional group under the maker parent.")]
		public string Group;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Optional BRG copy shader. Leave empty to use the package shader.")]
		public ComputeShader Memcpy;

		[Output]
		[PcgMemberInfo("One batch for each prefab in first occurrence order. Connect to Result.")]
		public List<BrgInstanceData> Results => default;
	}
}
