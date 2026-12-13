using UnityEngine;

namespace PCG.Geometry.Examples
{
	internal readonly struct TrafficSample
	{
		private readonly RouteFollowers _group;
		private readonly int _index;
		public readonly Vector3 Position;
		public readonly Vector3 Forward;
		public readonly int Next;
		public float Speed => _group.Velocity[_index];

		public TrafficSample(RouteFollowers group, int index, Vector3 position, Vector3 forward, int next)
		{
			_group = group;
			_index = index;
			Position = position;
			Forward = forward;
			Next = next;
		}

		public void Stop(float distance)
		{
			_group.Limit[_index] = Mathf.Max(0, Mathf.Min(distance, _group.Limit[_index]));
		}

		public void Follow(TrafficSample other, bool priority)
		{
			Vector3 gap = other.Position - Position;
			if (gap.sqrMagnitude > 24 * 24 || Mathf.Abs(gap.y) > 2)
			{
				return;
			}
			float along = Vector3.Dot(gap, Forward);
			if (along < .01f)
			{
				return;
			}
			float alignment = Vector3.Dot(Forward, other.Forward);
			if (alignment > .72f)
			{
				if (gap.sqrMagnitude - along * along < 4.15f)
				{
					Stop(along - 5.8f + other.Speed * other.Speed / 10);
				}
				return;
			}
			if (Mathf.Abs(alignment) > .72f)
			{
				return;
			}
			float side = -Vector3.Dot(gap, other.Forward);
			float ahead = (along + side * alignment) / (1 - alignment * alignment);
			float lateral = side + ahead * alignment;
			if (ahead < 0 || lateral < -3.1f || lateral > 21)
			{
				return;
			}
			float ourTime = ahead / Mathf.Max(Speed, 2);
			float theirTime = lateral / Mathf.Max(other.Speed, 2);
			if (ourTime + .05f < theirTime || priority && Mathf.Abs(ourTime - theirTime) <= .05f)
			{
				return;
			}
			if (ourTime - theirTime < 5.6f / Mathf.Max(2, other.Speed) || lateral < 3.3f)
			{
				Stop(ahead - 4.7f);
			}
		}
	}
}
