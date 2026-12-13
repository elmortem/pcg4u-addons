using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class SignalController : MonoBehaviour
	{
		public SharedGroupMaker Owner;
		public SignalProgram Program;
		public CrossingSite[] Crossings;
		private StreetMovement _movement;

		private void Start()
		{
			Program.Validate();
			foreach (var site in Crossings)
			{
				site.ResetSignal(Program, false);
			}
			_movement = Owner.Movement;
			_movement.Register(this);
		}

		private void Update()
		{
			_movement.Tick();
		}

		private void OnEnable()
		{
			if (_movement != null)
			{
				_movement.Register(this);
			}
		}

		private void OnDisable()
		{
			if (_movement != null)
			{
				_movement.Remove(this);
			}
		}

		public void Preview(float seconds)
		{
			Program.Validate();
			foreach (var site in Crossings)
			{
				float offset = site.Offset;
				site.Offset = Mathf.Repeat(offset, Program.Drive) + seconds;
				site.ResetSignal(Program, true);
				site.Offset = offset;
			}
		}
	}
}
