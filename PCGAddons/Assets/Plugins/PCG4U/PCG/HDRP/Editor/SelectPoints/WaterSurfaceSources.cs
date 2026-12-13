using System;
using System.Collections.Generic;
using PCG.Exec;
using PCG.Masks;
using PCG.Meshes;
using PCG.SubGraphs;
using PCG.Utilities;
using PCG.Values;
using PCG.Variables;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace PCG.SelectPoints
{
	internal sealed class WaterSurfaceSources
	{
		private readonly List<Object> _dependencies;
		private readonly List<(Vector3[] Vertices, int[] Indices, float4x4 Matrix)> _geometry;
		private readonly string _context;
		public int Hash { get; private set; } = 17;

		public WaterSurfaceSources(PcgNodeExecutor node, WaterSurface water, WaterCoverageMode mode,
			PaintMaskData mask, List<Object> dependencies = null)
		{
			_dependencies = dependencies;
			Mix((int)mode);
			Track(node.Graph.GetHostTransform());
			var surfacePort = node.GetInputPort(nameof(WaterCoverageNode.WaterSurface));
			if (surfacePort.IsConnected)
			{
				ReadSource(surfacePort.Connection.Owner, mode, node is PointsByWaterSurfaceNodeExecutor ? water : null);
			}
			else
			{
				ReadSurface(water, mode);
			}
			if (mode != WaterCoverageMode.Masks)
			{
				return;
			}
			var maskPort = node.GetInputPort(nameof(WaterCoverageNode.Mask));
			if (!maskPort.IsConnected)
			{
				ReadMask(mask);
				return;
			}
			foreach (var source in maskPort.Connections)
			{
				ReadSource(source.Owner, mode);
			}
		}

		public WaterSurfaceSources(WaterSurface water,
			List<(Vector3[] Vertices, int[] Indices, float4x4 Matrix)> geometry, string context)
		{
			_geometry = geometry;
			_context = context;
			ReadSurface(water, WaterCoverageMode.SurfaceMeshes);
		}

		private void ReadSource(PcgNodeExecutor source, WaterCoverageMode mode, WaterSurface fallback = null)
		{
			if (source is PaintMaskNodeExecutor paint)
			{
				ReadMaskAsset(paint.Data.Mask);
				return;
			}
			var owner = source.Graph.OwnerExecutor;
			if (owner != null && (source is VariableNodeExecutor || source is SubGraphInputNodeExecutor))
			{
				var outer = new List<PcgNodeExecutor>();
				source.CollectExternalDependencies(outer);
				if (outer.Count != 0)
				{
					foreach (var candidate in outer)
					{
						ReadSource(candidate, mode, fallback);
					}
					return;
				}
				if (owner is SubGraphVariantsNodeExecutor)
				{
					Mix(PcgExternalInvalidation.VolatileSalt);
				}
			}
			PcgValue declaration = source switch
			{
				VariableNodeExecutor variable => owner?.GetInlineVariableValue(variable.Data.VariableId) ?? variable.GetResolvedValue(),
				SubGraphInputNodeExecutor input => input.Data.Value,
				_ => null
			};
			switch (declaration)
			{
				case WaterSurfaceValue surface:
					ReadSurface(surface.Surface ?? fallback, mode);
					break;
				case PaintMaskValue value:
					ReadMask(value.Mask);
					break;
				case PaintMaskObjectValue component:
					Track(component.Source);
					if (component.Source != null)
					{
						Track(component.Source.transform);
						ReadMask(component.Source.GetData());
					}
					break;
				default:
					Mix(PcgExternalInvalidation.VolatileSalt);
					if (fallback != null)
					{
						ReadSurface(fallback, mode);
					}
					break;
			}
		}

		private void ReadMask(PaintMaskData mask)
		{
			if (mask != null)
			{
				Mix(mask.Offset.GetHashCode());
				Mix(mask.Size.GetHashCode());
			}
			ReadMaskAsset(mask?.Mask);
		}

		private void ReadMaskAsset(PaintMaskAsset asset)
		{
			Track(asset);
			if (asset != null)
			{
				Mix(asset.ContentVersion);
				Track(asset.Texture);
				Mix(PcgContentVersion.Get(asset.Texture));
			}
		}

		private void ReadSurface(WaterSurface water, WaterCoverageMode mode)
		{
			Track(water);
			if (water != null)
			{
				Track(water.transform);
				Mix(water.isActiveAndEnabled.GetHashCode());
			}
			if (water == null || mode != WaterCoverageMode.SurfaceMeshes)
			{
				return;
			}
			Mix((int)water.geometryType);
			if (!water.isActiveAndEnabled)
			{
				Unavailable("Water Surface is disabled or inactive.");
				return;
			}
#if UNITY_6000_0_OR_NEWER
			if (water.geometryType != WaterGeometryType.Custom)
			{
				Unavailable($"HDRP {water.geometryType} exposes no custom mesh triangles.");
				return;
			}
			foreach (var renderer in water.meshRenderers)
			{
				ReadRenderer(renderer);
			}
#elif UNITY_2023_1_OR_NEWER
			using var serialized = new SerializedObject(water);
			if (!water.geometryType.ToString().StartsWith("Custom", StringComparison.Ordinal))
			{
				Unavailable($"HDRP {water.geometryType} exposes no custom mesh triangles.");
				return;
			}
			var renderers = serialized.FindProperty("meshRenderers");
			if (renderers != null && renderers.isArray)
			{
				for (int i = 0; i < renderers.arraySize; i++)
				{
					ReadRenderer(renderers.GetArrayElementAtIndex(i).objectReferenceValue as MeshRenderer);
				}
			}
			else
			{
				var property = serialized.FindProperty("mesh");
				ReadMesh(property?.objectReferenceValue as Mesh, water.transform, true);
			}
#else
			if (water.geometryType != WaterGeometryType.CustomMesh)
			{
				Unavailable($"HDRP {water.geometryType} exposes no custom mesh triangles.");
				return;
			}
			ReadMesh(water.mesh, water.transform, true);
#endif
			if (_geometry != null && _geometry.Count == 0)
			{
				Unavailable("No active Mesh Renderer has a linked mesh.");
			}
		}

		private void Mix(int value)
		{
			Hash = unchecked(Hash * 397 ^ value);
		}

		private void Track(Object value)
		{
			Mix(PcgObjectIdentity.Get(value));
			if (value != null)
			{
				_dependencies?.Add(value);
			}
		}

		private void Track(Transform transform)
		{
			Track((Object)transform);
			if (transform != null)
			{
				Track(transform.gameObject);
				Mix(transform.localToWorldMatrix.GetHashCode());
				Mix(transform.gameObject.activeInHierarchy.GetHashCode());
			}
		}

		private void Unavailable(string reason)
		{
			if (_geometry != null)
			{
				throw new ArgumentException($"{_context} Surface Meshes. {reason} Use Masks for an explicit footprint.");
			}
		}

		private void ReadRenderer(MeshRenderer renderer)
		{
			Track(renderer);
			if (renderer == null)
			{
				return;
			}
			Track(renderer.transform);
			Mix(renderer.enabled.GetHashCode());
			bool active = renderer.enabled && renderer.gameObject.activeInHierarchy;
			MeshFilter filter = renderer.GetComponent<MeshFilter>();
			Track(filter);
			ReadMesh(filter != null ? filter.sharedMesh : null, renderer.transform, active);
		}

		private void ReadMesh(Mesh mesh, Transform owner, bool active)
		{
			Track(mesh);
			if (mesh == null)
			{
				if (active)
				{
					Unavailable($"'{owner.name}' has no custom mesh.");
				}
				return;
			}
			Mix(PcgMeshContentVersion.Get(mesh));
			Mix(EditorUtility.GetDirtyCount(mesh));
			Mix(mesh.bounds.GetHashCode());
			Mix(mesh.vertexCount);
			if (!active || _geometry == null)
			{
				return;
			}
			if (!mesh.isReadable)
			{
				Unavailable($"Mesh '{mesh.name}' is not readable. Enable Read/Write in its import settings.");
				return;
			}
			for (int i = 0; i < mesh.subMeshCount; i++)
			{
				if (mesh.GetTopology(i) != MeshTopology.Triangles)
				{
					Unavailable($"Mesh '{mesh.name}', submesh {i}, does not use triangles.");
				}
			}
			_geometry.Add((mesh.vertices, mesh.triangles, owner.localToWorldMatrix));
		}
	}
}
