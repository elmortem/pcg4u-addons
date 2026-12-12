using System;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class PcgTerrainLayerPayload
	{
		public readonly PcgTerrainOrder Order;
		public readonly RectInt Bounds;
		public readonly PcgTerrainChannel Channel;
		public readonly PcgTerrainHeightMode HeightMode;
		public readonly PcgTerrainSplatMode SplatMode;
		public readonly PcgTerrainHoleMode HoleMode;
		public readonly string LayerGuid;
		public readonly float Opacity;
		public readonly int PayloadHash;
		private readonly float[] _values;
		private readonly float[] _mask;

		private PcgTerrainLayerPayload(PcgTerrainOrder order, RectInt bounds, PcgTerrainChannel channel,
			float[] values, float[] mask, float opacity, PcgTerrainWork work, PcgTerrainHeightMode heightMode = default,
			PcgTerrainSplatMode splatMode = default, PcgTerrainHoleMode holeMode = default, string layerGuid = "")
		{
			int count = PcgTerrainMath.Area(bounds);
			if (mask.Length != count || (channel == PcgTerrainChannel.Height && values.Length != count))
			{
				throw new ArgumentException("Each terrain array must have one sample per cell.");
			}
			if (string.IsNullOrWhiteSpace(order.Id) || order.Id == "base")
			{
				throw new ArgumentException("A procedural layer needs a unique id other than base.");
			}
			if (!(opacity >= 0 && opacity <= 1))
			{
				throw new ArgumentOutOfRangeException(nameof(opacity));
			}
			Order = order;
			Bounds = bounds;
			Channel = channel;
			HeightMode = heightMode;
			SplatMode = splatMode;
			HoleMode = holeMode;
			LayerGuid = layerGuid;
			Opacity = opacity;
			_mask = new float[count];
			_values = new float[values.Length];
			int hash = 17;
			foreach (char c in order.Id)
			{
				Accumulate(c);
			}
			Accumulate(order.Stage);
			Accumulate(order.Priority);
			Accumulate(bounds.x);
			Accumulate(bounds.y);
			Accumulate(bounds.width);
			Accumulate(bounds.height);
			Accumulate((int)channel);
			Accumulate((int)heightMode);
			Accumulate((int)splatMode);
			Accumulate((int)holeMode);
			Accumulate(BitConverter.SingleToInt32Bits(opacity));
			foreach (char c in layerGuid)
			{
				Accumulate(c);
			}
			for (int i = 0; i < count; i++)
			{
				work.Step();
				float a = mask[i];
				if (!(a >= 0 && a <= 1))
				{
					throw new ArgumentException($"Invalid mask at index {i}.");
				}
				_mask[i] = a;
				Accumulate(BitConverter.SingleToInt32Bits(a));
				if (channel == PcgTerrainChannel.Height)
				{
					float value = values[i];
					if (!float.IsFinite(value))
					{
						throw new ArgumentException($"Invalid height at index {i}.");
					}
					_values[i] = value;
					Accumulate(BitConverter.SingleToInt32Bits(value));
				}
			}
			PayloadHash = hash;

			void Accumulate(int part)
			{
				hash = unchecked((hash ^ part) * 16777619);
			}
		}

		public static PcgTerrainLayerPayload Height(PcgTerrainOrder order, RectInt bounds, float[] meters, float[] mask,
			PcgTerrainHeightMode mode = PcgTerrainHeightMode.Alpha, float opacity = 1, PcgTerrainWork work = default)
		{
			if (mode < PcgTerrainHeightMode.Alpha || mode > PcgTerrainHeightMode.Max)
			{
				throw new ArgumentOutOfRangeException(nameof(mode));
			}
			return new PcgTerrainLayerPayload(order, bounds, PcgTerrainChannel.Height, meters, mask, opacity, work, heightMode: mode);
		}

		public static PcgTerrainLayerPayload Splat(PcgTerrainOrder order, RectInt bounds, string layerGuid, float[] mask,
			PcgTerrainSplatMode mode = PcgTerrainSplatMode.Alpha, float opacity = 1, PcgTerrainWork work = default)
		{
			if (string.IsNullOrWhiteSpace(layerGuid))
			{
				throw new ArgumentException("Save the TerrainLayer as an asset and specify its GUID.");
			}
			if (mode < PcgTerrainSplatMode.Alpha || mode > PcgTerrainSplatMode.Max)
			{
				throw new ArgumentOutOfRangeException(nameof(mode));
			}
			return new PcgTerrainLayerPayload(order, bounds, PcgTerrainChannel.Splat, Array.Empty<float>(), mask,
				opacity, work, splatMode: mode, layerGuid: layerGuid);
		}

		public static PcgTerrainLayerPayload Holes(PcgTerrainOrder order, RectInt bounds, float[] mask, PcgTerrainHoleMode mode,
			PcgTerrainWork work = default)
		{
			if (mode != PcgTerrainHoleMode.Cut && mode != PcgTerrainHoleMode.Fill)
			{
				throw new ArgumentOutOfRangeException(nameof(mode));
			}
			return new PcgTerrainLayerPayload(order, bounds, PcgTerrainChannel.Holes, Array.Empty<float>(), mask, 1, work, holeMode: mode);
		}

		internal float Value(int index)
		{
			return _values[index];
		}

		internal float Weight(int index)
		{
			return _mask[index] * Opacity;
		}

		internal bool Same(PcgTerrainLayerPayload other)
		{
			return PayloadHash == other.PayloadHash && Channel == other.Channel && Order.CompareTo(other.Order) == 0
				&& Bounds.Equals(other.Bounds) && Opacity == other.Opacity && LayerGuid == other.LayerGuid
				&& HeightMode == other.HeightMode && SplatMode == other.SplatMode && HoleMode == other.HoleMode
				&& _mask.AsSpan().SequenceEqual(other._mask) && _values.AsSpan().SequenceEqual(other._values);
		}
	}
}
