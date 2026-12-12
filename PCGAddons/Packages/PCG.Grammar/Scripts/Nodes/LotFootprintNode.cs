using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Polygons;
using UnityEngine;

namespace PCG.Grammar
{
	[Serializable]
	[PcgNodeInfo("Inset lots, clip a custom footprint to each parcel, or draw a standalone contour.",
		DisplayName = "Lot Footprint", Category = "Grammar", Tags = new[] { "grammar", "lots", "regions", "frontage", "outline" })]
	public sealed class LotFootprintNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Parcel outlines, holes and region attributes.")]
		public RegionSet Lots;

		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Optional road regions used by Lot Frontage for orientation.")]
		public RegionSet Roads;

		[NodeEnum]
		[PcgMemberInfo("Use a setback, intersect the inset parcel with Outline, or use Outline alone.")]
		public GrammarFootprintMode Mode;

		[PcgMemberInfo("Local XZ contour. Edit the vertices to add recesses or extensions. Omit the closing point.")]
		public List<Vector2> Outline = new() { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0.5f) };

		[Input]
		[PcgMemberInfo("Scale the outline in local XZ.")]
		public Vector2 Scale = Vector2.one;

		[Input]
		[PcgMemberInfo("Translate the outline in local XZ after scaling.")]
		public Vector2 Offset;

		[Input]
		[PcgMemberInfo("Yaw in degrees when no road is available. Local negative Z faces the front.")]
		public float Rotation;

		[Input]
		[PcgMemberInfo("Minimum distance inside each lot boundary. Standalone outlines ignore this value.")]
		public float Setback;

		[Input]
		[PcgMemberInfo("Height of the standalone contour on the Y axis.")]
		public float PlaneY;

		[PcgMemberInfo("Indices of the final outer edges to mark as fixed gable ends. Separate fixed edges with moving edges.")]
		public List<int> GableEdges = new();

		[Output]
		[PcgMemberInfo("Computed footprints with frontage and gable edge flags.")]
		public RegionSet Regions => default;

		[Output]
		[PcgMemberInfo("Original parcels with no usable area after setback and clipping.")]
		public RegionSet Incomplete => default;
	}
}
