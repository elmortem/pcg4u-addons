using System;
using PCG.Attributes;
using PCG.GraphModel;
using PCG.Points;
using PCG.Splines;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Turn rough lines into routes that follow the terrain, avoid obstacles and respect a grade limit.",
		DisplayName = "Terrain Route", Category = "Terrain", Tags = new[] { "terrain", "route", "road", "path", "grade" })]
	public sealed class TerrainRouteNode : PcgPreviewNode
	{
		[Input(Connection = PcgConnectionType.Override, Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Connect Tile from an earlier stage to use its surface and world origin in place of Terrain and Offset.")]
		public PcgTerrainTile PreviousTile;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Terrain data to cross.")]
		public TerrainData Terrain;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("World position of the lower terrain corner.")]
		public Vector3 Offset;

		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Rough lines in world space. Each route passes near all knots of its line. The first and last knots keep their height.")]
		public PcgSplineSet Lines;

		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Table with one route per row. Float3 columns start and end give the world positions. Rows follow Lines in the output and keep all columns.")]
		public PcgAttributeSet Links;

		[PcgMemberInfo("Put the first and last knots on the terrain. Routes that share an end then meet at the same height.")]
		public bool SnapEnds;

		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Keep routes out of circles around these points. A circle that contains a knot does not block that line.")]
		public PcgPointCloud Obstacles;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Obstacle radius in meters. Point scale multiplies it.")]
		public float ObstacleRadius = 10;

		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Rivers from Watershed or a spline. Routes cross them at a cost.")]
		public PcgSplineSet Channels;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Channel width in meters when a river has no width channel.")]
		public float ChannelWidth = 12;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Cost multiplier inside a channel. Large values lead to fewer and shorter crossings.")]
		public float CrossingCost = 12;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Search cell size in meters.")]
		public float Step = 12;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum rise divided by horizontal run.")]
		public float MaxGrade = 0.22f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Extra cost of slopes. Zero prefers the shortest route within Max Grade.")]
		public float GradeCost = 3;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Extra length in meters that a full reversal is worth. Raise it for fewer hairpin bends on steep slopes.")]
		public float TurnCost = 120;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Cost multiplier on routes that already exist, from zero to one. Low values merge routes into shared trunks.")]
		public float ReuseCost = 0.55f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Smooth bends within this distance in meters.")]
		public float Smoothing = 30;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Distance between the result knots in meters.")]
		public float Spacing = 24;

		[Output]
		[PcgMemberInfo("Routes in input order with the attributes and width of their lines. Adds Float length and Float grade.")]
		public PcgSplineSet Routes => default;

		[Output]
		[PcgMemberInfo("Attributes of Routes, one row per route. Connect it to Tables on Bake Assets.")]
		public PcgAttributeSet Table => default;

		[Output]
		[PcgMemberInfo("Lines without a way around the obstacles.")]
		public PcgSplineSet Blocked => default;

		[Output]
		[PcgMemberInfo("Every line has a route within Max Grade.")]
		public bool Valid => default;
	}
}
