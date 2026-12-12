using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Splines;
using PCG.Utilities;
using Unity.Mathematics;

namespace PCG.Grammar.Editors
{
	internal readonly struct GrammarSplineSource
	{
		public readonly PcgSplineSet Set;
		public readonly int Row;
		public readonly SplineSnapshot Snapshot;
		public readonly int Seed;

		private GrammarSplineSource(PcgSplineSet set, int row, int seed, string key)
		{
			Set = set;
			Row = row;
			Snapshot = SplineSnapshot.Capture(set[row]);
			var identity = string.IsNullOrEmpty(key) ? null : set.Attributes.GetColumn<int>(key);
			uint value = identity == null ? math.hash(Snapshot.Knots[0].Position) : (uint)identity.Values[row];
			Seed = (int)math.hash(new uint2((uint)seed, value));
		}

		public static async UniTask<List<GrammarSplineSource>> Capture(PcgNodeExecutor owner,
			PcgSplineSet[] sets, CancellationToken ct, int seed = 0, string key = null)
		{
			var inputs = new List<GrammarSplineSource>();
			using var scope = OperationScope.Start(owner);
			foreach (var set in sets)
			{
				if (set == null)
				{
					continue;
				}
				for (int row = 0; row < set.Count; row++)
				{
					if (set[row] != null && set[row].Count >= 2)
					{
						inputs.Add(new GrammarSplineSource(set, row, seed, key));
					}
					if (scope.ShouldYield(ct: ct))
					{
						await scope.YieldAsync(ct);
					}
				}
			}
			return inputs;
		}
	}
}
