using UnityEngine;

namespace PCG.Grammar
{
	[CreateAssetMenu(menuName = "PCG/Grammar/Grammar Rule", fileName = "GrammarRule")]
	public sealed class GrammarRule : ScriptableObject
	{
		[Tooltip("Longitudinal grammar. Symbols come from the definition's module set.")]
		public string Grammar = "A*";
		public GrammarAlignment Alignment;
		public GrammarRemainder Remainder;
		[Tooltip("Restrict module placement while keeping the cross-section slot.")]
		public GrammarSpawnOn SpawnOn;
		[Tooltip("Rotate the local X axis of the slot by 180 degrees.")]
		public bool Reverse;
	}
}
