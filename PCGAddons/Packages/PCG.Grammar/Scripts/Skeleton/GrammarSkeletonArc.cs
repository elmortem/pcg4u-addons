using Unity.Mathematics;

namespace PCG.Grammar
{
	public readonly struct GrammarSkeletonArc
	{
		public readonly double3 A;
		public readonly double3 B;
		public readonly GrammarArcRole Role;
		public readonly int Edge;

		public GrammarSkeletonArc(double3 a, double3 b, GrammarArcRole role, int edge)
		{
			A = a;
			B = b;
			Role = role;
			Edge = edge;
		}
	}
}
