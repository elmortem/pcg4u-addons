using System.Collections.Generic;
using PCG.Utilities;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.BRG
{
	internal static class BrgDependencies
	{
		public static int Hash(GameObject prefab, List<Object> objects = null)
		{
			if (prefab == null)
			{
				return 0;
			}
			int hash = Asset(prefab, objects);
			foreach (var group in prefab.GetComponentsInChildren<LODGroup>(true))
			{
				hash = Mix(hash, Asset(group, objects));
				hash = Mix(hash, group.enabled.GetHashCode());
				hash = Mix(hash, group.size.GetHashCode());
				hash = Mix(hash, group.localReferencePoint.GetHashCode());
				hash = Mix(hash, TransformHash(group.transform, prefab.transform, objects));
				var levels = group.GetLODs();
				hash = Mix(hash, levels.Length);
				foreach (var level in levels)
				{
					hash = Mix(hash, level.screenRelativeTransitionHeight.GetHashCode());
					hash = Mix(hash, level.renderers.Length);
					foreach (var renderer in level.renderers)
					{
						hash = Mix(hash, PcgObjectIdentity.Get(renderer));
					}
				}
			}
			foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
			{
				objects?.Add(renderer);
				hash = Mix(hash, PcgObjectIdentity.Get(renderer));
				hash = Mix(hash, renderer.enabled.GetHashCode());
				hash = Mix(hash, renderer.forceRenderingOff.GetHashCode());
				hash = Mix(hash, (int)renderer.shadowCastingMode);
				hash = Mix(hash, renderer.receiveShadows.GetHashCode());
				hash = Mix(hash, renderer.gameObject.layer);
				hash = Mix(hash, (int)renderer.renderingLayerMask);
				hash = Mix(hash, TransformHash(renderer.transform, prefab.transform, objects));
				if (renderer.TryGetComponent<MeshFilter>(out var filter))
				{
					objects?.Add(filter);
					var mesh = filter.sharedMesh;
					hash = Mix(hash, Asset(mesh, objects));
					if (mesh != null)
					{
						hash = Mix(hash, PcgContentVersion.Get(mesh));
						hash = Mix(hash, mesh.bounds.GetHashCode());
						hash = Mix(hash, mesh.subMeshCount);
						hash = Mix(hash, mesh.vertexCount);
						for (int i = 0; i < mesh.subMeshCount; i++)
						{
							hash = Mix(hash, (int)mesh.GetIndexCount(i));
							hash = Mix(hash, (int)mesh.GetTopology(i));
						}
					}
				}
				foreach (var material in renderer.sharedMaterials)
				{
					hash = Mix(hash, Asset(material, objects));
					if (material != null)
					{
						hash = Mix(hash, Asset(material.shader, objects));
					}
				}
			}
			return hash;
		}

		private static int TransformHash(Transform transform, Transform root, List<Object> objects)
		{
			int hash = 0;
			for (var current = transform; ; current = current.parent)
			{
				objects?.Add(current);
				objects?.Add(current.gameObject);
				hash = Mix(hash, PcgObjectIdentity.Get(current));
				hash = Mix(hash, current.gameObject.activeSelf.GetHashCode());
				if (current == root)
				{
					return hash;
				}
				hash = Mix(hash, current.localPosition.GetHashCode());
				hash = Mix(hash, current.localRotation.GetHashCode());
				hash = Mix(hash, current.localScale.GetHashCode());
			}
		}

		public static int Asset(Object asset, List<Object> objects = null)
		{
			if (asset == null)
			{
				return 0;
			}
			objects?.Add(asset);
			string path = AssetDatabase.GetAssetPath(asset);
			int hash = Mix(PcgObjectIdentity.Get(asset), EditorUtility.GetDirtyCount(asset));
			return string.IsNullOrEmpty(path) ? hash : Mix(hash, AssetDatabase.GetAssetDependencyHash(path).GetHashCode());
		}

		public static int Mix(int hash, int value) => unchecked((hash * 397) ^ value);
	}
}
