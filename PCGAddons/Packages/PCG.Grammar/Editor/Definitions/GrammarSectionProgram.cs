using System;
using System.Threading;
using PCG.Points;
using Unity.Mathematics;

namespace PCG.Grammar.Editors
{
	internal sealed class GrammarSectionProgram
	{
		public readonly GrammarProgram CrossSection;
		public readonly GrammarSlotProgram[] Slots;
		public readonly GrammarLayoutSettings Settings;
		public readonly bool Miter;
		public readonly float Width;

		public GrammarSectionProgram(GrammarDefinition definition, int maxModules)
		{
			if (definition == null)
			{
				throw new ArgumentException("Select a Grammar Definition.");
			}
			Width = definition.Width;
			Miter = definition.Miter;
			var modules = definition.Modules == null ? Array.Empty<GrammarPart>()
				: GrammarModules.Snapshot(definition.Modules.Modules, GrammarAxis.X);
			var parts = new GrammarPart[definition.Slots.Count];
			Slots = new GrammarSlotProgram[parts.Length];
			for (int i = 0; i < parts.Length; i++)
			{
				var slot = definition.Slots[i];
				parts[i] = new GrammarPart(slot.Symbol, slot.Width, slot.Scalable);
				Slots[i] = new GrammarSlotProgram(slot, modules);
			}
			CrossSection = new GrammarProgram(definition.Grammar, parts);
			if (!CrossSection.Success)
			{
				throw new ArgumentException($"Cross-section: {CrossSection.Errors[0]}");
			}
			Settings = new GrammarLayoutSettings
			{
				MaxModules = maxModules,
				Alignment = definition.Alignment,
				Remainder = definition.Remainder
			};
		}

		public GrammarSectionLayout Fit(PcgPointCloud source, int row, string widthAttribute, int seed, CancellationToken ct)
		{
			float width = string.IsNullOrEmpty(widthAttribute) ? 0 : source.Attributes.GetColumn<float>(widthAttribute)?.Values[row] ?? 0;
			var segment = new GrammarSegment(source, row, GrammarAxis.X, 0f, false, seed, null);
			var section = new GrammarSectionLayout(source, row, segment, width == 0 ? Width : width, Miter);
			if (section.Incomplete)
			{
				return section;
			}
			var cross = CrossSection.Fit(section.Width, segment.Seed, Settings, ct);
			section.Incomplete = cross.Incomplete;
			section.Error = cross.Error;
			int remaining = Settings.MaxModules - cross.Placements.Count;
			for (int i = 0; i < cross.Placements.Count; i++)
			{
				ct.ThrowIfCancellationRequested();
				var placement = cross.Placements[i];
				var slot = Slots[placement.Symbol];
				float offset = placement.Center - section.Width * 0.5f;
				float length = section.Length(offset);
				GrammarLayout modules = null;
				if (slot.Program != null && slot.Active(source, row))
				{
					var settings = new GrammarLayoutSettings
					{
						MaxModules = remaining, Alignment = slot.Alignment, Remainder = slot.Remainder
					};
					int slotSeed = (int)math.hash(new uint3((uint)segment.Seed, (uint)i, (uint)placement.Symbol));
					modules = slot.Program.Fit(length, slotSeed, settings, ct);
					if (modules.Error != null)
					{
						section.Error = remaining <= 0 ? "Slot and module limit exceeded." : modules.Error;
						section.Incomplete = true;
						section.Rows.Clear();
						return section;
					}
					section.Incomplete |= modules.Incomplete;
					remaining -= modules.Placements.Count;
				}
				section.Rows.Add((placement, modules));
			}
			return section;
		}
	}
}
