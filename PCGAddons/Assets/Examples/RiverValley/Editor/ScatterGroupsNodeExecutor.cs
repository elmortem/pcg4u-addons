using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Instances;
using PCG.Splines;

namespace PCG.Geometry.Examples
{
	public sealed class ScatterGroupsNodeExecutor : PcgAsyncNodeExecutor<ScatterGroupsNode>, INodeInfo
	{
		public PcgOutput<List<InstanceData>> Results;
		public bool HasNodeInfo => IsComputed;
		public string NodeInfo => $"Groups {Results.Value.Count}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var models = new List<InstanceData>();
			var groups = new List<PlaceGroupNodeExecutor>();
			foreach (var input in GetInputPort(nameof(Data.Groups)).GetConnections())
			{
				if (input.Owner is not PlaceGroupNodeExecutor group)
				{
					throw new ArgumentException("Connect Place Scatter Group outputs to Groups.");
				}
				groups.Add(group);
				models.AddRange(group.Results.Value);
			}
			if (Graph.Host is IInstanceMakerContainer host && PcgGenerationScope.IsGeneratingFor(this))
			{
				var makers = host.InstanceMakers.OfType<SharedGroupMaker>().ToArray();
				foreach (var maker in makers)
				{
					maker.BeginBatch();
				}
				try
				{
					foreach (var group in groups)
					{
						ct.ThrowIfCancellationRequested();
						if (!host.IsGenerated(group.Address.ToKey(), group.EffectiveVersion))
						{
							await group.PlaceAsync(host, ct);
						}
						PcgComputeSystem.ReportProgress(this);
					}
				}
				finally
				{
					foreach (var maker in makers)
					{
						maker.EndBatch();
					}
				}
			}
			Results.Value = models;
		}
	}
}
