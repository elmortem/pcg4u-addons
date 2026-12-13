using Unity.Mathematics;

namespace PCG.Geometry
{
	internal struct SeamResult
	{
		public int Tile;
		public int2 Cell;
		public int Triangle;
		public float HeightGap;
		public float LateralGap;
		public float Overlap;
		public float Angle;
		public float Score;
		public string Reason;

		public void Fail(string reason)
		{
			Reason = reason;
			Score = float.PositiveInfinity;
		}

		public void Compare(float error, float tolerance, string reason)
		{
			float ratio = error / math.max(1e-7f, tolerance);
			if (error > tolerance + 1e-6f && ratio > Score)
			{
				Score = ratio;
				Reason = reason;
			}
		}
	}
}
