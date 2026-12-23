using System;

namespace PCG.Terrain
{
	public sealed class RouteSettings
	{
		public float Step;
		public float MaxGrade;
		public float GradeCost;
		public float TurnCost;
		public float CrossingCost;
		public float ReuseCost;
		public float Smoothing;
		public float Spacing;

		public void Validate()
		{
			if (!(Step > 0) || !float.IsFinite(Step) || !(Spacing > 0) || !float.IsFinite(Spacing))
			{
				throw new ArgumentException("Use a positive Step and a positive Spacing.");
			}
			if (!(MaxGrade > 0) || !float.IsFinite(MaxGrade) || !(GradeCost >= 0) || !float.IsFinite(GradeCost))
			{
				throw new ArgumentException("Use a positive Max Grade and a nonnegative Grade Cost.");
			}
			if (!(TurnCost >= 0) || !float.IsFinite(TurnCost))
			{
				throw new ArgumentException("Use a nonnegative Turn Cost.");
			}
			if (!(CrossingCost >= 1) || !float.IsFinite(CrossingCost) || !(ReuseCost > 0 && ReuseCost <= 1))
			{
				throw new ArgumentException("Use a Crossing Cost of at least one and a Reuse Cost above zero and up to one.");
			}
			if (!(Smoothing >= 0) || !float.IsFinite(Smoothing))
			{
				throw new ArgumentException("Use a nonnegative Smoothing.");
			}
		}
	}
}
