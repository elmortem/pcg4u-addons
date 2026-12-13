using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Unity.Collections;
using Unity.Jobs;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using UnityTerrain = UnityEngine.Terrain;
using static PCG.Terrain.Spike.TerrainSpikeReport;

namespace PCG.Terrain.Spike
{
	public static class SpikeTimings
	{
		private const int Side = 512;
		private const int Area = Side * Side;
		private static readonly RectInt PatchRect = new(0, 0, Side, Side);

		public static string Run()
		{
			var report = new TerrainSpikeReport();
			report.Section("5. Median timings");
			report.Line("One warm-up, five measurements. GPU timings include a 1×1 readback fence, except for the full readback.\n");
			var rows = new List<string[]>();
			Composition(rows);
			foreach (int size in new[] { 1025, 2049, 4097 })
			{
				Tile(rows, size);
			}
			Storage(rows);
			report.Table(new[] { "Resolution", "Operation", "Median ms", "Live bytes (GC)" }, rows);
			return report.ToString();
		}

		private static void Composition(List<string[]> rows)
		{
			using var layers = new NativeArray<float>(8 * Area, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
			using var output = new NativeArray<ushort>(Area, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
			var textures = new Texture2DArray(Side, Side, 8, TextureFormat.RFloat, false, true);
			var result = new RenderTexture(Side, Side, 0, RenderTextureFormat.R16, RenderTextureReadWrite.Linear) { enableRandomWrite = true };
			try
			{
				const float alpha = 0.35f;
				var random = new System.Random(1);
				var job = new SpikeComposeJob { Layers = layers, Result = output, Alpha = alpha };
				for (int i = 0; i < layers.Length; i++)
				{
					job.Layers[i] = (float)random.NextDouble();
				}
				for (int i = 0; i < 8; i++)
				{
					textures.SetPixelData(layers, 0, i, i * Area);
				}
				textures.Apply(false);
				if (!result.Create())
				{
					throw new InvalidOperationException("R16 compute output is not supported.");
				}
				var shader = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Spike/TerrainStackSpike/Editor/SpikeCompose.compute");
				int kernel = shader.FindKernel("Compose");
				shader.SetTexture(kernel, "Layers", textures);
				shader.SetTexture(kernel, "Result", result);
				shader.SetFloat("Alpha", alpha);
				rows.Add(new[] { "512", "1 GPU compose x8", Median(() => shader.Dispatch(kernel, 64, 64, 1), () => result), "" });
				rows.Add(new[] { "512", "2 Burst compose x8", Median(() => job.Schedule(Area, 256).Complete()), "" });
				var readback = AsyncGPUReadback.Request(result);
				Complete(readback);
				var gpu = readback.GetData<ushort>();
				for (int i = 0; i < Area; i++)
				{
					if (Math.Abs(output[i] - gpu[i]) > 1)
					{
						throw new InvalidOperationException($"Composition mismatch at {i}. CPU {output[i]}, GPU {gpu[i]}.");
					}
				}
			}
			finally
			{
				Object.DestroyImmediate(result);
				Object.DestroyImmediate(textures);
			}
		}

		private static void Tile(List<string[]> rows, int size)
		{
			using var stand = new TerrainSpikeStand();
			var terrain = stand.CreateWithAlphamaps(size, size - 1, 4, true);
			var data = terrain.terrainData;
			Func<Texture> target = () => data.heightmapTexture;
			var height = RenderTexture.GetTemporary(size, size, 0, UnityTerrain.heightmapRenderTextureFormat, RenderTextureReadWrite.Linear);
			var alpha = RenderTexture.GetTemporary(Side, Side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
			var previous = RenderTexture.active;
			try
			{
				RenderTexture.active = height;
				GL.Clear(false, true, new Color(0.125f, 0, 0, 1));
				Row("3 Copy height 512 None", () => Copy(PatchRect, TerrainHeightmapSyncControl.None), target, after: data.SyncHeightmap);
				Row("3 Copy height 512 HeightAndLod", () => Copy(PatchRect, TerrainHeightmapSyncControl.HeightAndLod), target);
				Row("4 Sync after 512", data.SyncHeightmap, target, () => Copy(PatchRect, TerrainHeightmapSyncControl.None));
				Row("4 Sync after full", data.SyncHeightmap, target, () => Copy(new RectInt(0, 0, size, size), TerrainHeightmapSyncControl.None));
				var full = TerrainStrokeEmulator.Patch(size, 0.25f);
				var patch = TerrainStrokeEmulator.Patch(Side, 0.5f);
				Row("5 SetHeights full", () => data.SetHeights(0, 0, full));
				Row("5 SetHeights 512", () => data.SetHeights(0, 0, patch));
				Row("5 DelayLOD 512 + Sync", () =>
				{
					data.SetHeightsDelayLOD(0, 0, patch);
					data.SyncHeightmap();
				});
				Row("6 AsyncGPUReadback full", () => Complete(AsyncGPUReadback.Request(target())));
				string time = Median(() => data.GetHeights(0, 0, size, size));
				long start = GC.GetTotalMemory(true);
				var read = data.GetHeights(0, 0, size, size);
				long bytes = GC.GetTotalMemory(true) - start;
				GC.KeepAlive(read);
				rows.Add(new[] { size.ToString(), "7 GetHeights full", time, bytes.ToString() });
				int side = data.alphamapResolution;
				var splats = data.GetAlphamaps(0, 0, side, side);
				Row($"8 SetAlphamaps {side} x4", () => data.SetAlphamaps(0, 0, splats));
				RenderTexture.active = alpha;
				GL.Clear(false, true, Color.red);
				Row("8 Copy alphamap 512", () =>
				{
					RenderTexture.active = alpha;
					data.CopyActiveRenderTextureToTexture(TerrainData.AlphamapTextureName, 0, PatchRect, Vector2Int.zero, true);
				}, () => data.GetAlphamapTexture(0), after: () => data.SyncTexture(TerrainData.AlphamapTextureName));
				RenderTexture.active = previous;
				Row("10 RegisterCompleteObjectUndo", () => Undo.RegisterCompleteObjectUndo(data, "Spike timing"),
					before: Undo.IncrementCurrentGroup, after: () => Undo.ClearUndo(data));
				if (size == 1025)
				{
					stand.PrepareVegetation(data, 1024);
					var detail = new int[1024, 1024];
					for (int y = 0; y < 1024; y++)
					{
						for (int x = 0; x < 1024; x++)
						{
							detail[y, x] = (x + y) % 4;
						}
					}
					var trees = TerrainSpikeStand.Trees(50000);
					Row("9 SetDetailLayer 1024", () => data.SetDetailLayer(0, 0, 0, detail));
					Row("9 SetTreeInstances 50000", () => data.SetTreeInstances(trees, true));
				}
			}
			finally
			{
				RenderTexture.active = previous;
				RenderTexture.ReleaseTemporary(height);
				RenderTexture.ReleaseTemporary(alpha);
			}

			void Copy(RectInt rect, TerrainHeightmapSyncControl sync)
			{
				RenderTexture.active = height;
				data.CopyActiveRenderTextureToHeightmap(rect, Vector2Int.zero, sync);
			}

			void Row(string title, Action action, Func<Texture> fence = null, Action before = null, Action after = null)
			{
				rows.Add(new[] { size.ToString(), title, Median(action, fence, before, after), "" });
			}
		}

		private static void Storage(List<string[]> rows)
		{
			using var stand = new TerrainSpikeStand();
			var asset = stand.Own(ScriptableObject.CreateInstance<TerrainSpikeChunk>());
			var path = stand.NewAssetPath();
			AssetDatabase.CreateAsset(asset, path);
			var chunks = new TerrainSpikeChunk[256];
			for (int i = 0; i < chunks.Length; i++)
			{
				var chunk = stand.Own(ScriptableObject.CreateInstance<TerrainSpikeChunk>());
				chunk.name = $"Chunk {i}";
				chunk.Heights = new float[256 * 256];
				AssetDatabase.AddObjectToAsset(chunk, asset);
				chunks[i] = chunk;
			}
			var time = Median(() => AssetDatabase.SaveAssetIfDirty(asset), before: () =>
			{
				asset.Version++;
				EditorUtility.SetDirty(asset);
				foreach (var chunk in chunks)
				{
					chunk.Version++;
					EditorUtility.SetDirty(chunk);
				}
			});
			rows.Add(new[] { "4096", $"Binary save 256 chunks, {new FileInfo(path).Length} bytes on disk", time, "" });
		}

		private static string Median(Action action, Func<Texture> fence = null, Action before = null, Action after = null)
		{
			var times = new double[5];
			var timer = new Stopwatch();
			for (int i = -1; i < times.Length; i++)
			{
				before?.Invoke();
				timer.Restart();
				action();
				if (fence != null)
				{
					GL.Flush();
					Complete(AsyncGPUReadback.Request(fence(), 0, 0, 1, 0, 1, 0, 1));
				}
				timer.Stop();
				after?.Invoke();
				if (i >= 0)
				{
					times[i] = timer.Elapsed.TotalMilliseconds;
				}
			}
			Array.Sort(times);
			return F(times[2]);
		}

		private static void Complete(AsyncGPUReadbackRequest request)
		{
			request.WaitForCompletion();
			if (request.hasError)
			{
				throw new InvalidOperationException("GPU readback failed.");
			}
		}
	}
}
