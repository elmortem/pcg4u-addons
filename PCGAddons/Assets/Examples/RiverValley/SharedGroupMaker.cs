using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Instances;
using PCG.Utilities;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCG.Geometry.Examples
{
	public sealed class SharedGroupMaker : InstanceMakerBase
	{
		[HideInInspector]
		public List<Mesh> GeneratedMeshes = new();

		public override void End()
		{
			PcgEditorBridge.SetDirty(this);
		}

		public override async UniTask<bool> TryAdd(string ownerKey, string groupName, IEnumerable<InstanceData> instances, CancellationToken ct = default)
		{
			if (instances.FirstOrDefault() is not GroupBatch batch)
			{
				return false;
			}

			var item = GetObjectsItem(ownerKey, groupName);
			item.Parent.localPosition = Vector3.zero;
			item.Parent.localRotation = Quaternion.identity;
			item.Parent.localScale = Vector3.one;
			var mesh = new Mesh { name = batch.Parts[0].Name, indexFormat = IndexFormat.UInt32 };
			try
			{
				var materials = BuildMesh(batch, mesh);
				GeneratedMeshes.Add(mesh);
				using var scope = OperationScope.Start(ownerKey);
				var travel = new List<TravelItem>();
				int index = 0;
				foreach (var matrix in batch.Placements)
				{
					ct.ThrowIfCancellationRequested();
					var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = gameObject.layer };
					item.Objects.Add(go);
					go.transform.SetParent(item.Parent, false);
					go.transform.SetLocalPositionAndRotation(matrix.GetColumn(3), matrix.rotation);
					go.transform.localScale = matrix.lossyScale;
					go.TryGetComponent<MeshFilter>(out var filter);
					filter.sharedMesh = mesh;
					go.TryGetComponent<MeshRenderer>(out var renderer);
					renderer.sharedMaterials = materials;
					renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
					if (batch.Travel != null && batch.Travel[index].Path >= 0)
					{
						var entry = batch.Travel[index];
						entry.Target = go.transform;
						entry.Filter = filter;
						travel.Add(entry);
					}
					index++;
					await scope.Step(1, 64, ct);
				}
				if (travel.Count > 0)
				{
					var followers = item.Parent.gameObject.AddComponent<RouteFollowers>();
					followers.Paths = batch.Paths;
					followers.Items = travel.ToArray();
					followers.Speed = batch.Speed;
					followers.Stride = batch.Stride;
				}
				return true;
			}
			catch
			{
				await base.Remove(ownerKey, CancellationToken.None);
				GeneratedMeshes.Remove(mesh);
				DestroyImmediate(mesh);
				throw;
			}
		}

		public override async UniTask Remove(string ownerKey, CancellationToken ct = default)
		{
			var meshes = new HashSet<Mesh>();
			foreach (var item in Items)
			{
				if (item.OwnerKey != ownerKey)
				{
					continue;
				}
				foreach (var go in item.Objects)
				{
					if (go && go.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh && GeneratedMeshes.Contains(filter.sharedMesh))
					{
						meshes.Add(filter.sharedMesh);
						break;
					}
				}
			}
			ct.ThrowIfCancellationRequested();
			await base.Remove(ownerKey, CancellationToken.None);
			foreach (var mesh in meshes)
			{
				GeneratedMeshes.Remove(mesh);
				DestroyImmediate(mesh);
			}
		}

		private static Material[] BuildMesh(GroupBatch batch, Mesh mesh)
		{
			var first = batch.Parts[0];
			mesh.vertices = first.Vertices;
			mesh.uv = first.Uvs;
			if (first is LayeredMesh ground)
			{
				mesh.colors32 = ground.Weights;
			}
			var sections = new List<(Material material, int[] triangles)>();
			var field = typeof(MeshInstanceData).GetField("Sections");
			foreach (var part in batch.Parts)
			{
				if (!ReferenceEquals(part.Vertices, first.Vertices))
				{
					throw new ArgumentException("Merge geometry before the model output.");
				}
				if (field?.GetValue(part) is Array values && values.Length > 0)
				{
					foreach (var value in values)
					{
						var type = value.GetType();
						sections.Add(((Material)type.GetField("Material").GetValue(value), (int[])type.GetField("Triangles").GetValue(value)));
					}
				}
				else
				{
					sections.Add((part.Material, part.Triangles));
				}
			}
			mesh.subMeshCount = sections.Count;
			for (int i = 0; i < sections.Count; i++)
			{
				mesh.SetTriangles(sections[i].triangles, i, false);
			}
			mesh.RecalculateNormals();
			if (batch.SmoothSeams)
			{
				Smooth(mesh, first.Vertices);
			}
			mesh.RecalculateTangents();
			mesh.RecalculateBounds();
			return sections.Select(s => s.material).ToArray();
		}

		private static void Smooth(Mesh mesh, Vector3[] points)
		{
			var normals = mesh.normals;
			var sums = new Dictionary<Vector3, Vector3>();
			for (int i = 0; i < points.Length; i++)
			{
				sums.TryGetValue(points[i], out var sum);
				sums[points[i]] = sum + normals[i];
			}
			for (int i = 0; i < points.Length; i++)
			{
				var direction = sums[points[i]].normalized;
				if (Vector3.Dot(direction, normals[i]) > .48f)
				{
					normals[i] = direction;
				}
			}
			mesh.normals = normals;
		}
	}
}
