using System;
using UnityEngine;

namespace PCG.Geometry
{
	internal static class GeometryPreview
	{
		private static readonly Vector3[] Lines = new Vector3[6144];

		public static void Draw(GeometryMesh mesh, Color color)
		{
			var previous = Gizmos.color;
			var matrix = Gizmos.matrix;
			try
			{
				Gizmos.color = color;
				Gizmos.matrix = Matrix4x4.identity;
				int length = 0;
				int stride = Math.Max(1, (int)Math.Ceiling((double)mesh.Count / Math.Max(1, PCG.MaxGeneratePoints)));
				for (int i = 0; i < mesh.Triangles.Length; i += stride * 3)
				{
					var a = mesh.Vertices[mesh.Triangles[i]];
					var b = mesh.Vertices[mesh.Triangles[i + 1]];
					var c = mesh.Vertices[mesh.Triangles[i + 2]];
					Lines[length++] = a;
					Lines[length++] = b;
					Lines[length++] = b;
					Lines[length++] = c;
					Lines[length++] = c;
					Lines[length++] = a;
					if (length == Lines.Length)
					{
						Gizmos.DrawLineList(Lines);
						length = 0;
					}
				}
				if (length > 0)
				{
					Gizmos.DrawLineList(Lines.AsSpan(0, length));
				}
			}
			finally
			{
				Gizmos.matrix = matrix;
				Gizmos.color = previous;
			}
		}

		public static void Draw(GeometrySection section, Color color)
		{
			var previous = Gizmos.color;
			var matrix = Gizmos.matrix;
			try
			{
				Gizmos.color = color;
				Gizmos.matrix = Matrix4x4.Translate(new Vector3(0f, 0f, section.Station));
				int edges = section.Closed ? section.Count : section.Count - 1;
				for (int i = 0; i < edges; i++)
				{
					Gizmos.DrawLine(section.Points[i], section.Points[(i + 1) % section.Count]);
				}
			}
			finally
			{
				Gizmos.matrix = matrix;
				Gizmos.color = previous;
			}
		}
	}
}
