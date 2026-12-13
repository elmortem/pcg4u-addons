using System.Threading;
using Unity.Mathematics;

namespace PCG.Splines
{
	internal sealed class RouteSweep
	{
		private const double ContactTolerance = 1e-7;
		private readonly RouteProfile _profile;
		private readonly RouteObstacleIndex _obstacles;
		private readonly RouteInspection _result;
		private readonly CancellationToken _ct;
		private readonly double _arm;
		private int _budget = 262144;

		public RouteSweep(RouteProfile profile, RouteObstacleIndex obstacles, RouteInspection result, CancellationToken ct)
		{
			_profile = profile;
			_obstacles = obstacles;
			_result = result;
			_ct = ct;
			_arm = math.length(profile.Extents + math.abs(profile.Pivot));
		}

		public void Check()
		{
			double distance = 0;
			var arcs = _result.Arcs;
			for (int i = 0; i < arcs.Length && _budget >= 0; i++)
			{
				_ct.ThrowIfCancellationRequested();
				var arc = arcs[i];
				if (arc.UpperLength == 0)
				{
					_result.Observe(_profile.Pose(arc.A, default), distance, double.PositiveInfinity, -1, "Unresolved");
					continue;
				}
				if (i > 0)
				{
					Join(arc.A, arcs[i - 1].EndDirection, arc.StartDirection, distance);
				}
				distance += Inspect(arc, distance, 0);
			}
			if (_result.Closed && arcs.Length > 0 && _budget >= 0)
			{
				Join(arcs[0].A, arcs[arcs.Length - 1].EndDirection, arcs[0].StartDirection, distance);
			}
		}

		private double Inspect(RouteArc arc, double distance, int depth)
		{
			_ct.ThrowIfCancellationRequested();
			arc.Divide(out var left, out var right);
			var tangent = left.EndDirection;
			double angle = arc.RotationBound(tangent);
			double length = left.Length + right.Length;
			double middle = distance + left.Length;
			var pose = _profile.Pose(left.D, tangent);
			if (--_budget < 0 || depth >= 28 || math.lengthsq(tangent.xz) == 0)
			{
				string failure = _profile.Grade > 0 && tangent.y != 0 ? "Grade" : "Unresolved";
				_result.Observe(pose, middle, double.PositiveInfinity, -1, failure);
				return length;
			}

			if (arc.UpperLength <= _profile.Step && 2 * angle <= _profile.Turn)
			{
				double translation = math.max(math.max(math.distance(left.D, arc.A), math.distance(left.D, arc.B)),
					math.max(math.distance(left.D, arc.C), math.distance(left.D, arc.D)));
				double travel = translation + angle * _arm;
				double gap = _obstacles.Gap(pose, out int obstacle, _ct);
				string reason = Classify(gap, tangent, left.Radius(true));
				bool resolved = gap > travel + ContactTolerance && arc.Certified(_profile, tangent);
				if (resolved || reason != "Clear" || travel <= _profile.Precision)
				{
					Sample(arc.A, arc.StartDirection, arc.Radius(false), distance);
					_result.Observe(pose, middle, gap, obstacle, !resolved && reason == "Clear" ? "Unresolved" : reason);
					Sample(arc.D, arc.EndDirection, arc.Radius(true), distance + length);
					return length;
				}
			}

			double first = Inspect(left, distance, depth + 1);
			if (_budget >= 0 && left.C.Equals(left.D))
			{
				Join(left.D, left.EndDirection, right.StartDirection, distance + first);
			}
			return first + (_budget < 0 ? right.Length : Inspect(right, distance + first, depth + 1));
		}

		private string Classify(double gap, double3 tangent, double radius)
		{
			if (gap <= ContactTolerance)
			{
				return "Contact";
			}
			if (_profile.Grade > 0 && math.abs(tangent.y) > _profile.Grade * math.length(tangent.xz))
			{
				return "Grade";
			}
			return radius < _profile.Radius ? "Radius" : "Clear";
		}

		private void Sample(double3 point, double3 tangent, double radius, double distance)
		{
			var pose = _profile.Pose(point, tangent);
			double gap = _obstacles.Gap(pose, out int obstacle, _ct);
			_result.Observe(pose, distance, gap, obstacle, Classify(gap, tangent, radius));
		}

		private void Join(double3 position, double3 incoming, double3 outgoing, double distance)
		{
			double yaw = math.atan2(incoming.x, incoming.z);
			double pitch = math.atan2(incoming.y, math.length(incoming.xz));
			double delta = math.atan2(outgoing.x, outgoing.z) - yaw;
			double turn = math.atan2(math.sin(delta), math.cos(delta));
			double climb = math.atan2(outgoing.y, math.length(outgoing.xz)) - pitch;
			if (_profile.Radius > 0 && math.abs(turn) > 1e-6)
			{
				Sample(position, incoming, 0, distance);
			}
			if (math.abs(turn) + math.abs(climb) > 1e-10)
			{
				Rotate(position, distance, new double2(yaw, pitch), new double2(turn, climb), 0);
			}
		}

		private void Rotate(double3 position, double distance, double2 start, double2 delta, int depth)
		{
			_ct.ThrowIfCancellationRequested();
			var half = delta * 0.5;
			var mid = start + half;
			var direction = new double3(math.sin(mid.x) * math.cos(mid.y), math.sin(mid.y), math.cos(mid.x) * math.cos(mid.y));
			var pose = _profile.Pose(position, direction);
			double angle = math.csum(math.abs(delta));
			double travel = angle * _arm * 0.5;
			double gap = _obstacles.Gap(pose, out int obstacle, _ct);
			bool limited = --_budget < 0 || depth >= 28;
			bool resolved = gap > travel + ContactTolerance && angle <= _profile.Turn;
			if (limited || resolved || angle <= _profile.Turn && (gap <= ContactTolerance || travel <= _profile.Precision))
			{
				string reason = resolved ? "Clear" : gap <= ContactTolerance ? "Contact" : "Unresolved";
				_result.Observe(pose, distance, gap, obstacle, reason);
				return;
			}
			Rotate(position, distance, start, half, depth + 1);
			if (_budget >= 0)
			{
				Rotate(position, distance, mid, half, depth + 1);
			}
		}
	}
}
