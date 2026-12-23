using System;

namespace PCG.Terrain
{
	internal sealed class RouteQueue
	{
		private int[] _cells = new int[1024];
		private float[] _keys = new float[1024];
		public int Count { get; private set; }

		public void Clear()
		{
			Count = 0;
		}

		public void Push(int cell, float key)
		{
			if (Count == _cells.Length)
			{
				Array.Resize(ref _cells, Count * 2);
				Array.Resize(ref _keys, Count * 2);
			}
			int child = Count++;
			while (child > 0)
			{
				int parent = (child - 1) >> 1;
				if (_keys[parent] <= key)
				{
					break;
				}
				_cells[child] = _cells[parent];
				_keys[child] = _keys[parent];
				child = parent;
			}
			_cells[child] = cell;
			_keys[child] = key;
		}

		public int Pop()
		{
			int result = _cells[0];
			int cell = _cells[--Count];
			float key = _keys[Count];
			int parent = 0;
			while (true)
			{
				int child = parent * 2 + 1;
				if (child >= Count)
				{
					break;
				}
				if (child + 1 < Count && _keys[child + 1] < _keys[child])
				{
					child++;
				}
				if (_keys[child] >= key)
				{
					break;
				}
				_cells[parent] = _cells[child];
				_keys[parent] = _keys[child];
				parent = child;
			}
			_cells[parent] = cell;
			_keys[parent] = key;
			return result;
		}
	}
}
