using System;
using System.Collections.Generic;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Start a terrain from nothing, or resample an earlier stage to a new resolution.",
		DisplayName = "Terrain Canvas", Category = "Terrain", Tags = new[] { "terrain", "create", "flat", "resample", "resolution", "world" })]
	public sealed class TerrainCanvasNode : PcgPreviewNode
	{
		[Input(Connection = PcgConnectionType.Override, Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Connect Tile from an earlier stage to copy its surface to the new resolution.")]
		public PcgTerrainTile PreviousTile;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Terrain data to copy to the new resolution. Leave it empty to start with a flat surface.")]
		public TerrainData Terrain;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("World position of the lower terrain corner. Previous Tile replaces it.")]
		public Vector3 Offset = new(-512, -100, -512);

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Size of a flat canvas in metres. Y is the height range above Offset.")]
		public Vector3 Size = new(1024, 400, 1024);

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("World height of a flat canvas in metres.")]
		public float Level;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Height samples per side: 33, 65, 129, 257, 513, 1025, 2049 or 4097.")]
		public int HeightResolution = 1025;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Paint cells per side: a power of two from 16 to 4096.")]
		public int PaintResolution = 512;

		[PcgMemberInfo("Paint channels in their final order. The first one covers a flat canvas. A copied stage keeps its own channels and gets the missing ones.")]
		public List<TerrainLayer> Layers = new();

		[Output]
		[PcgMemberInfo("Temporary terrain.")]
		public TerrainData Surface => default;

		[Output]
		[PcgMemberInfo("World position of the lower terrain corner.")]
		public Vector3 Origin => default;

		[Output]
		[PcgMemberInfo("Connect this to Previous Tile on terrain layers and on Terrain Stack Source.")]
		public PcgTerrainTile Tile => default;
	}
}
