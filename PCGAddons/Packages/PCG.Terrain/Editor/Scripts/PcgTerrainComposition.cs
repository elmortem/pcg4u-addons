using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class PcgTerrainComposition
	{
		private readonly PcgTerrainLayerPayload[] _layers;
		public static readonly PcgTerrainComposition Empty = new(Array.Empty<PcgTerrainLayerPayload>());
		public int Count => _layers.Length;
		public PcgTerrainLayerPayload this[int index] => _layers[index];

		private PcgTerrainComposition(PcgTerrainLayerPayload[] layers)
		{
			_layers = layers;
		}

		public PcgTerrainComposition WriteLayer(PcgTerrainLayerPayload next)
		{
			int index = Find(next.Order.Id);
			if (index >= 0 && _layers[index].Same(next))
			{
				return this;
			}
			var copy = new PcgTerrainLayerPayload[_layers.Length + (index < 0 ? 1 : 0)];
			Array.Copy(_layers, copy, _layers.Length);
			copy[index < 0 ? _layers.Length : index] = next;
			Array.Sort(copy, (a, b) => a.Order.CompareTo(b.Order));
			return new PcgTerrainComposition(copy);
		}

		public PcgTerrainComposition RemoveLayer(string id)
		{
			int index = Find(id);
			if (index < 0)
			{
				return this;
			}
			var copy = new PcgTerrainLayerPayload[_layers.Length - 1];
			Array.Copy(_layers, 0, copy, 0, index);
			Array.Copy(_layers, index + 1, copy, index, copy.Length - index);
			return new PcgTerrainComposition(copy);
		}

		public int GetVersionBelow(int baseVersion, PcgTerrainOrder? below = null)
		{
			int hash = baseVersion;
			foreach (var layer in _layers)
			{
				if (below.HasValue && layer.Order.CompareTo(below.Value) >= 0)
				{
					break;
				}
				hash = unchecked((hash ^ layer.PayloadHash) * 16777619);
			}
			return hash;
		}

		public float[] ReadComposite(RectInt window, float[] baseMeters, PcgTerrainOrder? below = null, PcgTerrainWork work = default)
		{
			int area = PcgTerrainMath.Area(window);
			if (baseMeters.Length != area)
			{
				throw new ArgumentException("The base height data does not fit the requested window.");
			}
			var result = (float[])baseMeters.Clone();
			foreach (var layer in Visible(PcgTerrainChannel.Height, below))
			{
				var clip = PcgTerrainMath.Intersect(window, layer.Bounds);
				for (int z = clip.y; z < clip.yMax; z++)
				{
					int src = Start(clip.x, z, layer.Bounds);
					int dst = Start(clip.x, z, window);
					for (int x = 0; x < clip.width; x++, src++, dst++)
					{
						work.Step();
						result[dst] = PcgTerrainMath.Blend(result[dst], layer.Value(src), layer.Weight(src), layer.HeightMode);
					}
				}
			}
			return result;
		}

		public float[] ReadCompositeSplat(RectInt window, IReadOnlyList<string> guids, float[] baseWeights,
			PcgTerrainOrder? below = null, PcgTerrainWork work = default)
		{
			int area = PcgTerrainMath.Area(window);
			int stride = guids.Count;
			if (baseWeights.Length != checked(area * stride))
			{
				throw new ArgumentException("The base weights do not fit the requested window and channel count.");
			}
			var indices = new Dictionary<string, int>(StringComparer.Ordinal);
			for (int i = 0; i < stride; i++)
			{
				if (string.IsNullOrWhiteSpace(guids[i]) || !indices.TryAdd(guids[i], i))
				{
					throw new ArgumentException("Specify a unique GUID for each paint channel.");
				}
			}
			var result = (float[])baseWeights.Clone();
			var changed = new bool[area];
			foreach (var layer in Visible(PcgTerrainChannel.Splat, below))
			{
				var clip = PcgTerrainMath.Intersect(window, layer.Bounds);
				if (clip.width == 0)
				{
					continue;
				}
				if (!indices.TryGetValue(layer.LayerGuid, out int channel))
				{
					throw new ArgumentException($"Missing paint channel {layer.LayerGuid}.");
				}
				for (int z = clip.y; z < clip.yMax; z++)
				{
					int src = Start(clip.x, z, layer.Bounds);
					int cell = Start(clip.x, z, window);
					for (int x = 0; x < clip.width; x++, src++, cell++)
					{
						work.Step();
						float amount = layer.Weight(src);
						if (amount == 0)
						{
							continue;
						}
						changed[cell] = true;
						int dst = cell * stride;
						int target = dst + channel;
						switch (layer.SplatMode)
						{
							case PcgTerrainSplatMode.Alpha:
								for (int c = 0; c < stride; c++)
								{
									result[dst + c] *= 1 - amount;
								}
								result[target] += amount;
								break;
							case PcgTerrainSplatMode.Add:
								result[target] += amount;
								break;
							case PcgTerrainSplatMode.Max:
								result[target] = Math.Max(result[target], amount);
								break;
						}
					}
				}
			}
			for (int cell = 0; cell < area; cell++)
			{
				work.Step();
				if (!changed[cell])
				{
					continue;
				}
				int start = cell * stride;
				float sum = 0;
				for (int c = 0; c < stride; c++)
				{
					sum += result[start + c];
				}
				for (int c = 0; c < stride; c++)
				{
					int index = start + c;
					result[index] = sum > 0 ? result[index] / sum : baseWeights[index];
				}
			}
			return result;
		}

		public byte[] ReadCompositeHoles(RectInt window, byte[] baseSurface, PcgTerrainOrder? below = null, PcgTerrainWork work = default)
		{
			if (baseSurface.Length != PcgTerrainMath.Area(window))
			{
				throw new ArgumentException("The base surface does not fit the requested window.");
			}
			var result = (byte[])baseSurface.Clone();
			foreach (var layer in Visible(PcgTerrainChannel.Holes, below))
			{
				var clip = PcgTerrainMath.Intersect(window, layer.Bounds);
				byte surface = layer.HoleMode == PcgTerrainHoleMode.Fill ? (byte)1 : (byte)0;
				for (int z = clip.y; z < clip.yMax; z++)
				{
					int src = Start(clip.x, z, layer.Bounds);
					int dst = Start(clip.x, z, window);
					for (int x = 0; x < clip.width; x++, src++, dst++)
					{
						work.Step();
						if (layer.Weight(src) >= 0.5f)
						{
							result[dst] = surface;
						}
					}
				}
			}
			return result;
		}

		private int Find(string id)
		{
			for (int i = 0; i < _layers.Length; i++)
			{
				if (_layers[i].Order.Id == id)
				{
					return i;
				}
			}
			return -1;
		}

		private IEnumerable<PcgTerrainLayerPayload> Visible(PcgTerrainChannel channel, PcgTerrainOrder? below)
		{
			foreach (var layer in _layers)
			{
				if (below.HasValue && layer.Order.CompareTo(below.Value) >= 0)
				{
					yield break;
				}
				if (layer.Channel == channel)
				{
					yield return layer;
				}
			}
		}

		private static int Start(int x, int z, RectInt bounds)
		{
			return (z - bounds.y) * bounds.width + x - bounds.x;
		}
	}
}
