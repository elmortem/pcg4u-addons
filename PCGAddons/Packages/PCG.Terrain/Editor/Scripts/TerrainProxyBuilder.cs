using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Terrain
{
	internal static class TerrainProxyBuilder
	{
		private const int Rows = 128;

		public static async UniTask Compose(PcgNodeExecutor executor, TerrainData source, TerrainData result, Vector3 offset,
			PcgTerrainComposition stack, List<string> guids, CancellationToken ct)
		{
			using var scope = OperationScope.Start(executor);
			var work = new PcgTerrainWork(ct, () => PcgComputeSystem.ReportProgress(executor));
			int height = source.heightmapResolution;
			float size = source.size.y;
			for (int z = 0; z < height; z += Rows)
			{
				ct.ThrowIfCancellationRequested();
				var window = new RectInt(0, z, height, Math.Min(height - z, Rows));
				var samples = source.GetHeights(0, z, window.width, window.height);
				await PcgWorkerScheduler.RunWithProgressAsync(executor, () =>
				{
					var meters = new float[samples.Length];
					Buffer.BlockCopy(samples, 0, meters, 0, meters.Length * sizeof(float));
					for (int i = 0; i < meters.Length; i++)
					{
						work.Step();
						meters[i] = offset.y + meters[i] * size;
					}
					var composite = stack.ReadComposite(window, meters, work: work);
					for (int i = 0; i < composite.Length; i++)
					{
						work.Step();
						composite[i] = Mathf.Clamp01((composite[i] - offset.y) / size);
					}
					Buffer.BlockCopy(composite, 0, samples, 0, composite.Length * sizeof(float));
				}, ct);
				result.SetHeightsDelayLOD(0, z, samples);
				await scope.Step(ct: ct);
			}
			result.SyncHeightmap();
			int holes = source.holesResolution;
			for (int z = 0; z < holes; z += Rows)
			{
				ct.ThrowIfCancellationRequested();
				var window = new RectInt(0, z, holes, Math.Min(holes - z, Rows));
				var samples = source.GetHoles(0, z, window.width, window.height);
				await PcgWorkerScheduler.RunWithProgressAsync(executor, () =>
				{
					var surface = new byte[samples.Length];
					Buffer.BlockCopy(samples, 0, surface, 0, surface.Length);
					var composite = stack.ReadCompositeHoles(window, surface, work: work);
					Buffer.BlockCopy(composite, 0, samples, 0, composite.Length);
				}, ct);
				result.SetHoles(0, z, samples);
				await scope.Step(ct: ct);
			}
			if (guids.Count == 0)
			{
				return;
			}
			int alpha = source.alphamapResolution;
			int channels = source.alphamapLayers;
			int rows = Math.Max(1, Math.Min(Rows, 2097152 / (alpha * guids.Count)));
			for (int z = 0; z < alpha; z += rows)
			{
				ct.ThrowIfCancellationRequested();
				var window = new RectInt(0, z, alpha, Math.Min(alpha - z, rows));
				var samples = channels == 0 ? null : source.GetAlphamaps(0, z, window.width, window.height);
				var weights = await PcgWorkerScheduler.RunWithProgressAsync(executor, () =>
				{
					int count = window.width * window.height;
					var input = new float[count * guids.Count];
					if (channels == guids.Count)
					{
						Buffer.BlockCopy(samples, 0, input, 0, input.Length * sizeof(float));
					}
					else
					{
						for (int i = 0; i < count; i++)
						{
							work.Step();
							if (channels == 0)
							{
								input[i * guids.Count] = 1;
							}
							else
							{
								Buffer.BlockCopy(samples, i * channels * sizeof(float), input, i * guids.Count * sizeof(float), channels * sizeof(float));
							}
						}
					}
					var composite = stack.ReadCompositeSplat(window, guids, input, work: work);
					var output = new float[window.height, window.width, guids.Count];
					Buffer.BlockCopy(composite, 0, output, 0, composite.Length * sizeof(float));
					return output;
				}, ct);
				result.SetAlphamaps(0, z, weights);
				await scope.Step(ct: ct);
			}
		}
	}
}
