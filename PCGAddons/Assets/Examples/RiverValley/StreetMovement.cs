using System.Collections.Generic;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	internal sealed class StreetMovement
	{
		private readonly List<RouteFollowers> _groups = new();
		private readonly Dictionary<Vector2Int, int> _cells = new();
		private readonly List<TrafficSample> _cars = new();
		private int _frame = -1;
		private float _decisionTime;

		public void Register(RouteFollowers group)
		{
			_groups.Add(group);
			_decisionTime = 0;
		}

		public void Remove(RouteFollowers group)
		{
			_groups.Remove(group);
			_decisionTime = 0;
		}

		public void Tick()
		{
			if (_frame == Time.frameCount)
			{
				return;
			}
			_frame = Time.frameCount;
			Advance(Time.deltaTime);
		}

		public void Advance(float dt)
		{
			while (dt > 0)
			{
				float step = Mathf.Min(dt, .1f);
				_decisionTime -= step;
				if (_decisionTime <= 0)
				{
					_decisionTime = .1f;
					Decide();
				}
				foreach (var group in _groups)
				{
					group.Advance(step);
				}
				dt -= step;
			}
		}

		private static Vector2Int Cell(Vector3 p)
		{
			return new Vector2Int(Mathf.FloorToInt(p.x / 24), Mathf.FloorToInt(p.z / 24));
		}

		private void Decide()
		{
			_cars.Clear();
			_cells.Clear();
			foreach (var group in _groups)
			{
				for (int i = 0; i < group.Items.Length; i++)
				{
					group.Limit[i] = float.PositiveInfinity;
					if (group.Stride > 0 || !group.Items[i].Target)
					{
						continue;
					}
					var item = group.Items[i];
					group.Paths[item.Path].Evaluate(item.Start + group.Progress[i], out var p, out var q);
					var key = Cell(p);
					bool exists = _cells.TryGetValue(key, out int previous);
					_cells[key] = _cars.Count;
					_cars.Add(new TrafficSample(group, i, p, q * Vector3.forward, exists ? previous : -1));
				}
			}
			foreach (var group in _groups)
			{
				if (group.Stride <= 0)
				{
					continue;
				}
				for (int i = 0; i < group.Items.Length; i++)
				{
					var item = group.Items[i];
					var path = group.Paths[item.Path];
					if (!item.Target)
					{
						continue;
					}
					foreach (var crossing in group.Crossings[item.Path])
					{
						float d = Mathf.Repeat(item.Start + group.Progress[i] - crossing.Entry + 2, path.Length) - 2;
						if (d < crossing.Length)
						{
							Cross(group, i, d, crossing);
						}
					}
				}
			}
			for (int i = 0; i < _cars.Count; i++)
			{
				var car = _cars[i];
				var key = Cell(car.Position);
				for (int x = -1; x <= 1; x++)
				{
					for (int z = -1; z <= 1; z++)
					{
						if (_cells.TryGetValue(new Vector2Int(key.x + x, key.y + z), out var j))
						{
							while (j >= 0)
							{
								var other = _cars[j];
								if (i != j)
								{
									car.Follow(other, i < j);
								}
								j = other.Next;
							}
						}
					}
				}
			}
		}

		private void Cross(RouteFollowers walkers, int index, float d, PedestrianCrossing crossing)
		{
			bool wait = false;
			foreach (var car in _cars)
			{
				var relative = car.Position - crossing.Origin;
				if (relative.sqrMagnitude > 42 * 42 || Mathf.Abs(relative.y) > 1)
				{
					continue;
				}
				float lane = Vector3.Dot(relative, crossing.Across);
				if (lane < d - 1.85f || lane > crossing.Length + .5f || lane < 0 || Mathf.Abs(Vector3.Dot(car.Forward, crossing.Across)) > .43f)
				{
					continue;
				}
				float distance = Vector3.Dot(crossing.Origin + crossing.Across * lane - car.Position, car.Forward);
				if (distance < -3.8f)
				{
					continue;
				}
				if (d < 0 && distance < 3.7f + car.Speed * car.Speed / 10)
				{
					wait = true;
					continue;
				}
				if (distance > 0)
				{
					car.Stop(distance - 4.1f);
				}
			}
			if (wait)
			{
				walkers.Limit[index] = Mathf.Max(0, -d - .28f);
			}
		}
	}
}
