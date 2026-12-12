using PCG.Points;

namespace PCG.Grammar.Editors
{
	public sealed class GrammarSplineLayout
	{
		public readonly PcgPointCloud Points = new();
		public bool Incomplete;
		public bool Overstretched;
		public string Error;
	}
}
