using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Points;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Populate a terrain from elevation, slope, aspect, water and layer masks. Set model IDs and share the result across placement nodes.",
		DisplayName = "Biome Scatter", Category = "Terrain", Tags = new[] { "terrain", "biome", "ecology", "scatter", "vegetation" })]
	public sealed class BiomeScatterNode : PcgPreviewNode
	{
		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Terrain data or the Surface output of Terrain Stack Source.")]
		public TerrainData Surface;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("World position of the lower terrain corner.")]
		public Vector3 Offset;

		[Input(Connection = PcgConnectionType.Override, Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Optional points to project. Density controls acceptance. Leave empty to sample the terrain grid.")]
		public PcgPointCloud Candidates;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Change the seed to vary locations, groups, scale and yaw.")]
		public int Seed = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Minimum horizontal separation in metres. Generate one candidate per square of this side length.")]
		public float Spacing = 2;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("World Y of the water. Use the Height range of a rule to exclude submerged sites.")]
		public float WaterLevel;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Height above the water at which the vertical moisture factor reaches zero, in metres.")]
		public float MoistureHeight = 6;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Horizontal range of moisture from flooded terrain samples, in metres. Set zero for height only.")]
		public float MoistureDistance = 18;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Compass bearing of the light in degrees clockwise from world +Z. Flat ground has zero exposure.")]
		public float SunAzimuth = 180;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Mean distance between group centres, in metres.")]
		public float PatchSize = 14;

		[Range(0, 1)]
		[PcgMemberInfo("Global strength of the grouping settings in Rules.")]
		public float PatchStrength = 1;

		[PcgMemberInfo("Select one matching rule per point. Weights below a combined value of one leave gaps.")]
		public List<BiomeRule> Rules = new() { new BiomeRule { Weight = 1, Scale = Vector2.one } };

		[Output]
		[PcgMemberInfo("Projected points with model, group, yaw, slope, moisture, exposure and waterHeight attributes.")]
		public PcgPointCloud Points => default;
	}
}
