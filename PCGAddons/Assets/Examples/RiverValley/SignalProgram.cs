using System;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	[Serializable]
	public struct SignalProgram
	{
		public CrossingMode Mode;
		public float Drive;
		public float Amber;
		public float AllRed;
		public float Walk;
		public float Clear;
		public float StopLine;

		public readonly float Duration => Drive + Amber + AllRed * 2 + Walk + Clear;

		public readonly void Validate()
		{
			if (!(Drive >= 1 && Amber >= .5f && AllRed >= .25f && Walk >= 1 && Clear >= 0 &&
				Duration <= 3600 && StopLine >= 2.6f && StopLine <= 8))
			{
				throw new ArgumentException("Set vehicle and walk times to at least 1 s, amber to 0.5 s or more and all-red time to at least 0.25 s. Use a stop line between 2.6 and 8 m.");
			}
		}
	}
}
