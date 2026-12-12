using System;
using PCG.Points;

namespace PCG.Grammar.Editors
{
	internal readonly struct GrammarSlotProgram
	{
		public readonly float Elevation;
		public readonly bool Reverse;
		public readonly GrammarProgram Program;
		public readonly GrammarSpawnOn SpawnOn;
		public readonly GrammarRemainder Remainder;
		public readonly GrammarAlignment Alignment;

		public GrammarSlotProgram(GrammarSlot slot, GrammarPart[] modules)
		{
			Elevation = slot.Elevation;
			Reverse = false;
			Program = null;
			SpawnOn = default;
			Remainder = default;
			Alignment = default;
			if (!float.IsFinite(Elevation))
			{
				throw new ArgumentException($"Invalid elevation on slot '{slot.Symbol}'.");
			}
			if (slot.Rule == null)
			{
				return;
			}
			var rule = slot.Rule;
			Reverse = rule.Reverse;
			SpawnOn = rule.SpawnOn;
			Remainder = rule.Remainder;
			Alignment = rule.Alignment;
			Program = new GrammarProgram(rule.Grammar, modules);
			if (!Program.Success)
			{
				throw new ArgumentException($"Slot '{slot.Symbol}': {Program.Errors[0]}");
			}
		}

		public bool Active(PcgPointCloud cloud, int row)
		{
			var attributes = cloud.Attributes;
			return SpawnOn switch
			{
				GrammarSpawnOn.FirstSegment => (attributes.GetColumn<int>("segmentIndex")?.Values[row] ?? 0) == 0,
				GrammarSpawnOn.FinalSegment => (attributes.GetColumn<int>("nextSegment")?.Values[row] ?? -1) <= 0,
				GrammarSpawnOn.OpenEnds => (attributes.GetColumn<int>("prevSegment")?.Values[row] ?? -1) < 0
					|| (attributes.GetColumn<int>("nextSegment")?.Values[row] ?? -1) < 0,
				GrammarSpawnOn.Outer => !(attributes.GetColumn<bool>("isHole")?.Values[row] ?? false),
				GrammarSpawnOn.Holes => attributes.GetColumn<bool>("isHole")?.Values[row] ?? false,
				_ => true
			};
		}
	}
}
