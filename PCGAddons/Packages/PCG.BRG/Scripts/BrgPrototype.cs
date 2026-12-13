using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.BRG
{
	internal sealed class BrgPrototype
	{
		public readonly string Name;
		public readonly Mesh Mesh;
		public readonly Material Material;
		public readonly float4x4 LocalMatrix;
		public readonly float3 Center;
		public readonly float3 Extents;

		public BrgPrototype(GameObject prefab, int index)
		{
			if (prefab == null)
			{
				throw new InvalidOperationException($"BRG prototype {index} has no prefab.");
			}
			Name = prefab.name;
			var renderers = prefab.GetComponentsInChildren<Renderer>(true);
			if (renderers.Length != 1 || renderers[0] is not MeshRenderer renderer)
			{
				throw Invalid("expected exactly one MeshRenderer");
			}
			if (!renderer.enabled || renderer.forceRenderingOff)
			{
				throw Invalid("MeshRenderer is disabled");
			}
			var local = float4x4.identity;
			for (var current = renderer.transform; ; current = current.parent)
			{
				if (!current.gameObject.activeSelf)
				{
					throw Invalid($"inactive object '{current.name}'");
				}
				if (current == prefab.transform)
				{
					break;
				}
				local = math.mul(float4x4.TRS(current.localPosition, current.localRotation, current.localScale), local);
			}
			LocalMatrix = local;
			if (!renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)
			{
				throw Invalid("missing MeshFilter or mesh on the renderer");
			}
			Mesh = filter.sharedMesh;
			if (Mesh.subMeshCount != 1 || renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial == null)
			{
				throw Invalid("expected one submesh and one material");
			}
			Material = renderer.sharedMaterial;
			Center = Mesh.bounds.center;
			Extents = Mesh.bounds.extents;

			InvalidOperationException Invalid(string reason)
			{
				return new InvalidOperationException($"BRG prototype {index} '{Name}' is unsupported. {reason}.");
			}
		}
	}
}
