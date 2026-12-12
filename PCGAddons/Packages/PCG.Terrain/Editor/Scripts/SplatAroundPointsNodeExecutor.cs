using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class SplatAroundPointsNodeExecutor : TerrainLayerExecutor<SplatAroundPointsNode>
	{
		protected override PcgTerrainChannel Channel => PcgTerrainChannel.Splat;
		protected override float Falloff => GetInputValue(nameof(Data.Falloff), Data.Falloff);
		protected override TerrainLayer Paint => GetInputValue(nameof(Data.Paint), Data.Paint);
		protected override PcgTerrainSplatMode SplatMode => Data.SplatMode;
		protected override float Opacity => GetInputValue(nameof(Data.Opacity), Data.Opacity);

		protected override UniTask<List<TerrainBrush>> Brushes(CancellationToken ct)
		{
			return Centers(GetInputValue(nameof(Data.Center), Data.Center), GetInputValue(nameof(Data.Radius), Data.Radius), ct);
		}
	}
}
