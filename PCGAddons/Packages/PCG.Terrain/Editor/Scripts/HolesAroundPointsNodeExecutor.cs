using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class HolesAroundPointsNodeExecutor : TerrainLayerExecutor<HolesAroundPointsNode>
	{
		protected override PcgTerrainChannel Channel => PcgTerrainChannel.Holes;
		protected override PcgTerrainHoleMode HoleMode => Data.HoleMode;

		protected override UniTask<List<TerrainBrush>> Brushes(CancellationToken ct)
		{
			return Centers(GetInputValue(nameof(Data.Center), Data.Center), GetInputValue(nameof(Data.Radius), Data.Radius), ct);
		}
	}
}
