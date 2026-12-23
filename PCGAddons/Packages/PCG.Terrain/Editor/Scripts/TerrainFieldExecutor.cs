using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Noises;
using UnityEngine;

namespace PCG.Terrain
{
	public abstract class TerrainFieldExecutor<T> : TerrainLayerExecutor<T> where T : TerrainFieldNode
	{
		protected override bool Whole => !GetInputPort(nameof(Data.Points)).IsConnected;
		protected override float Falloff => GetInputValue(nameof(Data.Falloff), Data.Falloff);

		protected override UniTask<List<TerrainBrush>> Brushes(CancellationToken ct)
		{
			if (Whole)
			{
				return UniTask.FromResult(new List<TerrainBrush>());
			}
			return Centers(default, GetInputValue(nameof(Data.Radius), Data.Radius), ct);
		}

		protected TField Configure<TField>(TField field, TerrainData source, Vector3 origin) where TField : TerrainNoiseField
		{
			field.Ground = new TerrainHeights(source, origin);
			field.Whole = Whole;
			field.Noise = GetInputPort(nameof(Data.Noise)).IsConnected ? GetInputValue<NoiseData>(nameof(Data.Noise), null) : null;
			field.Wavelength = GetInputValue(nameof(Data.Wavelength), Data.Wavelength);
			field.WarpDistance = GetInputValue(nameof(Data.WarpDistance), Data.WarpDistance);
			field.WarpLength = GetInputValue(nameof(Data.WarpLength), Data.WarpLength);
			field.Heights = GetInputValue(nameof(Data.Heights), Data.Heights);
			field.HeightFeather = GetInputValue(nameof(Data.HeightFeather), Data.HeightFeather);
			field.Degrees = GetInputValue(nameof(Data.Degrees), Data.Degrees);
			field.SlopeFeather = GetInputValue(nameof(Data.SlopeFeather), Data.SlopeFeather);
			field.Validate();
			return field;
		}
	}
}
