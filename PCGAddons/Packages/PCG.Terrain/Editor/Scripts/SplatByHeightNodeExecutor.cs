using System.Collections.Generic;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class SplatByHeightNodeExecutor : TerrainFieldExecutor<SplatByHeightNode>
	{
		protected override PcgTerrainChannel Channel => PcgTerrainChannel.Splat;
		protected override TerrainLayer Paint => GetInputValue(nameof(Data.Paint), Data.Paint);
		protected override PcgTerrainSplatMode SplatMode => Data.SplatMode;
		protected override float Opacity => GetInputValue(nameof(Data.Opacity), Data.Opacity);

		protected override TerrainField Field(TerrainData source, Vector3 origin, IReadOnlyList<TerrainBrush> brushes)
		{
			return Configure(new SplatByHeightField
			{
				HeightShift = GetInputValue(nameof(Data.HeightShift), Data.HeightShift),
				Coverage = GetInputValue(nameof(Data.Coverage), Data.Coverage),
				PatchFeather = GetInputValue(nameof(Data.PatchFeather), Data.PatchFeather)
			}, source, origin);
		}
	}
}
