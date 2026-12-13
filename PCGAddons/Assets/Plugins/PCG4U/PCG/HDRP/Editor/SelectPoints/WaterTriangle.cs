using Unity.Mathematics;

namespace PCG.SelectPoints
{
	internal readonly struct WaterTriangle
	{
		private readonly float2 _a;
		private readonly float2 _b;
		private readonly float2 _c;
		public readonly float2 Min;
		public readonly float2 Max;

		public WaterTriangle(float2 a, float2 b, float2 c)
		{
			_a = a;
			_b = b;
			_c = c;
			Min = math.min(a, math.min(b, c));
			Max = math.max(a, math.max(b, c));
		}

		private static double Side(double2 a, double2 b, double2 p)
		{
			return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
		}

		public bool HasArea => Side(_a, _b, _c) != 0;

		public bool Contains(float2 point)
		{
			double a = Side(_a, _b, point);
			double b = Side(_b, _c, point);
			double c = Side(_c, _a, point);
			return a >= 0 && b >= 0 && c >= 0 || a <= 0 && b <= 0 && c <= 0;
		}
	}
}
