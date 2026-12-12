using Unity.Mathematics;

namespace PCG.Grammar
{
	public readonly struct GrammarSkeletonPatch
	{
		public readonly double3 A;
		public readonly double3 B;
		public readonly double3 C;
		public readonly double3 D;
		public readonly int Edge;
		public readonly bool Gable;

		public GrammarSkeletonPatch(double3 a, double3 b, double3 c, double3 d, int edge, bool gable)
		{
			A = a;
			B = b;
			C = c;
			D = d;
			Edge = edge;
			Gable = gable;
		}
	}
}
