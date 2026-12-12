using System;
using System.Linq;
using System.Threading;
using PCG.Exec;
using PCG.Utilities;
using UnityEditor;
using UnityEngine;

namespace PCG.Terrain
{
	internal static class PcgTerrainMaps
	{
		public static void Capture(PcgTerrainHeightStackAsset stack)
		{
			var output = stack.Output;
			stack.AlphaResolution = output.alphamapResolution;
			stack.PaintLayers = output.terrainLayers;
			stack.PaintChunks = CaptureChunks(output, PcgTerrainChannel.Splat);
			stack.HoleChunks = CaptureChunks(output, PcgTerrainChannel.Holes);
			stack.Stamp.PaintRevisions = new int[stack.PaintChunks.Length];
			stack.Stamp.HoleRevisions = new int[stack.HoleChunks.Length];
		}

		private static PcgTerrainMapChunk[] CaptureChunks(TerrainData output, PcgTerrainChannel channel)
		{
			int resolution = Resolution(output, channel);
			int columns = PcgTerrainMapChunk.Columns(resolution);
			var chunks = new PcgTerrainMapChunk[columns * columns];
			for (int i = 0; i < chunks.Length; i++)
			{
				var chunk = PcgTerrainHeightOutput.Attach<PcgTerrainMapChunk>(output, $"PCG {channel} {i}");
				chunk.Index = i;
				chunk.Channel = channel;
				chunk.Samples = Read(output, chunk, default);
				chunks[i] = chunk;
			}
			return chunks;
		}

		public static void Validate(PcgTerrainHeightStackAsset stack)
		{
			if (stack.AlphaResolution != stack.Output.alphamapResolution || stack.PaintLayers == null
				|| stack.PaintLayers.Any(layer => layer == null || !AssetDatabase.IsMainAsset(layer))
				|| stack.PaintLayers.Distinct().Count() != stack.PaintLayers.Length)
			{
				throw new ArgumentException("Create a new PCG output with the correct paint grid and unique saved layers.");
			}
			CheckChunks(stack, stack.PaintChunks, stack.Stamp.PaintRevisions, PcgTerrainChannel.Splat);
			CheckChunks(stack, stack.HoleChunks, stack.Stamp.HoleRevisions, PcgTerrainChannel.Holes);
		}

		private static void CheckChunks(PcgTerrainHeightStackAsset stack, PcgTerrainMapChunk[] chunks, int[] revisions,
			PcgTerrainChannel channel)
		{
			int resolution = Resolution(stack.Output, channel);
			int columns = PcgTerrainMapChunk.Columns(resolution);
			int stride = channel == PcgTerrainChannel.Splat ? stack.PaintLayers.Length : 1;
			if (chunks == null || chunks.Length != columns * columns || revisions == null || revisions.Length != chunks.Length)
			{
				throw new ArgumentException("Create a new PCG output for paint and holes.");
			}
			string path = AssetDatabase.GetAssetPath(stack);
			for (int i = 0; i < chunks.Length; i++)
			{
				var chunk = chunks[i];
				if (chunk == null || chunk.Channel != channel || chunk.Index != i || AssetDatabase.GetAssetPath(chunk) != path
					|| chunk.Samples == null || chunk.Samples.Length != checked(PcgTerrainMath.Area(chunk.Bounds(resolution)) * stride))
				{
					throw new ArgumentException($"Invalid PCG {channel} chunk {i}.");
				}
			}
		}

		public static int Resolution(TerrainData data, PcgTerrainChannel channel)
		{
			return channel == PcgTerrainChannel.Holes ? data.holesResolution : data.alphamapResolution;
		}

		public static byte[] Read(TerrainData data, PcgTerrainMapChunk chunk, CancellationToken ct)
		{
			var area = chunk.Bounds(Resolution(data, chunk.Channel));
			if (chunk.Channel == PcgTerrainChannel.Holes)
			{
				var surface = data.GetHoles(area.x, area.y, area.width, area.height);
				var samples = new byte[surface.Length];
				Buffer.BlockCopy(surface, 0, samples, 0, samples.Length);
				return samples;
			}

			int stride = data.alphamapLayers;
			if (stride == 0)
			{
				return Array.Empty<byte>();
			}
			var alpha = data.GetAlphamaps(area.x, area.y, area.width, area.height);
			var result = new byte[alpha.Length];
			int index = 0;
			for (int z = 0; z < area.height; z++)
			{
				ct.ThrowIfCancellationRequested();
				for (int x = 0; x < area.width; x++)
				{
					for (int c = 0; c < stride; c++)
					{
						result[index++] = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha[z, x, c]) * 255f);
					}
				}
			}
			return result;
		}

		public static void Write(PcgTerrainHeightStackAsset stack, CancellationToken ct, bool force = false)
		{
			var stamp = stack.Stamp;
			var data = stack.Output;
			bool palette = !data.terrainLayers.SequenceEqual(stack.PaintLayers);
			stamp.MapRevision = -1;
			if (palette)
			{
				data.terrainLayers = stack.PaintLayers;
			}
			WriteChunks(data, stack.PaintChunks, stamp.PaintRevisions, palette || force, ct);
			WriteChunks(data, stack.HoleChunks, stamp.HoleRevisions, force, ct);
			stamp.MapRevision = stack.MapRevision;
			EditorUtility.SetDirty(data);
			EditorUtility.SetDirty(stamp);
			GeometryCache.InvalidateTerrain(data);
			PcgExternalInvalidation.MarkDirty(data);
		}

		private static void WriteChunks(TerrainData data, PcgTerrainMapChunk[] chunks, int[] revisions, bool force, CancellationToken ct)
		{
			foreach (var chunk in chunks)
			{
				ct.ThrowIfCancellationRequested();
				if (!force && revisions[chunk.Index] == chunk.Revision)
				{
					continue;
				}
				var area = chunk.Bounds(Resolution(data, chunk.Channel));
				if (chunk.Channel == PcgTerrainChannel.Holes)
				{
					var surface = new bool[area.height, area.width];
					Buffer.BlockCopy(chunk.Samples, 0, surface, 0, surface.Length);
					data.SetHoles(area.x, area.y, surface);
				}
				else if (data.alphamapLayers > 0)
				{
					int stride = data.alphamapLayers;
					var alpha = new float[area.height, area.width, stride];
					int index = 0;
					for (int z = 0; z < area.height; z++)
					{
						for (int x = 0; x < area.width; x++)
						{
							for (int c = 0; c < stride; c++)
							{
								alpha[z, x, c] = chunk.Samples[index++] / 255f;
							}
						}
					}
					data.SetAlphamaps(area.x, area.y, alpha);
				}
				revisions[chunk.Index] = chunk.Revision;
			}
		}
	}
}
