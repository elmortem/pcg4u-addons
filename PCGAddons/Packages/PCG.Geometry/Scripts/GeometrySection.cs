using System;
using PCG.Attributes;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class GeometrySection : IPcgAttributeData, IPcgContentHash
	{
		public float Station;
		public Vector2[] Points = Array.Empty<Vector2>();
		public bool Closed;

		public PcgAttributeSet Attributes { get; } = new();
		public int Count => Points.Length;

		public int GetContentHash()
		{
			unchecked
			{
				int hash = Station.GetHashCode() * 397 ^ Closed.GetHashCode();
				foreach (var p in Points)
				{
					hash = hash * 397 ^ p.GetHashCode();
				}
				return hash * 397 ^ Attributes.GetContentHash();
			}
		}
	}
}
