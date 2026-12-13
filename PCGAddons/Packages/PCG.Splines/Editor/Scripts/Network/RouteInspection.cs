using System.Collections.Generic;
using Unity.Mathematics;

namespace PCG.Splines
{
	internal sealed class RouteInspection
	{
		public int Route;
		public int Element;
		public int Row;
		public int Start;
		public int End;
		public bool Exit;
		public bool Closed;
		public bool DeadEnd;
		public bool Reached;
		public bool FromOrigin;
		public RouteArc[] Arcs;
		public string Reason = "Clear";
		public double Distance;
		public double Clearance = double.PositiveInfinity;
		public RouteBox Pose;
		public int Obstacle = -1;
		public readonly List<RouteBox> Corridor = new();
		private int _samples;
		private int _stride = 1;
		public bool Clear => Reason == "Clear";

		public void Observe(RouteBox pose, double distance, double clearance, int obstacle, string reason)
		{
			if (_samples++ % _stride == 0)
			{
				if (Corridor.Count == 64)
				{
					for (int i = 1; i < 32; i++)
					{
						Corridor[i] = Corridor[2 * i];
					}
					Corridor.RemoveRange(32, 32);
					_stride *= 2;
				}
				Corridor.Add(pose);
			}
			bool upgrade = reason != "Clear" && (Clear || Reason == "Unresolved" && reason != "Unresolved"
				|| Reason != "Contact" && reason == "Contact");
			if (upgrade || reason == Reason && (clearance < Clearance || Corridor.Count == 1))
			{
				Pose = pose;
				Distance = distance;
				Obstacle = obstacle;
				Reason = reason;
			}
			Clearance = math.min(Clearance, clearance);
		}
	}
}
