using Unity.Mathematics;

namespace PCG.Grammar
{
	internal sealed class GrammarWaveEdge
	{
		public double2 A;
		public double2 B;
		public double2 StartVelocity;
		public double2 EndVelocity;
		public readonly double2 Direction;
		public readonly double2 Normal;
		public readonly int Index;
		public int Speed;

		public GrammarWaveEdge(double2 a, double2 b, int index, int speed)
		{
			A = a;
			B = b;
			Direction = math.normalize(b - a);
			Normal = new double2(-Direction.y, Direction.x);
			Index = index;
			Speed = speed;
		}
	}
}
