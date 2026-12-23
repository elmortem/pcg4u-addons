using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class TerrainRouter
	{
		private const float Excess = 40;
		private const float FreeTurn = 0.5f;
		private const float Beside = 2;
		private const float Verge = 3;
		private const float Contact = 1;
		private static readonly Vector2Int[] Moves =
		{
			new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1),
			new(2, 1), new(2, -1), new(-2, 1), new(-2, -1), new(1, 2), new(1, -2), new(-1, 2), new(-1, -2)
		};

		private readonly RouteSettings _settings;
		private readonly double _x;
		private readonly double _z;
		private readonly float _stepX;
		private readonly float _stepZ;
		private readonly int _columns;
		private readonly int _rows;
		private readonly float[] _heights;
		private readonly float[] _ground;
		private readonly float[] _cost;
		private readonly int[] _owner;
		private readonly float[] _along;
		private readonly float[] _near;
		private readonly List<RoutePath> _routes = new();
		private readonly List<float[]> _arcs = new();
		private readonly ushort[] _blocked;
		private readonly IReadOnlyList<TerrainBrush> _obstacles;
		private readonly float[] _distance;
		private readonly int[] _from;
		private readonly bool[] _closed;
		private readonly RouteQueue _queue = new();

		public TerrainRouter(TerrainHeights ground, Vector3 origin, Vector3 size, RouteSettings settings,
			IReadOnlyList<TerrainBrush> obstacles, IReadOnlyList<TerrainBrush> channels, ref PcgTerrainWork work)
		{
			settings.Validate();
			_settings = settings;
			_x = origin.x;
			_z = origin.z;
			int cellsX = Math.Max(1, (int)MathF.Round(size.x / settings.Step));
			int cellsZ = Math.Max(1, (int)MathF.Round(size.z / settings.Step));
			if ((long)(cellsX + 1) * (cellsZ + 1) > 4194304)
			{
				throw new ArgumentException("Increase Step. The search grid is limited to 4194304 cells.");
			}
			_stepX = size.x / cellsX;
			_stepZ = size.z / cellsZ;
			_columns = cellsX + 1;
			_rows = cellsZ + 1;
			int count = _columns * _rows;
			_heights = new float[count];
			_ground = new float[count];
			_cost = new float[count];
			_owner = new int[count];
			_along = new float[count];
			_near = new float[count];
			_blocked = new ushort[count];
			_distance = new float[count];
			_from = new int[count];
			_closed = new bool[count];
			_obstacles = obstacles;
			for (int row = 0; row < _rows; row++)
			{
				for (int column = 0; column < _columns; column++)
				{
					work.Step();
					int cell = row * _columns + column;
					_heights[cell] = _ground[cell] = ground.Height(_x + column * _stepX, _z + row * _stepZ);
					_cost[cell] = 1;
					_owner[cell] = -1;
					_near[cell] = float.PositiveInfinity;
				}
			}
			foreach (var channel in channels)
			{
				Cover(channel, Math.Max(_stepX, _stepZ) * 0.5f, ref work, cell => _cost[cell] = settings.CrossingCost);
			}
			foreach (var obstacle in obstacles)
			{
				Cover(obstacle, 0, ref work, cell => _blocked[cell]++);
			}
		}

		public RoutePath Route(IReadOnlyList<Vector3> knots, ref PcgTerrainWork work)
		{
			var open = new List<TerrainBrush>();
			foreach (var obstacle in _obstacles)
			{
				foreach (var knot in knots)
				{
					float dx = knot.x - obstacle.A.x;
					float dz = knot.z - obstacle.A.z;
					if (dx * dx + dz * dz <= obstacle.RadiusA * obstacle.RadiusA)
					{
						open.Add(obstacle);
						break;
					}
				}
			}
			foreach (var obstacle in open)
			{
				Cover(obstacle, 0, ref work, cell => _blocked[cell]--);
			}
			var raw = new List<RouteStep> { Knot(knots[0]) };
			for (int i = 1; i < knots.Count; i++)
			{
				if (!Search(Cell(knots[i - 1]), Cell(knots[i]), raw, ref work))
				{
					raw.Clear();
					break;
				}
				raw.Add(Knot(knots[i]));
			}
			foreach (var obstacle in open)
			{
				Cover(obstacle, 0, ref work, cell => _blocked[cell]++);
			}
			if (raw.Count == 0)
			{
				return null;
			}
			var path = Join(raw, ref work);
			Remember(path, ref work);
			return path;
		}

		private RouteStep Knot(Vector3 point)
		{
			int owner = _owner[Cell(point)];
			if (owner >= 0)
			{
				float along = Project(owner, point, out float distance);
				if (distance <= Contact)
				{
					return new RouteStep(point, owner, along);
				}
			}
			return new RouteStep(point, -1, 0);
		}

		private bool Search(int start, int goal, List<RouteStep> result, ref PcgTerrainWork work)
		{
			if (start == goal)
			{
				return true;
			}
			Array.Fill(_distance, float.PositiveInfinity);
			Array.Clear(_closed, 0, _closed.Length);
			_queue.Clear();
			_distance[start] = 0;
			_from[start] = -1;
			_queue.Push(start, 0);
			int goalColumn = goal % _columns;
			int goalRow = goal / _columns;
			while (_queue.Count > 0)
			{
				work.Step();
				int cell = _queue.Pop();
				if (cell == goal)
				{
					break;
				}
				if (_closed[cell])
				{
					continue;
				}
				_closed[cell] = true;
				int column = cell % _columns;
				int row = cell / _columns;
				int before = _from[cell];
				foreach (var move in Moves)
				{
					int nextColumn = column + move.x;
					int nextRow = row + move.y;
					if (nextColumn < 0 || nextRow < 0 || nextColumn >= _columns || nextRow >= _rows)
					{
						continue;
					}
					int next = nextRow * _columns + nextColumn;
					if (_closed[next] || _blocked[next] > 0)
					{
						continue;
					}
					float run = Run(move.x, move.y);
					float grade = Math.Abs(_heights[next] - _heights[cell]) / run / _settings.MaxGrade;
					float price = run * 0.5f * (_cost[cell] + _cost[next]) * (1 + _settings.GradeCost * grade * grade);
					if (grade > 1)
					{
						price += run * Excess * (grade - 1);
					}
					if (before >= 0)
					{
						price += Turn(column - before % _columns, row - before / _columns, move.x, move.y);
					}
					float distance = _distance[cell] + price;
					if (distance >= _distance[next])
					{
						continue;
					}
					_distance[next] = distance;
					_from[next] = cell;
					_queue.Push(next, distance + Run(goalColumn - nextColumn, goalRow - nextRow) * _settings.ReuseCost);
				}
			}
			if (float.IsPositiveInfinity(_distance[goal]))
			{
				return false;
			}
			int first = result.Count;
			for (int cell = _from[goal]; cell != start && cell >= 0; cell = _from[cell])
			{
				var point = new Vector3((float)(_x + cell % _columns * _stepX), _heights[cell], (float)(_z + cell / _columns * _stepZ));
				result.Add(new RouteStep(point, _owner[cell], _along[cell]));
			}
			result.Reverse(first, result.Count - first);
			return true;
		}

		private RoutePath Join(List<RouteStep> raw, ref PcgTerrainWork work)
		{
			var path = new RoutePath();
			var free = new List<Vector3>();
			for (int i = 0; i < raw.Count; i++)
			{
				int owner = raw[i].Owner;
				if (owner < 0)
				{
					free.Add(raw[i].Point);
					continue;
				}
				int last = i;
				while (last + 1 < raw.Count && raw[last + 1].Owner == owner
					&& Math.Abs(raw[last + 1].Along - raw[last].Along) <= 3 * Flat(raw[last + 1].Point - raw[last].Point) + _stepX + _stepZ)
				{
					last++;
				}
				Follow(raw, i, last, path, free, ref work);
				i = last;
			}
			Shape(free, path, ref work);
			for (int i = 1; i < path.Points.Count; i++)
			{
				var span = path.Points[i] - path.Points[i - 1];
				float run = Flat(span);
				path.Length += span.magnitude;
				if (run > 0)
				{
					path.Grade = Math.Max(path.Grade, Math.Abs(span.y) / run);
				}
			}
			return path;
		}

		private void Follow(List<RouteStep> raw, int first, int last, RoutePath path, List<Vector3> free, ref PcgTerrainWork work)
		{
			int owner = raw[first].Owner;
			float from = raw[first].Along;
			float to = raw[last].Along;
			float step = Math.Max(_stepX, _stepZ);
			bool starts = first == 0;
			bool ends = last == raw.Count - 1;
			if (Math.Abs(to - from) < step && !(starts && ends))
			{
				from = to = starts ? from : ends ? to : (from + to) * 0.5f;
			}
			else if (Math.Abs(to - from) > step * 6)
			{
				float shift = Math.Sign(to - from) * step * 1.5f;
				from += starts ? 0 : shift;
				to -= ends ? 0 : shift;
			}
			free.Add(starts ? raw[first].Point : At(owner, from));
			Shape(free, path, ref work);
			free.Clear();
			var trunk = _routes[owner].Points;
			var arcs = _arcs[owner];
			float margin = _settings.Spacing * 0.25f;
			float low = Math.Min(from, to) + margin;
			float high = Math.Max(from, to) - margin;
			for (int i = 0; i < arcs.Length; i++)
			{
				int index = from <= to ? i : arcs.Length - 1 - i;
				if (arcs[index] > low && arcs[index] < high)
				{
					Add(path, trunk[index]);
				}
			}
			var exit = ends ? raw[last].Point : At(owner, to);
			Add(path, exit);
			free.Add(exit);
		}

		private void Shape(List<Vector3> raw, RoutePath path, ref PcgTerrainWork work)
		{
			float length = 0;
			for (int i = 1; i < raw.Count; i++)
			{
				length += Flat(raw[i] - raw[i - 1]);
			}
			if (length <= Contact)
			{
				Add(path, raw[raw.Count - 1]);
				return;
			}
			float step = Math.Min(_stepX, _stepZ) * 0.5f;
			var points = Resample(raw, step, ref work);
			for (int pass = 0; pass < 2 && _settings.Smoothing > 0; pass++)
			{
				points = Average(points, _settings.Smoothing, false, ref work);
			}
			points = Resample(points, step, ref work);
			for (int i = 1; i < points.Count - 1; i++)
			{
				var point = points[i];
				point.y = Height(point.x, point.z);
				points[i] = point;
			}
			if (_settings.Smoothing > 0)
			{
				points = Average(points, _settings.Smoothing, true, ref work);
			}
			points = Resample(points, _settings.Spacing, ref work);
			Limit(points, _settings.MaxGrade * 0.98f);
			foreach (var point in points)
			{
				Add(path, point);
			}
		}

		private static void Add(RoutePath path, Vector3 point)
		{
			if (path.Points.Count == 0 || Flat(point - path.Points[path.Points.Count - 1]) > 0.01f)
			{
				path.Points.Add(point);
			}
		}

		private Vector3 At(int route, float along)
		{
			var points = _routes[route].Points;
			var arcs = _arcs[route];
			int index = Array.BinarySearch(arcs, along);
			if (index >= 0)
			{
				return points[index];
			}
			index = Math.Clamp(~index, 1, arcs.Length - 1);
			return Vector3.Lerp(points[index - 1], points[index], (along - arcs[index - 1]) / (arcs[index] - arcs[index - 1]));
		}

		private float Project(int route, Vector3 point, out float distance)
		{
			var points = _routes[route].Points;
			var arcs = _arcs[route];
			float along = 0;
			distance = float.PositiveInfinity;
			for (int i = 1; i < arcs.Length; i++)
			{
				var span = points[i] - points[i - 1];
				var offset = point - points[i - 1];
				float length2 = span.x * span.x + span.z * span.z;
				float t = length2 > 0 ? Math.Clamp((offset.x * span.x + offset.z * span.z) / length2, 0, 1) : 0;
				float gap = Flat(offset - span * t);
				if (gap < distance)
				{
					distance = gap;
					along = Mathf.Lerp(arcs[i - 1], arcs[i], t);
				}
			}
			return along;
		}

		private static List<Vector3> Resample(List<Vector3> source, float step, ref PcgTerrainWork work)
		{
			var arcs = new float[source.Count];
			for (int i = 1; i < arcs.Length; i++)
			{
				arcs[i] = arcs[i - 1] + Flat(source[i] - source[i - 1]);
			}
			float length = arcs[arcs.Length - 1];
			int count = Math.Max(1, (int)MathF.Round(length / step));
			var result = new List<Vector3>(count + 1) { source[0] };
			int segment = 1;
			for (int i = 1; i < count; i++)
			{
				work.Step();
				float arc = length * i / count;
				while (segment < arcs.Length - 1 && arcs[segment] < arc)
				{
					segment++;
				}
				float span = arcs[segment] - arcs[segment - 1];
				float t = span > 0 ? (arc - arcs[segment - 1]) / span : 0;
				result.Add(Vector3.Lerp(source[segment - 1], source[segment], t));
			}
			result.Add(source[source.Count - 1]);
			return result;
		}

		private static List<Vector3> Average(List<Vector3> source, float reach, bool vertical, ref PcgTerrainWork work)
		{
			float length = 0;
			for (int i = 1; i < source.Count; i++)
			{
				length += Flat(source[i] - source[i - 1]);
			}
			if (source.Count < 3 || length <= 0)
			{
				return source;
			}
			int window = (int)MathF.Round(reach / (length / (source.Count - 1)));
			var sums = new double[source.Count + 1, 3];
			for (int i = 0; i < source.Count; i++)
			{
				for (int axis = 0; axis < 3; axis++)
				{
					sums[i + 1, axis] = sums[i, axis] + source[i][axis];
				}
			}
			var result = new List<Vector3>(source.Count);
			for (int i = 0; i < source.Count; i++)
			{
				work.Step();
				int half = Math.Min(window, Math.Min(i, source.Count - 1 - i));
				var point = source[i];
				for (int axis = 0; axis < 3; axis++)
				{
					if (vertical == (axis == 1))
					{
						point[axis] = (float)((sums[i + half + 1, axis] - sums[i - half, axis]) / (half * 2 + 1));
					}
				}
				result.Add(point);
			}
			return result;
		}

		private static void Limit(List<Vector3> points, float grade)
		{
			int count = points.Count;
			var arcs = new float[count];
			for (int i = 1; i < count; i++)
			{
				arcs[i] = arcs[i - 1] + Flat(points[i] - points[i - 1]);
			}
			float length = arcs[count - 1];
			float first = points[0].y;
			float last = points[count - 1].y;
			if (Math.Abs(last - first) >= grade * length)
			{
				for (int i = 1; i < count - 1; i++)
				{
					var point = points[i];
					point.y = length > 0 ? Mathf.Lerp(first, last, arcs[i] / length) : first;
					points[i] = point;
				}
				return;
			}
			var upper = new float[count];
			var lower = new float[count];
			for (int i = 0; i < count; i++)
			{
				upper[i] = lower[i] = points[i].y;
			}
			for (int i = 1; i < count; i++)
			{
				float rise = grade * (arcs[i] - arcs[i - 1]);
				upper[i] = Math.Min(upper[i], upper[i - 1] + rise);
				lower[i] = Math.Max(lower[i], lower[i - 1] - rise);
			}
			for (int i = count - 2; i >= 0; i--)
			{
				float rise = grade * (arcs[i + 1] - arcs[i]);
				upper[i] = Math.Min(upper[i], upper[i + 1] + rise);
				lower[i] = Math.Max(lower[i], lower[i + 1] - rise);
			}
			for (int i = 0; i < count; i++)
			{
				float before = grade * arcs[i];
				float after = grade * (length - arcs[i]);
				float floor = Math.Max(first - before, last - after);
				float ceiling = Math.Min(first + before, last + after);
				var point = points[i];
				point.y = Math.Clamp((upper[i] + lower[i]) * 0.5f, floor, ceiling);
				points[i] = point;
			}
		}

		private void Remember(RoutePath path, ref PcgTerrainWork work)
		{
			int route = _routes.Count;
			var arcs = new float[path.Points.Count];
			for (int i = 1; i < arcs.Length; i++)
			{
				arcs[i] = arcs[i - 1] + Flat(path.Points[i] - path.Points[i - 1]);
			}
			_routes.Add(path);
			_arcs.Add(arcs);
			float bed = Math.Max(_stepX, _stepZ);
			float verge = bed * Verge;
			for (int i = 1; i < arcs.Length; i++)
			{
				var a = path.Points[i - 1];
				var span = path.Points[i] - a;
				float start = arcs[i - 1];
				float length2 = span.x * span.x + span.z * span.z;
				Cover(new TerrainBrush(a, path.Points[i], verge, verge), 0, ref work, cell =>
				{
					var offset = new Vector3((float)(_x + cell % _columns * _stepX) - a.x, 0, (float)(_z + cell / _columns * _stepZ) - a.z);
					float t = length2 > 0 ? Math.Clamp((offset.x * span.x + offset.z * span.z) / length2, 0, 1) : 0;
					float distance = Flat(offset - span * t);
					if (float.IsPositiveInfinity(_near[cell]))
					{
						_cost[cell] = Math.Max(_cost[cell], Beside);
					}
					if (distance <= bed && (_owner[cell] < 0 || _owner[cell] == route && distance < _near[cell]))
					{
						_owner[cell] = route;
						_along[cell] = start + MathF.Sqrt(length2) * t;
						_cost[cell] = _settings.ReuseCost;
					}
					if (distance < _near[cell])
					{
						_near[cell] = distance;
						float height = a.y + span.y * t;
						float slack = Math.Max(0, distance - bed) * _settings.MaxGrade;
						_heights[cell] = Math.Clamp(_ground[cell], height - slack, height + slack);
					}
				});
			}
		}

		private void Cover(TerrainBrush brush, float pad, ref PcgTerrainWork work, Action<int> action)
		{
			float radius = Math.Max(brush.RadiusA, brush.RadiusB) + pad;
			int left = Math.Max(0, (int)Math.Ceiling((Math.Min(brush.A.x, brush.B.x) - radius - _x) / _stepX));
			int right = Math.Min(_columns - 1, (int)Math.Floor((Math.Max(brush.A.x, brush.B.x) + radius - _x) / _stepX));
			int bottom = Math.Max(0, (int)Math.Ceiling((Math.Min(brush.A.z, brush.B.z) - radius - _z) / _stepZ));
			int top = Math.Min(_rows - 1, (int)Math.Floor((Math.Max(brush.A.z, brush.B.z) + radius - _z) / _stepZ));
			var span = brush.B - brush.A;
			float length2 = span.x * span.x + span.z * span.z;
			for (int row = bottom; row <= top; row++)
			{
				float dz = (float)(_z + row * _stepZ - brush.A.z);
				for (int column = left; column <= right; column++)
				{
					work.Step();
					float dx = (float)(_x + column * _stepX - brush.A.x);
					float t = length2 > 0 ? Math.Clamp((dx * span.x + dz * span.z) / length2, 0, 1) : 0;
					float sx = dx - span.x * t;
					float sz = dz - span.z * t;
					float reach = brush.RadiusA + (brush.RadiusB - brush.RadiusA) * t + pad;
					if (sx * sx + sz * sz <= reach * reach)
					{
						action(row * _columns + column);
					}
				}
			}
		}

		private float Height(float x, float z)
		{
			float u = (float)Math.Clamp((x - _x) / _stepX, 0, _columns - 1);
			float v = (float)Math.Clamp((z - _z) / _stepZ, 0, _rows - 1);
			int column = Math.Min((int)u, _columns - 2);
			int row = Math.Min((int)v, _rows - 2);
			int cell = row * _columns + column;
			float bottom = Mathf.Lerp(_heights[cell], _heights[cell + 1], u - column);
			float top = Mathf.Lerp(_heights[cell + _columns], _heights[cell + _columns + 1], u - column);
			return Mathf.Lerp(bottom, top, v - row);
		}

		private int Cell(Vector3 point)
		{
			int column = (int)Math.Clamp(Math.Round((point.x - _x) / _stepX), 0, _columns - 1);
			int row = (int)Math.Clamp(Math.Round((point.z - _z) / _stepZ), 0, _rows - 1);
			return row * _columns + column;
		}

		private float Turn(int columnA, int rowA, int columnB, int rowB)
		{
			float ax = columnA * _stepX;
			float az = rowA * _stepZ;
			float bx = columnB * _stepX;
			float bz = rowB * _stepZ;
			float angle = MathF.Abs(MathF.Atan2(ax * bz - az * bx, ax * bx + az * bz));
			return angle > FreeTurn ? _settings.TurnCost * (angle - FreeTurn) / (MathF.PI - FreeTurn) : 0;
		}

		private float Run(int columns, int rows)
		{
			float dx = columns * _stepX;
			float dz = rows * _stepZ;
			return MathF.Sqrt(dx * dx + dz * dz);
		}

		private static float Flat(Vector3 span)
		{
			return MathF.Sqrt(span.x * span.x + span.z * span.z);
		}
	}
}
