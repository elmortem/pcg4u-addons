using System.Collections.Generic;
using UnityEngine;

namespace PCG.Grammar
{
	[CreateAssetMenu(menuName = "PCG/Grammar/Module Set", fileName = "ModuleSet")]
	public sealed class ModuleSet : ScriptableObject
	{
		public List<GrammarModule> Modules = new();
	}
}
