using System.Collections.Generic;
using UnityEngine;

namespace PCG.Grammar
{
	[CreateAssetMenu(menuName = "PCG/Grammar/Grammar Definition", fileName = "GrammarDefinition")]
	public sealed class GrammarDefinition : ScriptableObject
	{
		[Tooltip("Cross-section grammar in local Z, from negative to positive.")]
		public string Grammar = "S";
		[Tooltip("Default cross-section width when the width attribute is absent or zero.")]
		public float Width = 1;
		[Tooltip("Align adjacent offset centerlines at their intersection.")]
		public bool Miter = true;
		public GrammarAlignment Alignment = GrammarAlignment.Center;
		public GrammarRemainder Remainder;
		public List<GrammarSlot> Slots = new() { new GrammarSlot() };
		public ModuleSet Modules;
	}
}
