using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.Geometry.Examples
{
	internal sealed class WheelAnimation
	{
		private readonly Mesh _complete;
		private readonly Mesh _chassis;
		private readonly Mesh[] _wheels = new Mesh[4];
		private readonly Vector3[] _centers = new Vector3[4];
		private readonly Material[] _materials;
		private readonly float _radius;
		private readonly float _wheelbase;
		private readonly Transform[,] _parts;
		private readonly MeshFilter[] _owners;
		private readonly int[] _nearest;
		private readonly float[] _range;
		private int _count;

		public WheelAnimation(Mesh complete, Vector3 center, int[] submeshes, Material[] materials, int capacity)
		{
			_complete = complete;
			_radius = center.y;
			_wheelbase = center.z * 2;
			_nearest = new int[capacity];
			_range = new float[capacity];
			_owners = new MeshFilter[capacity];
			_parts = new Transform[capacity, 4];
			_materials = materials;
			_chassis = Object.Instantiate(complete);
			var points = complete.vertices;
			var uv = complete.uv;
			var normals = complete.normals;
			var tangents = complete.tangents;
			var triangles = new int[submeshes.Length][];
			for (int s = 0; s < submeshes.Length; s++)
			{
				triangles[s] = complete.GetTriangles(submeshes[s]);
				_chassis.SetTriangles(Array.Empty<int>(), submeshes[s], false);
			}
			for (int w = 0; w < 4; w++)
			{
				var pivot = new Vector3((w % 2 == 0 ? -1 : 1) * center.x, center.y, w < 2 ? center.z : -center.z);
				_centers[w] = pivot;
				var remap = new Dictionary<int, int>();
				var vertices = new List<Vector3>();
				var tex = new List<Vector2>();
				var normal = new List<Vector3>();
				var tangent = new List<Vector4>();
				var indices = new List<int>[triangles.Length];
				for (int s = 0; s < triangles.Length; s++)
				{
					var raw = triangles[s];
					indices[s] = new List<int>();
					for (int i = 0; i < raw.Length; i += 3)
					{
						Vector3 p = points[raw[i]];
						if (p.x * pivot.x < 0 || p.z * pivot.z < 0)
						{
							continue;
						}
						for (int corner = 0; corner < 3; corner++)
						{
							int j = raw[i + corner];
							if (!remap.TryGetValue(j, out int local))
							{
								local = vertices.Count;
								remap.Add(j, local);
								vertices.Add(points[j] - pivot);
								normal.Add(normals[j]);
								tex.Add(uv[j]);
								tangent.Add(tangents[j]);
							}
							indices[s].Add(local);
						}
					}
				}
				var wheel = new Mesh { name = complete.name + " wheel", indexFormat = complete.indexFormat };
				wheel.SetVertices(vertices);
				wheel.SetNormals(normal);
				wheel.SetTangents(tangent);
				wheel.SetUVs(0, tex);
				wheel.subMeshCount = indices.Length;
				for (int s = 0; s < indices.Length; s++)
				{
					wheel.SetTriangles(indices[s], s, false);
				}
				wheel.RecalculateBounds();
				_wheels[w] = wheel;
			}
		}

		public void BeginFrame()
		{
			_count = 0;
		}

		public void Consider(int index, float squaredDistance)
		{
			if (squaredDistance > 48 * 48)
			{
				return;
			}
			int slot = _count;
			while (slot > 0 && squaredDistance < _range[slot - 1])
			{
				if (slot < _nearest.Length)
				{
					_nearest[slot] = _nearest[slot - 1];
					_range[slot] = _range[slot - 1];
				}
				slot--;
			}
			if (slot < _nearest.Length)
			{
				_nearest[slot] = index;
				_range[slot] = squaredDistance;
				_count = Mathf.Min(_count + 1, _nearest.Length);
			}
		}

		public void Pose(TravelItem[] items, TravelPath[] paths, float[] progress)
		{
			for (int i = 0; i < _owners.Length; i++)
			{
				MeshFilter owner = i < _count ? items[_nearest[i]].Filter : null;
				if (_owners[i] != owner && _owners[i])
				{
					_owners[i].sharedMesh = _complete;
				}
			}
			for (int i = 0; i < _owners.Length; i++)
			{
				if (i >= _count)
				{
					if (_owners[i])
					{
						for (int w = 0; w < 4; w++)
						{
							_parts[i, w].gameObject.SetActive(false);
						}
					}
					_owners[i] = null;
					continue;
				}
				int index = _nearest[i];
				var item = items[index];
				bool changed = item.Filter != _owners[i];
				if (changed)
				{
					_owners[i] = item.Filter;
					item.Filter.sharedMesh = _chassis;
				}
				float d = progress[index];
				var path = paths[item.Path];
				path.Evaluate(item.Start + d + _wheelbase, out _, out var forward);
				float steer = Mathf.Clamp(Vector3.SignedAngle(item.Target.localRotation * Vector3.forward, forward * Vector3.forward, Vector3.up), -36, 36);
				float spin = Mathf.Repeat(d / (_radius * item.Target.localScale.y), 2 * Mathf.PI) * Mathf.Rad2Deg;
				for (int w = 0; w < 4; w++)
				{
					if (!_parts[i, w])
					{
						var part = new GameObject(_wheels[w].name) { layer = item.Target.gameObject.layer };
						part.AddComponent<MeshFilter>().sharedMesh = _wheels[w];
						part.AddComponent<MeshRenderer>().sharedMaterials = _materials;
						_parts[i, w] = part.transform;
					}
					var wheel = _parts[i, w];
					if (changed)
					{
						wheel.SetParent(item.Target, false);
						wheel.localPosition = _centers[w];
						wheel.gameObject.SetActive(true);
					}
					wheel.localRotation = Quaternion.Euler(spin, w < 2 ? steer : 0, 0);
				}
			}
		}

		public void Dispose()
		{
			for (int i = 0; i < _owners.Length; i++)
			{
				if (_owners[i])
				{
					_owners[i].sharedMesh = _complete;
				}
				for (int w = 0; w < 4; w++)
				{
					if (_parts[i, w])
					{
						Object.Destroy(_parts[i, w].gameObject);
					}
				}
			}
			Object.Destroy(_chassis);
			foreach (var mesh in _wheels)
			{
				Object.Destroy(mesh);
			}
		}
	}
}
