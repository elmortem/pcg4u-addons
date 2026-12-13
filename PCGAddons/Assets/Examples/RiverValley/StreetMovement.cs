using System.Collections.Generic;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	internal sealed class StreetMovement
	{
		private readonly List<SignalController> _controllers = new();
		private readonly Dictionary<Vector2Int, List<CrossingSite>> _crossings = new();
		private readonly List<(CrossingSite Site, int Side, float Distance, RouteFollowers Group, int Index, int Next)> _queue = new();
		private readonly List<RouteFollowers> _groups = new();
		private readonly Dictionary<Vector2Int, int> _cells = new();
		private readonly List<TrafficSample> _cars = new();
		private int _frame = -1;
		private float _decisionTime;

		public void Register(SignalController controller)
		{
			_controllers.Add(controller);
			IndexSignals();
		}

		public void Remove(SignalController controller)
		{
			_controllers.Remove(controller);
			IndexSignals();
		}

		private void IndexSignals()
		{
			_decisionTime = 0;
			_crossings.Clear();
			foreach (var controller in _controllers)
			{
				foreach (var site in controller.Crossings)
				{
					var key = Cell(site.Center);
					if (!_crossings.TryGetValue(key, out var list))
					{
						list = new List<CrossingSite>();
						_crossings.Add(key, list);
					}
					list.Add(site);
				}
			}
		}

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
					_decisionTime += .1f;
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
			_queue.Clear();
			foreach (var controller in _controllers)
			{
				foreach (var site in controller.Crossings)
				{
					site.Passing = site.InUse = false;
					site.Positive = site.Negative = -1;
				}
			}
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
						float d = Mathf.Repeat(item.Start + group.Progress[i] - crossing.Entry + 12, path.Length) - 12;
						if (d < crossing.Length && !Signal(group, i, d, crossing) && d >= -2)
						{
							Cross(group, i, d, crossing);
						}
					}
				}
			}
			if (_controllers.Count > 0)
			{
				foreach (var controller in _controllers)
				{
					foreach (var site in controller.Crossings)
					{
						CheckTraffic(site, controller.Program);
						site.Advance(controller.Program, .1f);
					}
				}
				Pedestrians();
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

		private bool Signal(RouteFollowers group, int index, float distance, PedestrianCrossing crossing)
		{
			if (_controllers.Count == 0)
			{
				return false;
			}
			var center = crossing.Origin + crossing.Across * (.5f * crossing.Length);
			var key = Cell(center);
			for (int x = -1; x <= 1; x++)
			{
				for (int z = -1; z <= 1; z++)
				{
					if (!_crossings.TryGetValue(key + new Vector2Int(x, z), out var row))
					{
						continue;
					}
					foreach (var site in row)
					{
						float normal = Vector3.Dot(crossing.Across, site.Across);
						if ((center - site.Center).sqrMagnitude > 4 || Mathf.Abs(normal) < .98f)
						{
							continue;
						}
						if (distance >= 0)
						{
							site.InUse = true;
						}
						else if (distance >= -3)
						{
							site.Call();
						}
						int next = normal > 0 ? site.Positive : site.Negative;
						if (normal > 0)
						{
							site.Positive = _queue.Count;
						}
						else
						{
							site.Negative = _queue.Count;
						}
						_queue.Add((site, normal > 0 ? 1 : -1, distance, group, index, next));
						return true;
					}
				}
			}
			return false;
		}

		private void Pedestrians()
		{
			for (int i = 0; i < _queue.Count; i++)
			{
				var walker = _queue[i];
				float limit = walker.Distance < 0 && walker.Site.Phase != CrossingPhase.Walk ?
					Mathf.Max(0, -walker.Distance - .38f) : float.PositiveInfinity;
				int start = walker.Side > 0 ? walker.Site.Positive : walker.Site.Negative;
				for (int j = start; j >= 0; j = _queue[j].Next)
				{
					var other = _queue[j];
					if (other.Distance <= walker.Distance)
					{
						continue;
					}
					limit = Mathf.Min(limit, Mathf.Max(0, other.Distance - walker.Distance - 1.04f));
				}
				walker.Group.Limit[walker.Index] = Mathf.Min(walker.Group.Limit[walker.Index], limit);
			}
		}

		private void CheckTraffic(CrossingSite site, SignalProgram timing)
		{
			var cell = Cell(site.Center);
			var along = Vector3.Cross(site.Across, Vector3.up);
			const float halfLength = 2.65f;
			float stop = timing.StopLine + halfLength;
			for (int x = -2; x <= 2; x++)
			{
				for (int z = -2; z <= 2; z++)
				{
					if (!_cells.TryGetValue(cell + new Vector2Int(x, z), out int index))
					{
						continue;
					}
					while (index >= 0)
					{
						var car = _cars[index];
						index = car.Next;
						var delta = site.Center - car.Position;
						float alignment = Vector3.Dot(along, car.Forward);
						if (Mathf.Abs(delta.y) > 1.5f || Mathf.Abs(alignment) < .82f ||
							Mathf.Abs(Vector3.Dot(delta, site.Across)) > .5f * site.Width + .25f)
						{
							continue;
						}
						float distance = Vector3.Dot(delta, along) * Mathf.Sign(alignment);
						if (distance < -5)
						{
							continue;
						}
						if (distance < stop - .1f)
						{
							site.Passing = true;
							continue;
						}
						if (site.Phase == CrossingPhase.Vehicles ||
							site.Phase == CrossingPhase.Amber && distance < stop + car.Speed * car.Speed / 10f)
						{
							continue;
						}
						car.Stop(distance - stop);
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
