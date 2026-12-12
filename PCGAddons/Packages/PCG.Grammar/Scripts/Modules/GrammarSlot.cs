using System;
using UnityEngine;

namespace PCG.Grammar
{
	[Serializable]
	public sealed class GrammarSlot
	{
		public string Symbol = "S";
		[Tooltip("Nominal width in world units.")]
		public float Width = 1;
		public bool Scalable = true;
		[Tooltip("Height along the source normal.")]
		public float Elevation;
		[Tooltip("Leave empty to reserve the slot without placing modules.")]
		public GrammarRule Rule;
	}
}
