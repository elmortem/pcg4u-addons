using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class FlattenAlongSplineNodeExecutor : TerrainLayerExecutor<FlattenAlongSplineNode>
	{
		protected override PcgTerrainChannel Channel => PcgTerrainChannel.Height;
		protected override float Falloff => GetInputValue(nameof(Data.Falloff), Data.Falloff);
		protected override float HeightOffset => GetInputValue(nameof(Data.HeightOffset), Data.HeightOffset);
		protected override PcgTerrainHeightMode HeightMode => Data.HeightMode;
		protected override float Opacity => GetInputValue(nameof(Data.Opacity), Data.Opacity);

		protected override float[] Profile
		{
			get
			{
				var samples = new float[513];
				for (int i = 0; i < samples.Length; i++)
				{
					samples[i] = Data.Profile.Evaluate(i / 256f - 1f);
				}
				return samples;
			}
		}

		protected override UniTask<List<TerrainBrush>> Brushes(CancellationToken ct)
		{
			return Corridors(GetInputValue(nameof(Data.Width), Data.Width), GetInputValue(nameof(Data.UseWidthChannel), Data.UseWidthChannel), GetInputValue(nameof(Data.Segments), Data.Segments), ct,
				smoothing: GetInputValue(nameof(Data.Smoothing), Data.Smoothing));
		}
	}
}
