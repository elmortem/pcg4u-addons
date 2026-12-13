using System;
using System.Collections.Generic;
using System.Threading;
using Unity.Mathematics;

namespace PCG.Splines
{
	internal sealed class RouteObstacleIndex
	{
		private readonly RouteBox[] _boxes;
		private readonly int _start;
		private readonly int _end;
		private readonly double3 _min;
		private readonly double3 _max;
		private readonly RouteObstacleIndex _left;
		private readonly RouteObstacleIndex _right;

		public RouteObstacleIndex(RouteBox[] boxes, int start, int count, CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			_boxes = boxes;
			_start = start;
			_end = start + count;
			_min = new double3(double.PositiveInfinity);
			_max = new double3(double.NegativeInfinity);
			for (int i = start; i < _end; i++)
			{
				if ((i & 1023) == 0)
				{
					ct.ThrowIfCancellationRequested();
				}
				var bounds = boxes[i].HalfBounds;
				_min = math.min(_min, boxes[i].Center - bounds);
				_max = math.max(_max, boxes[i].Center + bounds);
			}
			if (count <= 8)
			{
				return;
			}

			var span = _max - _min;
			int axis = span.x >= span.y && span.x >= span.z ? 0 : span.y >= span.z ? 1 : 2;
			Array.Sort(boxes, start, count, Comparer<RouteBox>.Create((a, b) =>
			{
				int order = a.Center[axis].CompareTo(b.Center[axis]);
				return order != 0 ? order : a.Index.CompareTo(b.Index);
			}));
			int half = count / 2;
			_left = new RouteObstacleIndex(boxes, start, half, ct);
			_right = new RouteObstacleIndex(boxes, start + half, count - half, ct);
		}

		public double Gap(in RouteBox box, out int index, CancellationToken ct)
		{
			index = -1;
			double best = double.PositiveInfinity;
			var radius = box.HalfBounds;
			Search(box, box.Center - radius, box.Center + radius, ct, ref best, ref index);
			return best;
		}

		private void Search(in RouteBox box, double3 min, double3 max, CancellationToken ct, ref double best, ref int index)
		{
			ct.ThrowIfCancellationRequested();
			double separation = math.cmax(math.max(_min - max, min - _max));
			if (separation > math.max(0, best))
			{
				return;
			}
			if (_left != null)
			{
				bool leftFirst = math.distancesq(math.clamp(box.Center, _left._min, _left._max), box.Center)
					<= math.distancesq(math.clamp(box.Center, _right._min, _right._max), box.Center);
				(leftFirst ? _left : _right).Search(box, min, max, ct, ref best, ref index);
				(leftFirst ? _right : _left).Search(box, min, max, ct, ref best, ref index);
				return;
			}

			for (int i = _start; i < _end; i++)
			{
				double gap = box.Separation(_boxes[i]);
				if (gap < best || gap == best && _boxes[i].Index < index)
				{
					best = gap;
					index = _boxes[i].Index;
				}
			}
		}
	}
}
