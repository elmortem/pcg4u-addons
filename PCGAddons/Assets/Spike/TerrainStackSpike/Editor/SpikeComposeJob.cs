using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace PCG.Terrain.Spike
{
	[BurstCompile(CompileSynchronously = true)]
	public struct SpikeComposeJob : IJobParallelFor
	{
		[ReadOnly] public NativeArray<float> Layers;
		[WriteOnly] public NativeArray<ushort> Result;
		public float Alpha;

		public void Execute(int index)
		{
			float height = 0;
			for (int layer = 0; layer < 8; layer++)
			{
				height = math.lerp(height, Layers[layer * Result.Length + index], Alpha);
			}
			Result[index] = (ushort)math.round(height * 32766f);
		}
	}
}
