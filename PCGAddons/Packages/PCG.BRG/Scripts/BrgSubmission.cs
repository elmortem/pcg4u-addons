using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PCG.BRG.Editor")]

namespace PCG.BRG
{
	internal sealed class BrgSubmission : List<BrgInstanceData>
	{
		public readonly ComputeShader Memcpy;
		public readonly List<BrgBlock> Blocks = new();
		public readonly List<BrgSpatialBlock> Spatial = new();
		public readonly Func<bool> IsCurrent;

		public BrgSubmission(ComputeShader memcpy, Func<bool> isCurrent = null)
		{
			Memcpy = memcpy;
			IsCurrent = isCurrent;
		}

		public async UniTask PrepareAsync(string ownerKey, float4x4 host, CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();

			using var scope = OperationScope.Start(ownerKey);
			for (int index = 0; index < Count; index++)
			{
				int prototypeIndex = index;
				var batch = this[index];
				if (batch?.Points == null || !batch.Points.IsValid())
				{
					throw new InvalidOperationException($"BRG prototype {index} has an invalid cloud.");
				}
				if (batch is BrgHierarchyData { Parts: { Length: > 0 } } hierarchy)
				{
					await BrgSpatialBlock.Build(ownerKey, index, hierarchy, host, Spatial, ct);
					await scope.Step(maxSteps: 1, ct: ct);
					continue;
				}
				if (Memcpy == null || !Memcpy.HasKernel("CSMain") || Memcpy.FindKernel("CSMain") != 0)
				{
					throw new InvalidOperationException("BRG requires a Memcpy compute shader with CSMain as kernel 0.");
				}
				var prototype = new BrgPrototype(batch.Prefab, index);
				for (int offset = 0; offset < batch.Points.Count; offset += BrgBlock.Capacity)
				{
					var block = new BrgBlock(prototype, offset, math.min(BrgBlock.Capacity, batch.Points.Count - offset));
					await PcgEditorBridge.RunIndexed(ownerKey, block.JobBounds.Length,
						job => block.Fill(job, host, batch.Points, prototypeIndex), ct);
					Blocks.Add(block);
					await scope.Step(maxSteps: 1, ct: ct);
				}
			}
			CheckCurrent(ct);
		}

		public void CheckCurrent(CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			if (IsCurrent != null && !IsCurrent())
			{
				throw new OperationCanceledException("BRG inputs changed during generation.");
			}
		}
	}
}
