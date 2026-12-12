using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Geometry;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Grammar
{
	public sealed class GrammarRoofMesh
	{
		private readonly List<Vector3> _vertices = new();
		private readonly List<Vector2> _uvs = new();
		private readonly List<int> _triangles = new();
		private readonly GeometryMesh _mesh = new();
		private readonly List<double3> _outline = new();
		private readonly List<(double Along, double3 Point)> _cuts = new();

		public void Append(GrammarSkeleton skeleton, int region, float height, float slope, float thickness,
			float uvScale, bool closeGables, CancellationToken ct = default)
		{
			if (!float.IsFinite(height) || !(slope > 0 && slope < 90) || !float.IsFinite(thickness)
				|| thickness < 0 || !(uvScale > 0) || !float.IsFinite(uvScale))
			{
				throw new ArgumentException("Use a finite height, slope in (0, 90), non-negative thickness and positive UV scale.");
			}
			double rise = Math.Tan(slope * Math.PI / 180);
			var drop = new double3(0, thickness, 0);
			var events = new Dictionary<double, List<double3>>();
			foreach (var face in skeleton.Patches)
			{
				AddEvent(face.A);
				AddEvent(face.B);
				AddEvent(face.C);
				AddEvent(face.D);
			}
			foreach (var face in skeleton.Patches)
			{
				ct.ThrowIfCancellationRequested();
				if (face.Gable && !closeGables)
				{
					continue;
				}
				_outline.Clear();
				Rail(face.A, face.B, events[face.A.y]);
				Rail(face.C, face.D, events[face.C.y]);
				var along = math.normalize(face.B - face.A);
				var inward = new double3(-along.z, 0, along.x);
				var upSlope = face.Gable ? new double3(0, 1, 0) : math.normalize(inward + new double3(0, rise, 0));
				var normal = math.cross(upSlope, along);
				var center = World((face.A + face.B + face.C + face.D) * 0.25);
				var anchor = World(face.A) - along * math.dot(World(face.A), along) - upSlope * (face.A.y * Math.Sqrt(1 + rise * rise));
				for (int i = 0; i < _outline.Count; i++)
				{
					var a = World(_outline[i]);
					var b = World(_outline[(i + 1) % _outline.Count]);
					if (face.Gable)
					{
						Triangle(center - drop, a - drop, b - drop, normal, along, upSlope, anchor, uvScale, region, face.Edge, GeometrySurface.Cap);
						continue;
					}
					Triangle(center, a, b, normal, along, upSlope, anchor, uvScale, region, face.Edge, GeometrySurface.Side);
					if (thickness > 0)
					{
						Triangle(center - drop, a - drop, b - drop, -normal, along, upSlope, anchor, uvScale, region, face.Edge, GeometrySurface.Interior);
					}
				}
			}
			if (thickness <= 0)
			{
				return;
			}
			foreach (var arc in skeleton.Arcs)
			{
				ct.ThrowIfCancellationRequested();
				if (arc.Role != GrammarArcRole.Eave && arc.Role != GrammarArcRole.Gable)
				{
					continue;
				}
				var a = World(arc.A);
				var b = World(arc.B);
				var along = math.normalize(b - a);
				var vertical = new double3(0, 1, 0);
				var normal = math.cross(vertical, along);
				Triangle(a, b, b - drop, normal, along, vertical, a, uvScale, region, arc.Edge, GeometrySurface.Bevel);
				Triangle(a, b - drop, a - drop, normal, along, vertical, a, uvScale, region, arc.Edge, GeometrySurface.Bevel);
			}

			double3 World(double3 source)
			{
				return new double3(source.x, height + source.y * rise, source.z);
			}

			void AddEvent(double3 point)
			{
				if (!events.TryGetValue(point.y, out var row))
				{
					row = new List<double3>();
					events.Add(point.y, row);
				}
				row.Add(point);
			}
		}

		private void Rail(double3 a, double3 b, List<double3> events)
		{
			_outline.Add(a);
			var delta = b - a;
			double length = math.length(delta);
			if (length < 1e-8)
			{
				return;
			}
			delta /= length;
			_cuts.Clear();
			foreach (var p in events)
			{
				double distance = math.dot(p - a, delta);
				if (distance > 1e-8 && distance < length - 1e-8 && math.lengthsq(math.cross(p - a, delta)) < 1e-16)
				{
					_cuts.Add((distance, p));
				}
			}
			_cuts.Sort((x, y) => x.Along.CompareTo(y.Along));
			double previous = 0;
			foreach (var cut in _cuts)
			{
				if (cut.Along - previous > 1e-8)
				{
					_outline.Add(cut.Point);
					previous = cut.Along;
				}
			}
			_outline.Add(b);
		}

		private void Triangle(double3 a, double3 b, double3 c, double3 normal, double3 u, double3 v,
			double3 origin, float scale, int region, int edge, GeometrySurface surface)
		{
			var p = (float3)a;
			var q = (float3)b;
			var r = (float3)c;
			var cross = math.cross(q - p, r - p);
			if (math.lengthsq(cross) <= 1e-20f)
			{
				return;
			}
			int row = _mesh.Attributes.AddRow();
			_mesh.Attributes.Set(GeometryMesh.Surface, row, (int)surface);
			_mesh.Attributes.Set("regionIndex", row, region);
			_mesh.Attributes.Set("edgeIndex", row, edge);
			bool reverse = math.dot((double3)cross, normal) < 0;
			Add(a);
			Add(reverse ? c : b);
			Add(reverse ? b : c);

			void Add(double3 point)
			{
				_triangles.Add(_vertices.Count);
				_vertices.Add((float3)point);
				var local = point - origin;
				_uvs.Add(new Vector2((float)math.dot(local, u) * scale, (float)math.dot(local, v) * scale));
			}
		}

		public GeometryMesh Finish()
		{
			_mesh.Vertices = _vertices.ToArray();
			_mesh.Triangles = _triangles.ToArray();
			_mesh.Uvs = _uvs.ToArray();
			return _mesh;
		}
	}
}
