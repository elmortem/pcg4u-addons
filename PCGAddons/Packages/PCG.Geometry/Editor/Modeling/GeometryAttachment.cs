using System;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class GeometryAttachment
	{
		public static GeometryMesh Build(GeometryMesh source, PcgPointCloud points, Vector3 pivot, string pointId,
			string faceId, GeometryWork work)
		{
			if (source == null || source.Count == 0 || points == null || points.Count == 0)
			{
				return new GeometryMesh();
			}
			work.Step();
			GeometryWork.CheckSize((long)source.Vertices.Length * points.Count, (long)source.Count * points.Count);
			bool writeId = !string.IsNullOrWhiteSpace(faceId);
			bool readId = writeId && !string.IsNullOrWhiteSpace(pointId);
			if (writeId && source.Attributes.HasColumn(faceId))
			{
				throw new ArgumentException($"Face attribute '{faceId}' already exists. Set a new name or leave Face ID empty.");
			}
			var ids = readId ? points.Attributes.GetColumn<int>(pointId) : null;
			if (readId && ids == null)
			{
				throw new ArgumentException($"Point ID needs an integer point attribute named '{pointId}'.");
			}
			var scale3 = points.Attributes.GetColumn<float3>(PcgPointAttributes.Scale3);
			var result = new GeometryMesh
			{
				Vertices = new Vector3[source.Vertices.Length * points.Count],
				Uvs = new Vector2[source.Vertices.Length * points.Count],
				Triangles = new int[source.Triangles.Length * points.Count]
			};
			var rows = new int[result.Count];
			for (int i = 0; i < points.Count; i++)
			{
				work.Step();
				var point = points[i];
				var scale = (scale3 == null ? new float3(1f) : scale3.Values[i]) * point.Scale;
				if (!math.all(math.isfinite(scale)) || math.any(scale == 0) || !math.isfinite(point.Angle)
					|| !math.isfinite(math.lengthsq(point.Normal)) || math.lengthsq(point.Normal) <= 1e-10f)
				{
					throw new ArgumentException($"Attachment {i} needs a nonzero normal and scale and a finite angle.");
				}
				bool reverse = scale.x < 0f ^ scale.y < 0f ^ scale.z < 0f;
				var rotation = point.Rotation;
				int first = i * source.Vertices.Length;
				for (int j = 0; j < source.Vertices.Length; j++)
				{
					work.Step();
					float3 local = source.Vertices[j] - pivot;
					var p = point.Position + math.mul(rotation, local * scale);
					if (!math.all(math.isfinite(p)))
					{
						throw new ArgumentException("An attachment produced a non-finite vertex.");
					}
					result.Vertices[first + j] = p;
					result.Uvs[first + j] = source.Uvs[j];
				}
				for (int face = 0; face < source.Count; face++)
				{
					work.Step();
					int row = i * source.Count + face;
					rows[row] = face;
					result.Triangles[row * 3] = first + source.Triangles[face * 3];
					result.Triangles[row * 3 + 1] = first + source.Triangles[face * 3 + (reverse ? 2 : 1)];
					result.Triangles[row * 3 + 2] = first + source.Triangles[face * 3 + (reverse ? 1 : 2)];
				}
			}
			result.Attributes.AppendRows(source.Attributes, rows);
			if (writeId)
			{
				var output = result.Attributes.EnsureColumn<int>(faceId).Values;
				for (int i = 0; i < result.Count; i++)
				{
					work.Step();
					int point = i / source.Count;
					output[i] = readId ? ids.Values[point] : point;
				}
			}
			return result;
		}
	}
}
