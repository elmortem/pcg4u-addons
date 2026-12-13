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
		internal readonly StreetMovement Movement = new();
		private readonly List<GameObject> _pending = new();
		private int _depth;

		public void BeginBatch()
		{
			_depth++;
		}

		public void EndBatch()
		{
			if (--_depth > 0)
			{
				return;
			}
			foreach (var group in _pending)
			{
				if (group)
				{
					group.SetActive(true);
				}
			}
			_pending.Clear();
		}

		public bool TryReposition(string key, Matrix4x4[] placements)
		{
			var old = Items.Find(item => item.OwnerKey == key);
			if (old == null || old.Objects.Count != placements.Length || old.Objects.Any(go => !go || go.transform.parent != old.Parent))
			{
				return false;
			}
			for (int i = 0; i < placements.Length; i++)
			{
				var target = old.Objects[i].transform;
				var matrix = placements[i];
				var position = (Vector3)matrix.GetColumn(3);
				var rotation = matrix.rotation;
				var scale = matrix.lossyScale;
				if (target.localPosition != position || target.localRotation != rotation)
				{
					target.SetLocalPositionAndRotation(position, rotation);
				}
				if (target.localScale != scale)
				{
					target.localScale = scale;
				}
			}
			return true;
		}

		public override void End()
		{
			PcgEditorBridge.SetDirty(this);
		}

		public override async UniTask<bool> TryAdd(string ownerKey, string groupName, IEnumerable<InstanceData> instances, CancellationToken ct = default)
		{
			var candidate = instances.FirstOrDefault();
			if (candidate is CrossingBatch signals)
			{
				return await PlaceCrossings(ownerKey, groupName, signals, ct);
			}
			if (candidate is not GroupBatch batch)
			{
				return false;
			}

			var item = GetObjectsItem(ownerKey, groupName);
			bool visible = item.Parent.gameObject.activeSelf;
			item.Parent.gameObject.SetActive(false);
			item.Parent.localPosition = Vector3.zero;
			item.Parent.localRotation = Quaternion.identity;
			item.Parent.localScale = Vector3.one;
			var mesh = new Mesh { name = batch.Parts[0].Name, indexFormat = IndexFormat.UInt32 };
			Mesh distant = null;
			Material[] distantMaterials = null;
			Mesh[] poses = null;
			try
			{
				if (batch.DistantParts != null)
				{
					distant = new Mesh { name = batch.Parts[0].Name + " distance", indexFormat = IndexFormat.UInt32 };
					distantMaterials = BuildMesh(new GroupBatch { Parts = batch.DistantParts }, distant);
					GeneratedMeshes.Add(distant);
				}
				var materials = BuildMesh(batch, mesh);
				GeneratedMeshes.Add(mesh);
				using var scope = OperationScope.Start(ownerKey);
				var travel = new List<TravelItem>();
				int index = 0;
				MeshFilter template = null;
				foreach (var matrix in batch.Placements)
				{
					ct.ThrowIfCancellationRequested();
					MeshFilter filter;
					GameObject go;
					if (index == 0)
					{
						go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = gameObject.layer };
						go.transform.SetParent(item.Parent, false);
						go.TryGetComponent<MeshFilter>(out filter);
						item.Objects.Add(go);
						filter.sharedMesh = mesh;
						go.TryGetComponent<MeshRenderer>(out var renderer);
						renderer.sharedMaterials = materials;
						renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
						if (distant)
						{
							var proxy = new GameObject(distant.name) { layer = go.layer };
							proxy.transform.SetParent(go.transform, false);
							proxy.AddComponent<MeshFilter>().sharedMesh = distant;
							var far = proxy.AddComponent<MeshRenderer>();
							far.sharedMaterials = distantMaterials;
							var lods = go.AddComponent<LODGroup>();
							lods.SetLODs(new[]
							{
								new LOD(Mathf.Clamp(batch.RelativeHeight, .005f, .5f), new Renderer[] { renderer }),
								new LOD(.0025f, new Renderer[] { far })
							});
							lods.RecalculateBounds();
							if (mesh.bounds.size.y > 2 * Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.z))
							{
								lods.size = Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.z) * 1.6f;
								var focus = mesh.bounds.center;
								focus.y = mesh.bounds.min.y + .28f * mesh.bounds.size.y;
								lods.localReferencePoint = focus;
							}
						}
						template = filter;
					}
					else
					{
						filter = Instantiate(template, item.Parent, false);
						go = filter.gameObject;
						item.Objects.Add(go);
						go.name = mesh.name;
					}
					go.transform.SetLocalPositionAndRotation(matrix.GetColumn(3), matrix.rotation);
					go.transform.localScale = matrix.lossyScale;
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
					followers.Owner = this;
					followers.CurbHeight = batch.CurbHeight;
					followers.BodyScale = batch.BodyScale;
					if (batch.BodyScale > 0 && batch.Stride > 0 && !Application.isPlaying)
					{
						followers.Rest = mesh;
						followers.PreviewPoses = poses = new Mesh[Mathf.Min(travel.Count, 4)];
						var pose = new WalkingPose(mesh, batch.BodyScale, batch.Stride);
						for (int k = 0; k < followers.PreviewPoses.Length; k++)
						{
							var copy = Instantiate(mesh);
							copy.name = mesh.name + " step " + k;
							pose.Apply(copy, .86f + k * Mathf.PI * .5f);
							followers.PreviewPoses[k] = copy;
							GeneratedMeshes.Add(copy);
						}
						for (int k = 0; k < travel.Count; k++)
						{
							travel[k].Filter.sharedMesh = followers.PreviewPoses[k % followers.PreviewPoses.Length];
						}
					}
					followers.WheelPivot = batch.WheelPivot;
					if (batch.WheelPivot.y > 0)
					{
						followers.WheelSections = Enumerable.Range(0, materials.Length).Where(i => materials[i] == batch.WheelRim || materials[i] == batch.WheelTyre).ToArray();
						followers.WheelMaterials = followers.WheelSections.Select(i => materials[i]).ToArray();
					}
				}
				if (_depth > 0 && visible)
				{
					_pending.Add(item.Parent.gameObject);
				}
				else
				{
					item.Parent.gameObject.SetActive(visible);
				}
				return true;
			}
			catch
			{
				await base.Remove(ownerKey, CancellationToken.None);
				if (poses != null)
				{
					foreach (var pose in poses)
					{
						if (pose)
						{
							GeneratedMeshes.Remove(pose);
							DestroyImmediate(pose);
						}
					}
				}
				GeneratedMeshes.Remove(mesh);
				DestroyImmediate(mesh);
				if (distant)
				{
					GeneratedMeshes.Remove(distant);
					DestroyImmediate(distant);
				}
				throw;
			}
		}

		private async UniTask<bool> PlaceCrossings(string key, string name, CrossingBatch batch, CancellationToken ct)
		{
			var item = GetObjectsItem(key, name);
			var parent = item.Parent;
			bool visible = parent.gameObject.activeSelf;
			parent.gameObject.SetActive(false);
			parent.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
			parent.localScale = Vector3.one;
			using var scope = OperationScope.Start(key);
			try
			{
				for (int i = 0; i < batch.Crossings.Length; i++)
				{
					ct.ThrowIfCancellationRequested();
					if (batch.Markings)
					{
						Place(batch.Markings, batch.MarkingTransforms[i]);
					}
					if (batch.Signal && batch.Program.Mode != CrossingMode.Uncontrolled)
					{
						var site = batch.Crossings[i];
						site.First = Place(batch.Signal, batch.PoleTransforms[2 * i]);
						site.Second = Place(batch.Signal, batch.PoleTransforms[2 * i + 1]);
					}
					await scope.Step(1, 16, ct);
				}
				if (batch.Program.Mode != CrossingMode.Uncontrolled)
				{
					var controller = parent.gameObject.AddComponent<SignalController>();
					controller.Owner = this;
					controller.Program = batch.Program;
					controller.Crossings = batch.Crossings;
					controller.Preview(0);
				}
				parent.gameObject.SetActive(visible);
				return true;
			}
			catch
			{
				await Remove(key, CancellationToken.None);
				throw;
			}

			CrossingHead Place(GameObject template, Matrix4x4 matrix)
			{
				var instance = Instantiate(template, parent, false);
				item.Objects.Add(instance);
				instance.name = template.name;
				SetLayer(instance.transform, gameObject.layer);
				instance.transform.SetLocalPositionAndRotation(matrix.GetColumn(3), matrix.rotation);
				instance.transform.localScale = matrix.lossyScale;
				instance.TryGetComponent<CrossingHead>(out var head);
				return head;
			}

			static void SetLayer(Transform node, int layer)
			{
				node.gameObject.layer = layer;
				for (int i = 0; i < node.childCount; i++)
				{
					SetLayer(node.GetChild(i), layer);
				}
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
				if (item.Parent && item.Parent.TryGetComponent<RouteFollowers>(out var motion) && motion.Rest)
				{
					meshes.Add(motion.Rest);
					foreach (var pose in motion.PreviewPoses)
					{
						meshes.Add(pose);
					}
				}
				foreach (var go in item.Objects)
				{
					if (go && go.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh && GeneratedMeshes.Contains(filter.sharedMesh))
					{
						meshes.Add(filter.sharedMesh);
						foreach (var child in go.GetComponentsInChildren<MeshFilter>(true))
						{
							if (child.sharedMesh && GeneratedMeshes.Contains(child.sharedMesh))
							{
								meshes.Add(child.sharedMesh);
							}
						}
						break;
					}
				}
			}
			ct.ThrowIfCancellationRequested();
			for (int i = Items.Count - 1; i >= 0; i--)
			{
				var item = Items[i];
				if (item.OwnerKey != ownerKey || !item.Parent || item.Parent == Parent || item.Parent == transform)
				{
					continue;
				}
				if (item.Parent.childCount != item.Objects.Count || item.Objects.Any(go => !go || go.transform.parent != item.Parent))
				{
					continue;
				}
				Items.RemoveAt(i);
				Groups.Remove(item.Parent);
				DestroyImmediate(item.Parent.gameObject);
			}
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
