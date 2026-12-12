using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class SplatBySlopeNodeExecutor : TerrainLayerExecutor<SplatBySlopeNode>
	{
		protected override PcgTerrainChannel Channel => PcgTerrainChannel.Splat;
		protected override Vector2 Degrees => GetInputValue(nameof(Data.Degrees), Data.Degrees);
		protected override float Feather => GetInputValue(nameof(Data.Feather), Data.Feather);
		protected override TerrainLayer Paint => GetInputValue(nameof(Data.Paint), Data.Paint);
		protected override PcgTerrainSplatMode SplatMode => Data.SplatMode;
		protected override float Opacity => GetInputValue(nameof(Data.Opacity), Data.Opacity);
		protected override bool BySlope => true;

		protected override UniTask<List<TerrainBrush>> Brushes(CancellationToken ct)
		{
			return UniTask.FromResult(new List<TerrainBrush>());
		}
	}
}
