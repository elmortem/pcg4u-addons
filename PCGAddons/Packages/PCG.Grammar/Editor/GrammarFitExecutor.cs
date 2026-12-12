using System.Collections.Generic;
using PCG.Exec;

namespace PCG.Grammar.Editors
{
	public abstract class GrammarFitExecutor<T> : PcgAsyncPreviewNodeExecutor<T> where T : GrammarFitNode
	{
		public override int GetVersionSalt()
		{
			return GrammarModules.Hash(Data.ModuleSet == null ? Data.Modules : Data.ModuleSet.Modules);
		}

		public override void CollectExternalObjects(List<UnityEngine.Object> result)
		{
			if (Data.ModuleSet != null)
			{
				result.Add(Data.ModuleSet);
			}
			var modules = Data.ModuleSet == null ? Data.Modules : Data.ModuleSet.Modules;
			foreach (var module in modules)
			{
				if (module.Prefab != null)
				{
					result.Add(module.Prefab);
				}
			}
		}

		protected GrammarLayoutSettings Settings()
		{
			return new GrammarLayoutSettings
			{
				Remainder = Data.Remainder,
				Alignment = Data.Alignment,
				MaxStretch = GetInputValue(nameof(Data.MaxStretch), Data.MaxStretch),
				MaxModules = GetInputValue(nameof(Data.MaxModules), Data.MaxModules),
				Tolerance = GetInputValue(nameof(Data.Tolerance), Data.Tolerance)
			};
		}
	}
}
