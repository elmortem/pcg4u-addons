using System.Collections.Generic;
using System.Threading;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.BRG
{
	internal sealed class BrgLodPreview
	{
		private const int MaxBoxes = 4096;
		private readonly BrgHierarchyData _batch;
		private readonly Bounds[] _partBounds;
		private readonly int _capacity;
		private readonly float4x4 _host;
		private readonly Dictionary<int2, (int block, int count)> _cells = new();
		private readonly Dictionary<int2, Bounds> _boxes = new();
		public int Blocks { get; private set; }
		public long Triangles { get; }

		public BrgLodPreview(BrgHierarchyData batch, Matrix4x4 host, int capacity)
		{
			_batch = batch;
			_host = host;
			_capacity = math.min(capacity, batch.MaxItems);
			_partBounds = new Bounds[batch.Parts.Length];
			for (int i = 0; i < batch.Parts.Length; i++)
			{
				var part = batch.Parts[i];
				_partBounds[i] = part.Mesh.bounds;
				Triangles += (long)part.Triangles * batch.Points.Count;
			}
		}

		public void Build(CancellationToken ct)
		{
			var points = _batch.Points;
			for (int i = 0; i < points.Count; i++)
			{
				ct.ThrowIfCancellationRequested();
				var p = points[i];
				var world = math.mul(_host, float4x4.TRS(p.Position, p.Rotation, points.GetScale3(i)));
				var key = (int2)math.floor((double2)world.c3.xz / _batch.CellSize);
				if (!_cells.TryGetValue(key, out var cell) || cell.count >= _capacity)
				{
					cell = (Blocks++, 0);
				}
				_cells[key] = (cell.block, cell.count + 1);
				if (cell.block >= MaxBoxes)
				{
					continue;
				}
				for (int j = 0; j < _batch.Parts.Length; j++)
				{
					var part = _batch.Parts[j];
					var boxKey = new int2(cell.block, part.Lod);
					var m = math.mul(world, (float4x4)part.LocalMatrix);
					float3 e = _partBounds[j].extents;
					var half = math.abs(m.c0.xyz) * e.x + math.abs(m.c1.xyz) * e.y + math.abs(m.c2.xyz) * e.z;
					var bounds = new Bounds(math.transform(m, _partBounds[j].center), half * 2);
					if (_boxes.TryGetValue(boxKey, out var previous))
					{
						bounds.Encapsulate(previous);
					}
					_boxes[boxKey] = bounds;
				}
			}
			_cells.Clear();
		}

		public void Draw()
		{
			foreach (var box in _boxes)
			{
				Gizmos.color = Color.HSVToRGB(math.frac(0.5f + box.Key.y * 0.29f), 0.8f, 1f);
				Gizmos.DrawWireCube(box.Value.center, box.Value.size);
			}
		}
	}
}
