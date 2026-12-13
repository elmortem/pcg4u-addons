using System;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	[Serializable]
	public sealed class CrossingSite
	{
		public Vector3 Center;
		public Vector3 Across;
		public float Width;
		public float Offset;
		public CrossingHead First;
		public CrossingHead Second;
		public CrossingPhase Phase { get; private set; }
		public bool Requested { get; private set; }
		internal bool InUse;
		internal bool Passing;
		internal int Positive;
		internal int Negative;
		private float _clock;
		private float _vacant;

		public void ResetSignal(SignalProgram timing, bool preview)
		{
			Requested = InUse = Passing = false;
			Phase = CrossingPhase.Vehicles;
			_vacant = 0;
			_clock = Mathf.Repeat(Offset, timing.Duration);
			if (timing.Mode == CrossingMode.OnDemand || !preview)
			{
				_clock = Mathf.Repeat(Offset, timing.Drive);
			}
			else
			{
				while (_clock >= Duration(timing))
				{
					_clock -= Duration(timing);
					Phase = Next(Phase);
				}
			}
			Display();
		}

		public void Call()
		{
			if (!Requested && Phase != CrossingPhase.Walk)
			{
				Requested = true;
				Display();
			}
		}

		internal void Advance(SignalProgram timing, float step)
		{
			_clock += step;
			_vacant = InUse || Passing ? 0 : _vacant + step;
			if (_clock < Duration(timing))
			{
				return;
			}
			if (Phase == CrossingPhase.Vehicles && timing.Mode == CrossingMode.OnDemand && !Requested ||
				Phase is CrossingPhase.ClearVehicles or CrossingPhase.ClearWalkers && _vacant < timing.AllRed)
			{
				return;
			}
			_clock = _vacant = 0;
			Phase = Next(Phase);
			if (Phase == CrossingPhase.Walk)
			{
				Requested = false;
			}
			Display();
		}

		private static CrossingPhase Next(CrossingPhase phase)
		{
			return phase == CrossingPhase.ClearWalkers ? CrossingPhase.Vehicles : phase + 1;
		}

		private float Duration(SignalProgram timing)
		{
			return Phase switch
			{
				CrossingPhase.Vehicles => timing.Drive,
				CrossingPhase.Amber => timing.Amber,
				CrossingPhase.ClearVehicles => timing.AllRed,
				CrossingPhase.Walk => timing.Walk,
				_ => timing.Clear + timing.AllRed
			};
		}

		private void Display()
		{
			if (First)
			{
				First.Show(Phase, Requested);
			}
			if (Second)
			{
				Second.Show(Phase, Requested);
			}
		}
	}
}
