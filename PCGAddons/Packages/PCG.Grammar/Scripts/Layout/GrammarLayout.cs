using System.Collections.Generic;

namespace PCG.Grammar
{
	public sealed class GrammarLayout
	{
		public readonly List<GrammarPlacement> Placements = new();
		public float Remaining;
		public bool Incomplete;
		public bool Overstretched;
		public string Error;
	}
}
