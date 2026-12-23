using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class StampAroundPointsNodeExecutor : TerrainLayerExecutor<StampAroundPointsNode>
	{
		protected override PcgTerrainChannel Channel => PcgTerrainChannel.Height;
		protected override PcgTerrainHeightMode HeightMode => Data.HeightMode;
		protected override float Opacity => GetInputValue(nameof(Data.Opacity), Data.Opacity);

		protected override UniTask<List<TerrainBrush>> Brushes(CancellationToken ct)
		{
			return Centers(GetInputValue(nameof(Data.Center), Data.Center), Read().Extent, ct);
		}

		protected override TerrainField Field(TerrainData source, Vector3 origin, IReadOnlyList<TerrainBrush> brushes)
		{
			var field = Read();
			field.Brushes = brushes;
			field.Resolution = source.heightmapResolution;
			field.Profile = new float[513];
			for (int i = 0; i < field.Profile.Length; i++)
			{
				field.Profile[i] = Data.Profile.Evaluate(field.Reach * i / (field.Profile.Length - 1));
			}
			return field;
		}

		private TerrainStampField Read()
		{
			var curve = Data.Profile;
			if (curve == null || curve.length < 2)
			{
				throw new ArgumentException("Add at least two keys to Profile.");
			}
			var field = new TerrainStampField
			{
				Radius = GetInputValue(nameof(Data.Radius), Data.Radius),
				Reach = curve[curve.length - 1].time,
				Height = GetInputValue(nameof(Data.Height), Data.Height),
				ScaleHeight = Data.ScaleHeight,
				Irregularity = GetInputValue(nameof(Data.Irregularity), Data.Irregularity),
				Lobes = GetInputValue(nameof(Data.Lobes), Data.Lobes),
				Seed = GetInputValue(nameof(Data.Seed), Data.Seed),
				Blend = GetInputValue(nameof(Data.Blend), Data.Blend),
				Lift = GetInputValue(nameof(Data.HeightOffset), Data.HeightOffset),
				Add = Data.HeightMode == PcgTerrainHeightMode.Add
			};
			field.Validate();
			return field;
		}
	}
}
