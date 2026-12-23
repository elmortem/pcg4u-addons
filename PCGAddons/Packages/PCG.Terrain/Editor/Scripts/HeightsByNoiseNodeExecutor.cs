using System.Collections.Generic;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class HeightsByNoiseNodeExecutor : TerrainFieldExecutor<HeightsByNoiseNode>
	{
		protected override PcgTerrainChannel Channel => PcgTerrainChannel.Height;
		protected override PcgTerrainHeightMode HeightMode => Data.HeightMode;
		protected override float Opacity => GetInputValue(nameof(Data.Opacity), Data.Opacity);

		protected override TerrainField Field(TerrainData source, Vector3 origin, IReadOnlyList<TerrainBrush> brushes)
		{
			return Configure(new HeightsByNoiseField
			{
				Amplitude = GetInputValue(nameof(Data.Amplitude), Data.Amplitude),
				Middle = GetInputValue(nameof(Data.Middle), Data.Middle),
				Terrace = GetInputValue(nameof(Data.TerraceHeight), Data.TerraceHeight),
				Sharpness = GetInputValue(nameof(Data.TerraceSharpness), Data.TerraceSharpness),
				Lift = GetInputValue(nameof(Data.HeightOffset), Data.HeightOffset),
				Add = Data.HeightMode == PcgTerrainHeightMode.Add
			}, source, origin);
		}
	}
}
