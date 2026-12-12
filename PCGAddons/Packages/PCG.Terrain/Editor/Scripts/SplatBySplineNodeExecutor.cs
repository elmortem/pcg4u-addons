using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class SplatBySplineNodeExecutor : TerrainLayerExecutor<SplatBySplineNode>
	{
		protected override PcgTerrainChannel Channel => PcgTerrainChannel.Splat;
		protected override float Falloff => GetInputValue(nameof(Data.Falloff), Data.Falloff);
		protected override TerrainLayer Paint => GetInputValue(nameof(Data.Paint), Data.Paint);
		protected override PcgTerrainSplatMode SplatMode => Data.SplatMode;
		protected override float Opacity => GetInputValue(nameof(Data.Opacity), Data.Opacity);

		protected override UniTask<List<TerrainBrush>> Brushes(CancellationToken ct)
		{
			return Corridors(GetInputValue(nameof(Data.Width), Data.Width), GetInputValue(nameof(Data.UseWidthChannel), Data.UseWidthChannel), GetInputValue(nameof(Data.Segments), Data.Segments), ct);
		}
	}
}
