using System.Collections.Generic;
using PCG.Editors;
using PCG.Instances;
using Unity.Mathematics;

namespace PCG.Grammar.Editors
{
	internal static class GrammarModules
	{
		public static GrammarPart[] Snapshot(List<GrammarModule> modules, GrammarAxis axis)
		{
			var parts = new GrammarPart[modules.Count];
			for (int i = 0; i < modules.Count; i++)
			{
				var module = modules[i];
				float size = module.Size;
				var extents = axis switch
				{
					GrammarAxis.Y => new float3(module.Height, size, module.Depth) * 0.5f,
					GrammarAxis.Z => new float3(module.Depth, module.Height, size) * 0.5f,
					_ => new float3(size, module.Height, module.Depth) * 0.5f
				};
				var center = float3.zero;
				if (module.GuessSize)
				{
					if (!PcgPrefabBounds.TryGet(module.Prefab, out var bounds))
					{
						size = 0f;
					}
					else
					{
						extents = bounds.Extents;
						center = bounds.Center;
						size = extents[(int)axis] * 2f + module.Padding;
					}
				}
				extents[(int)axis] = size * 0.5f;
				var color = module.DebugColor;
				parts[i] = new GrammarPart(module.Symbol, size, module.Scalable, extents, center, new float3(color.r, color.g, color.b));
			}
			return parts;
		}

		public static List<AttributeRuleEntry> BuildRules(List<GrammarModule> modules)
		{
			var rules = new List<AttributeRuleEntry>();
			for (int i = 0; i < modules.Count; i++)
			{
				var prefab = modules[i].Prefab;
				if (prefab != null)
				{
					rules.Add(new AttributeRuleEntry { Key = i, Weights = { new GameObjectWeight { Prefab = prefab } } });
				}
			}
			return rules;
		}

		public static int Hash(List<GrammarModule> modules)
		{
			unchecked
			{
				int hash = modules.Count;
				foreach (var module in modules)
				{
					hash = hash * 397 ^ GrammarPart.StableHash(module.Symbol);
					hash = hash * 397 ^ module.Size.GetHashCode();
					hash = hash * 397 ^ module.Height.GetHashCode();
					hash = hash * 397 ^ module.Depth.GetHashCode();
					hash = hash * 397 ^ module.DebugColor.GetHashCode();
					hash = hash * 397 ^ module.Scalable.GetHashCode();
					hash = hash * 397 ^ module.GuessSize.GetHashCode();
					hash = hash * 397 ^ module.Padding.GetHashCode();
					if (module.Prefab != null)
					{
						hash = hash * 397 ^ PcgPrefabBounds.GetContentHash(module.Prefab);
					}
				}
				return hash;
			}
		}
	}
}
