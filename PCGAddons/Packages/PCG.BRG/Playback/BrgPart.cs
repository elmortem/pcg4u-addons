using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace BRG
{
	[Serializable]
	public sealed class BrgPart
	{
		public Mesh Mesh;
		public Material Material;
		public int Submesh;
		public Matrix4x4 LocalMatrix = Matrix4x4.identity;
		public int Lod;
		public float MinHeight;
		public float MaxHeight = float.MaxValue;
		public ShadowCastingMode Shadows = ShadowCastingMode.On;
		public bool ReceiveShadows = true;
		public int Layer;
		public uint RenderingLayers = uint.MaxValue;
		public int Triangles;
	}
}
