using System.Threading;
using PCG.Points;
using Unity.Mathematics;

namespace PCG.Grammar
{
	public readonly struct GrammarSegment
	{
		public readonly float3 Center;
		public readonly float3 Direction;
		public readonly float Length;
		public readonly int Seed;

		public GrammarSegment(PcgPointCloud source, int row, GrammarAxis axis, float fallbackLength,
			bool flip, int seed, string seedAttribute)
		{
			var point = source[row];
			var bounds = PcgBoundsOps.Read(source, row);
			var scale = source.GetScale3(row);
			int component = (int)axis;
			Center = point.Position + math.mul(point.Rotation, bounds.Center * scale);
			var direction = float3.zero;
			direction[component] = flip != (scale[component] < 0) ? -1f : 1f;
			Direction = math.mul(point.Rotation, direction);
			Length = source.Attributes.HasColumn(PcgPointAttributes.BoundsExtents)
				? math.abs(2f * bounds.Extents[component] * scale[component])
				: fallbackLength;
			if (!math.all(math.isfinite(Center)) || !math.all(math.isfinite(Direction)))
			{
				Length = 0f;
			}

			var ids = string.IsNullOrEmpty(seedAttribute) ? null : source.Attributes.GetColumn<int>(seedAttribute);
			uint key = ids == null ? math.hash(point.Position) : (uint)ids.Values[row];
			Seed = (int)math.hash(new uint2((uint)seed, key));
		}

		public void WriteTo(PcgPointCloud output, PcgPointCloud input, int row, GrammarProgram program,
			GrammarLayout layout, GrammarAxis axis, CancellationToken ct)
		{
			for (int i = 0; i < layout.Placements.Count; i++)
			{
				if ((i & 1023) == 0)
				{
					ct.ThrowIfCancellationRequested();
				}

				var placement = layout.Placements[i];
				var part = program[placement.Symbol];
				var scale = new float3(1f);
				scale[(int)axis] = placement.Stretch;
				var point = input[row];
				point.Scale = 1f;
				point.Position = Center + Direction * (placement.Center - Length * 0.5f)
					- math.mul(point.Rotation, part.Center * scale);

				int index = output.Count;
				output.AppendFrom(input, row, point);
				var attributes = output.Attributes;
				GrammarPlacementAttributes.Write(attributes, index, i, layout.Placements.Count, placement, part, scale);
			}
		}
	}
}
