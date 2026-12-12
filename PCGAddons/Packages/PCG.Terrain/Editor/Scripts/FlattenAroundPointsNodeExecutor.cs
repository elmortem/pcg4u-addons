using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class FlattenAroundPointsNodeExecutor : TerrainLayerExecutor<FlattenAroundPointsNode>
	{
		protected override PcgTerrainChannel Channel => PcgTerrainChannel.Height;
		protected override float Falloff => GetInputValue(nameof(Data.Falloff), Data.Falloff);
		protected override float HeightOffset => GetInputValue(nameof(Data.HeightOffset), Data.HeightOffset);
		protected override PcgTerrainHeightMode HeightMode => Data.HeightMode;
		protected override float Opacity => GetInputValue(nameof(Data.Opacity), Data.Opacity);

		protected override UniTask<List<TerrainBrush>> Brushes(CancellationToken ct)
		{
			return Centers(GetInputValue(nameof(Data.Center), Data.Center), GetInputValue(nameof(Data.Radius), Data.Radius), ct);
		}
	}
}
