#if UNITY_EDITOR
using System.Collections;
using BRG;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Points;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace PCG.BRG.Tests
{
	public sealed class BrgHierarchyPlaybackTests
	{
		[Test]
		public void SeparateViewsSelectLodAndShadowFlagsWithoutMutatingEachOther()
		{
			var near = new LODParameters { cameraPosition = Vector3.back * 2, fieldOfView = 90 };
			var far = new LODParameters { cameraPosition = Vector3.back * 20, fieldOfView = 90 };
			var mirror = new LODParameters { isOrthographic = true, orthoSize = 6 };
			var item = new BrgPlacement { Height = 2 };
			var top = new BrgPart { MinHeight = 0.25f, Shadows = ShadowCastingMode.Off };
			var mid = new BrgPart { MinHeight = 0.1f, MaxHeight = 0.25f };
			var low = new BrgPart { MinHeight = 0.01f, MaxHeight = 0.1f };
			Assert.IsTrue(BrgHierarchyRenderer.Visible(top, item, near, false, 1));
			Assert.IsFalse(BrgHierarchyRenderer.Visible(top, item, far, false, 1));
			Assert.IsTrue(BrgHierarchyRenderer.Visible(low, item, far, false, 1));
			Assert.IsTrue(BrgHierarchyRenderer.Visible(mid, item, mirror, false, 1));
			Assert.IsFalse(BrgHierarchyRenderer.Visible(top, item, near, true, 1));
			Assert.IsTrue(BrgHierarchyRenderer.Visible(top, item, near, false, 1));
			using var planes = new NativeArray<Plane>(new[] { new Plane(Vector3.right, 2f), new Plane(Vector3.left, 2f) }, Allocator.Temp);
			Assert.IsTrue(BrgHierarchyRenderer.Intersects(new Bounds(Vector3.zero, Vector3.one), planes, 0, 2));
			Assert.IsFalse(BrgHierarchyRenderer.Intersects(new Bounds(Vector3.right * 4, Vector3.one), planes, 0, 2));
		}


		[UnityTest]
		public IEnumerator CamerasKeepIndependentDetailAndPerInstanceTint()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var shader = Shader.Find("HDRP/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
				Assert.IsNotNull(shader);
				var source = GameObject.CreatePrimitive(PrimitiveType.Cube);
				source.SetActive(false);
				var mesh = source.GetComponent<MeshFilter>().sharedMesh;
				var nearMaterial = new Material(shader);
				var farMaterial = new Material(shader);
				string property = nearMaterial.HasProperty("_BaseColor") ? "_BaseColor" : "_UnlitColor";
				nearMaterial.SetColor(property, Color.white);
				farMaterial.SetColor(property, Color.blue);
				var target = new RenderTexture(128, 128, 24);
				var pixels = new Texture2D(128, 128, TextureFormat.RGB24, false);
				var camera1 = new GameObject("Near").AddComponent<Camera>();
				var camera2 = new GameObject("Far").AddComponent<Camera>();
				var root = new GameObject("Isolated BRG tree");
				Vector3 center = new(913, 0, 0);
				var before = RenderTexture.active;
				try
				{
					root.SetActive(false);
					var renderer = root.AddComponent<BrgHierarchyRenderer>();
					renderer.BlockBounds = new Bounds(center, Vector3.one * 2);
					float threshold = 0.26f * QualitySettings.lodBias;
					renderer.Parts = new[]
					{
						new BrgPart { Mesh = mesh, Material = nearMaterial, MinHeight = threshold },
						new BrgPart { Mesh = mesh, Material = farMaterial, MaxHeight = threshold, Lod = 1 }
					};
					renderer.Items = new[]
					{
						new BrgPlacement
						{
							Matrix = Matrix4x4.Translate(center), Center = center, Height = 1,
							Color = new Vector4(1, 0, 0.5f, 1), Bounds = renderer.BlockBounds
						}
					};
					root.SetActive(true);
					foreach (var camera in new[] { camera1, camera2 })
					{
						camera.enabled = false;
						camera.clearFlags = CameraClearFlags.Color;
						camera.backgroundColor = Color.black;
						camera.fieldOfView = 60;
						camera.targetTexture = target;
						camera.transform.position = center + Vector3.back * (camera == camera1 ? 2 : 6);
					}
					await UniTask.NextFrame();
					Color Sample(Camera camera)
					{
						camera.Render();
						RenderTexture.active = target;
						pixels.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
						pixels.Apply();
						return pixels.GetPixel(64, 64);
					}
					for (int frame = 0; frame < 4; frame++)
					{
						camera1.Render();
						camera2.Render();
						await UniTask.NextFrame();
					}
					var near = Sample(camera1);
					var far = Sample(camera2);
					var again = Sample(camera1);
					Assert.Greater(near.r, near.g + 0.05f, $"Near tint {near}, far {far}, near again {again}");
					Assert.Greater(near.b, near.g + 0.05f);
					Assert.Greater(far.b, far.r + 0.05f, $"Far tint {far}");
					Assert.Greater(again.r, again.g + 0.05f);
				}
				finally
				{
					RenderTexture.active = before;
					camera1.targetTexture = null;
					camera2.targetTexture = null;
					target.Release();
					Object.Destroy(camera1.gameObject);
					Object.Destroy(camera2.gameObject);
					Object.Destroy(root);
					Object.Destroy(source);
					Object.Destroy(nearMaterial);
					Object.Destroy(farMaterial);
					Object.Destroy(target);
					Object.Destroy(pixels);
				}
			});
		}

		[UnityTest]
		public IEnumerator HierarchySplitsBlocksPreservesFullTransformsAndReleasesAllBuffers()
		{
			return UniTask.ToCoroutine(async () =>
			{
				int baseline = BrgHierarchyRenderer.LiveBuffers;
				var host = new GameObject("BRG playback");
				var prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
				var shader = Shader.Find("HDRP/Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
				Assert.IsNotNull(shader);
				var material = new Material(shader);
				var other = new Material(shader);
				var mesh = Object.Instantiate(prefab.GetComponent<MeshFilter>().sharedMesh);
				try
				{
					var indices = mesh.triangles;
					mesh.subMeshCount = 2;
					mesh.SetTriangles(indices, 0, indices.Length / 2, 0);
					mesh.SetTriangles(indices, indices.Length / 2, indices.Length / 2, 1);
					var maker = host.AddComponent<BrgInstanceMaker>();
					maker.Parent = host.transform;
					var batch = new BrgHierarchyData
					{
						Prefab = prefab, CellSize = 32, MaxItems = 2, LodSize = 3, Parts = new BrgPart[6]
					};
					var heights = new[] { float.MaxValue, 0.4f, 0.1f, 0f };
					for (int i = 0; i < batch.Parts.Length; i++)
					{
						batch.Parts[i] = new BrgPart
						{
							Mesh = mesh, Material = i % 2 == 0 ? material : other, Submesh = i % 2,
							Lod = i / 2, MinHeight = heights[i / 2 + 1], MaxHeight = heights[i / 2],
							LocalMatrix = Matrix4x4.TRS(Vector3.right, Quaternion.Euler(0, 15, 0), Vector3.one)
						};
					}
					foreach (int x in new[] { 0, 1, 2, 80 })
					{
						batch.Points.Add(new PointData { Position = new float3(x, 0, 0), Normal = math.up(), Scale = 1 });
						int row = batch.Points.Count - 1;
						batch.Points.Attributes.Set("scale3", row, new float3(2, 3, 4));
						batch.Points.Attributes.Set(BrgHierarchyData.ColorColumn, row, new float4(1, 0, 0, 1));
					}
					Assert.IsTrue(await maker.TryAdd("1", "Trees", new[] { batch }));
					Object.Destroy(maker);
					await UniTask.NextFrame();
					var renderers = host.GetComponentsInChildren<BrgHierarchyRenderer>();
					Assert.AreEqual(3, renderers.Length);
					Assert.AreEqual(2, renderers[0].Items.Length);
					Assert.AreEqual(6, renderers[0].Parts.Length);
					Assert.AreSame(other, renderers[0].Parts[1].Material);
					var first = renderers[0].Items[0];
					Assert.AreEqual(12, first.Height, 1e-4f);
					Assert.AreEqual(2, (first.Matrix * renderers[0].Parts[0].LocalMatrix).m03, 1e-4f);
					Assert.AreEqual(new Vector4(1, 0, 0, 1), first.Color);
					for (int i = 0; i < 30; i++)
					{
						host.SetActive(false);
						Assert.AreEqual(baseline, BrgHierarchyRenderer.LiveBuffers);
						host.SetActive(true);
						Assert.AreEqual(baseline + 18, BrgHierarchyRenderer.LiveBuffers);
					}
					await UniTask.NextFrame();
					LogAssert.NoUnexpectedReceived();
				}
				finally
				{
					host.SetActive(false);
					Object.Destroy(host);
					Object.Destroy(prefab);
					Object.Destroy(mesh);
					Object.Destroy(material);
					Object.Destroy(other);
				}
				Assert.AreEqual(baseline, BrgHierarchyRenderer.LiveBuffers);
			});
		}
	}
}
#endif
