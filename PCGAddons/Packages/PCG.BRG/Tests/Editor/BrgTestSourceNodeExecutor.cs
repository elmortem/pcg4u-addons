using System.Collections.Generic;
using PCG.Exec;
using PCG.Instances;
using PCG.Points;
using Unity.Mathematics;

namespace PCG.BRG.Tests
{
	public sealed class BrgTestSourceNodeExecutor : PcgSyncNodeExecutor<BrgTestSourceNode>
	{
		public PcgOutput<PcgPointCloud> Points;
		public PcgOutput<List<BrgInstanceData>> Batches;
		public PcgOutput<List<GameObjectInstanceData>> Instances;

		protected override void DoCompute()
		{
			var batch = new BrgInstanceData { Prefab = Data.Prefab };
			var instances = new List<GameObjectInstanceData>();
			using var cloud = Points.RentLease(Data.Count);
			for (int i = 0; i < Data.Count; i++)
			{
				var point = new PointData
				{
					Position = new float3(Data.Offset + i, 0, 0),
					Normal = math.up(),
					Scale = 2
				};
				cloud.Value.Add(point);
				if (GetOutputPort(nameof(Data.Batches)).IsConnected)
				{
					batch.Points.Add(point);
				}
				if (GetOutputPort(nameof(Data.Instances)).IsConnected)
				{
					instances.Add(new GameObjectInstanceData
					{
						Prefab = Data.Prefab,
						Point = point,
						Scale3 = new float3(2, 3, 4)
					});
				}
			}
			cloud.Publish();
			Batches.Value = new List<BrgInstanceData> { batch };
			Instances.Value = instances;
		}
	}
}
