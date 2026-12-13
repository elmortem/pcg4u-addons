using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Instances;

namespace PCG.BRG
{
	[PcgNodeInfo("Groups game object instances by prefab for BatchRendererGroup rendering.",
		DisplayName = "Game Object To BRG",
		Category = "Instances",
		Tags = new[] { "brg", "instances", "batch", "render" })]
	[System.Serializable]
	public class GameObjectToBrgNode : PcgPreviewNode
	{
		[PcgMemberInfo("Whether the node produces instances.", Tags = new[] { "enabled" })]
		public bool Enabled = true;

		[NodeEnum]
		[PcgMemberInfo("Read a single mesh or all active mesh renderers and the LOD group.")]
		public BrgPrototypeMode Prototype;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Optional Float4 attribute on each instance. Leave empty for white.")]
		public string ColorSelector = "";

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Size of one spatial cell in world meters.")]
		public float CellSize = 64;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum instances per spatial block. The graphics backend can require smaller blocks.")]
		public int MaxItems = 1024;

		[NodeEnum]
		[PcgMemberInfo("Keep renderer shadow settings or disable shadow casting and receiving.")]
		public BrgShadowMode ShadowMode;

		[Input]
		[PcgMemberInfo("Game object instances to group by prefab.", Tags = new[] { "instances", "source" })]
		public List<GameObjectInstanceData> Instances = new();

		[Output]
		[PcgMemberInfo("Instances grouped per prefab for BRG.", Tags = new[] { "brg", "instances", "results" })]
		public List<BrgInstanceData> Results => default;
	}
}
