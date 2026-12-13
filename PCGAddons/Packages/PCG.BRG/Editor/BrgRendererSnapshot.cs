using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using BrgPart = global::BRG.BrgPart;

namespace PCG.BRG
{
	internal static class BrgRendererSnapshot
	{
		public static void Capture(BrgHierarchyData batch, BrgPrototypeMode mode, BrgShadowMode shadows, string address, CancellationToken ct)
		{
			var root = batch.Prefab.transform;
			string prefix = $"{address} BRG '{root.name}'";
			var parts = new List<BrgPart>();
			var renderers = root.GetComponentsInChildren<Renderer>(true);
			bool single = mode == BrgPrototypeMode.SingleMesh;
			if (single && renderers.Length != 1)
			{
				throw new InvalidOperationException($"{prefix} needs one renderer. Select Renderer Hierarchy for several parts.");
			}
			LODGroup group = null;
			if (!single)
			{
				foreach (var candidate in root.GetComponentsInChildren<LODGroup>(true))
				{
					if (!candidate.enabled || !Active(candidate.transform, root))
					{
						continue;
					}
					if (group != null)
					{
						throw new InvalidOperationException($"{prefix} has multiple active LOD groups. Split '{group.name}' and '{candidate.name}' into separate prototypes.");
					}
					group = candidate;
				}
			}
			var assigned = new HashSet<Renderer>();
			if (group != null)
			{
				batch.LodLocalMatrix = Local(group.transform, root);
				batch.LodCenter = group.localReferencePoint;
				batch.LodSize = group.size;
				if (!float.IsFinite(batch.LodSize) || batch.LodSize <= 0)
				{
					throw new InvalidOperationException($"{prefix} needs a positive LOD group size.");
				}
				var levels = group.GetLODs();
				float upper = float.MaxValue;
				for (int i = 0; i < levels.Length; i++)
				{
					ct.ThrowIfCancellationRequested();
					float lower = levels[i].screenRelativeTransitionHeight;
					if (!float.IsFinite(lower) || lower < 0 || lower > 1 || lower >= upper)
					{
						throw new InvalidOperationException($"{prefix} LOD {i} has an invalid screen height. Set descending thresholds from 1 to 0.");
					}
					var used = new HashSet<Renderer>();
					foreach (var renderer in levels[i].renderers)
					{
						if (renderer == null || !renderer.transform.IsChildOf(root))
						{
							throw new InvalidOperationException($"{prefix} LOD {i} requires a renderer from the same prefab.");
						}
						if (!used.Add(renderer))
						{
							throw new InvalidOperationException($"{prefix} LOD {i} lists renderer '{renderer.name}' twice.");
						}
						assigned.Add(renderer);
						Add(renderer, i, lower, upper);
					}
					upper = lower;
				}
			}
			foreach (var renderer in renderers)
			{
				if (!assigned.Contains(renderer))
				{
					Add(renderer, 0, 0, float.MaxValue);
				}
			}
			if (parts.Count == 0)
			{
				throw new InvalidOperationException($"{prefix} has no active mesh parts.");
			}
			batch.Parts = parts.ToArray();

			void Add(Renderer renderer, int lod, float minimum, float maximum)
			{
				ct.ThrowIfCancellationRequested();
				if (!renderer.enabled || renderer.forceRenderingOff || !Active(renderer.transform, root))
				{
					return;
				}
				string part = $"{prefix}, LOD {lod}, renderer '{renderer.name}'";
				if (renderer is not MeshRenderer)
				{
					throw new InvalidOperationException($"{part} uses {renderer.GetType().Name}. Use a static MeshRenderer.");
				}
				if (!renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)
				{
					throw new InvalidOperationException($"{part} has no MeshFilter or mesh.");
				}
				var mesh = filter.sharedMesh;
				var materials = renderer.sharedMaterials;
				if (materials.Length != mesh.subMeshCount || materials.Length == 0 || single && materials.Length > 1)
				{
					throw new InvalidOperationException($"{part} has {mesh.subMeshCount} submeshes and {materials.Length} materials. " +
						(single ? "Single Mesh requires one of each." : "Assign one material per submesh."));
				}
				var local = Local(renderer.transform, root);
				for (int slot = 0; slot < materials.Length; slot++)
				{
					var material = materials[slot];
					string label = $"{part}, submesh {slot}";
					if (mesh.GetTopology(slot) != MeshTopology.Triangles || mesh.GetIndexCount(slot) == 0)
					{
						throw new InvalidOperationException($"{label} requires triangles.");
					}
					CheckShader(material, label);
					parts.Add(new BrgPart
					{
						Mesh = mesh, Material = material, Submesh = slot, LocalMatrix = local,
						Lod = lod, MinHeight = minimum, MaxHeight = maximum,
						Shadows = shadows == BrgShadowMode.UseRenderer ? renderer.shadowCastingMode : ShadowCastingMode.Off,
						ReceiveShadows = shadows == BrgShadowMode.UseRenderer && renderer.receiveShadows,
						Layer = renderer.gameObject.layer, RenderingLayers = renderer.renderingLayerMask,
						Triangles = (int)(mesh.GetIndexCount(slot) / 3)
					});
				}
			}
		}

		private static bool Active(Transform part, Transform root)
		{
			while (part.gameObject.activeSelf)
			{
				if (part == root)
				{
					return true;
				}
				part = part.parent;
			}
			return false;
		}

		private static Matrix4x4 Local(Transform part, Transform root)
		{
			var matrix = Matrix4x4.identity;
			for (; part != root; part = part.parent)
			{
				matrix = Matrix4x4.TRS(part.localPosition, part.localRotation, part.localScale) * matrix;
			}
			return matrix;
		}

		private static void CheckShader(Material material, string label)
		{
			if (material == null || material.shader == null)
			{
				throw new InvalidOperationException($"{label} has no material or shader.");
			}
			var pipeline = GraphicsSettings.currentRenderPipeline;
			var shader = material.shader;
			string tag = material.GetTag("RenderPipeline", false);
			if (pipeline == null || tag != pipeline.renderPipelineShaderTag || !shader.isSupported ||
				!shader.keywordSpace.FindKeyword("DOTS_INSTANCING_ON").isValid ||
				!(material.HasProperty("_BaseColor") || shader.name == "HDRP/Unlit" && material.HasProperty("_UnlitColor")))
			{
				throw new InvalidOperationException($"{label}, shader '{shader.name}' needs a compatible active render pipeline, DOTS instancing and a base color.");
			}
		}
	}
}
