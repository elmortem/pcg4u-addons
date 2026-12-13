using System.Collections.Generic;
using PCG.Fast;
using PCG.Points;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace PCG.BRG
{
	internal sealed class BrgPreview
	{
		private static readonly List<PointData> UnitBox = new() { new PointData { Normal = math.up(), Scale = 1 } };
		private readonly Bounds _bounds;
		private readonly Vector3 _position;
		private readonly Quaternion _rotation;
		private readonly int _count;

		public BrgPreview(BrgBlock block)
		{
			_bounds = block.GetBounds();
			_position = block.Items[0].Position;
			_rotation = Quaternion.Euler(block.Items[0].Rotation);
			_count = block.Items.Length;
		}

		public BrgPreview(BrgSpatialBlock block)
		{
			_bounds = block.Bounds;
			_position = block.Items[0].Matrix.GetColumn(3);
			_rotation = block.Items[0].Matrix.rotation;
			_count = block.Items.Length;
		}

		public void Draw()
		{
			FastGizmos.DrawBoxes(this, UnitBox, 1, new Color(0.1f, 0.7f, 1f, 0.13f),
				Matrix4x4.TRS(_bounds.center, Quaternion.identity, _bounds.size));
			using var scope = new Handles.DrawingScope(Color.cyan);
			Handles.DrawWireCube(_bounds.center, _bounds.size);
			Handles.Label(_bounds.max, $"BRG · {_count}");
			float size = HandleUtility.GetHandleSize(_position) * 0.5f;
			Handles.color = Color.red;
			Handles.DrawLine(_position, _position + _rotation * Vector3.right * size);
			Handles.color = Color.green;
			Handles.DrawLine(_position, _position + _rotation * Vector3.up * size);
			Handles.color = Color.blue;
			Handles.DrawLine(_position, _position + _rotation * Vector3.forward * size);
		}
	}
}
