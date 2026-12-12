using System;
using PCG.Attributes;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class GeometryMesh : IPcgAttributeData, IPcgContentHash
	{
		public const string Surface = "surface";

		public Vector3[] Vertices = Array.Empty<Vector3>();
		public Vector2[] Uvs = Array.Empty<Vector2>();
		public int[] Triangles = Array.Empty<int>();

		public PcgAttributeSet Attributes { get; } = new();
		public int Count => Triangles.Length / 3;

		public int GetContentHash()
		{
			unchecked
			{
				int hash = Attributes.GetContentHash();
				foreach (var vertex in Vertices)
				{
					hash = hash * 397 ^ vertex.GetHashCode();
				}
				foreach (var uv in Uvs)
				{
					hash = hash * 397 ^ uv.GetHashCode();
				}
				foreach (int index in Triangles)
				{
					hash = hash * 397 ^ index;
				}
				return hash;
			}
		}
	}
}
