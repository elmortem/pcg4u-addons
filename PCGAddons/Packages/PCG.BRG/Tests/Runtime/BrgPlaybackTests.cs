#if UNITY_EDITOR
using System.Collections;
using BRG;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Points;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.BRG.Tests
{
	public sealed class BrgPlaybackTests
	{
		private ComputeShader _copy;

		[SetUp]
		public void LoadShader()
		{
			Assert.IsTrue(Application.isPlaying);
			if (!SystemInfo.supportsComputeShaders)
			{
				Assert.Ignore("The graphics device cannot run compute shaders.");
			}
			_copy = AssetDatabase.LoadAssetAtPath<ComputeShader>("Packages/com.elmortem.brg/Resources/SampleMemcpy.compute");
			Assert.IsNotNull(_copy);
		}

		[Test]
		public void CopyShaderHonorsByteOffsetSizeAndLastPartialGroup()
		{
			const int count = 125;
			using var source = new GraphicsBuffer(GraphicsBuffer.Target.Raw, count, sizeof(int));
			using var target = new GraphicsBuffer(GraphicsBuffer.Target.Raw, count + 3, sizeof(int));
			var data = new int[count];
			var actual = new int[count + 3];
			for (int i = 0; i < count; i++)
			{
				data[i] = i + 100;
			}
			source.SetData(data);
			target.SetData(actual);
			_copy.SetBuffer(0, "src", source);
			_copy.SetBuffer(0, "dst", target);
			_copy.SetInt("dstOffset", 2 * sizeof(int));
			_copy.SetInt("dstSize", count * sizeof(int));
			_copy.Dispatch(0, 2, 1, 1);
			target.GetData(actual);
			var expected = new int[actual.Length];
			data.CopyTo(expected, 2);
			CollectionAssert.AreEqual(expected, actual);
		}

		[UnityTest]
		public IEnumerator TwoActiveContainersKeepAllItemsWithoutTheMaker()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var host = new GameObject("BRG playback host");
				var prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
				try
				{
					var maker = host.AddComponent<BrgInstanceMaker>();
					maker.Parent = host.transform;
					maker.MemcpyShader = _copy;
					var batch = new BrgInstanceData { Prefab = prefab };
					for (int i = 0; i < 65001; i++)
					{
						batch.Points.Add(new PointData { Position = new float3(i, 0, 0), Scale = 1, Normal = math.up() });
					}
					Assert.IsTrue(await maker.TryAdd("1", "Canopy", new[] { batch }));
					Object.Destroy(maker);
					await UniTask.NextFrame();
					Assert.IsTrue(maker == null);
					Assert.AreEqual(0, host.GetComponentsInChildren<MeshRenderer>(true).Length);
					var blocks = host.GetComponentsInChildren<BrgContainer>();
					Assert.AreEqual(2, blocks.Length);
					Assert.AreEqual(65000, blocks[0].Items.Length);
					Assert.AreEqual(1, blocks[1].Items.Length);
					Assert.AreEqual(65000, blocks[1].Items[0].Position.x);
					foreach (var block in blocks)
					{
						Assert.IsTrue(block.isActiveAndEnabled);
						Assert.AreSame(_copy, block.Memcpy);
						block.enabled = false;
						block.enabled = true;
					}
					await UniTask.NextFrame();
					LogAssert.NoUnexpectedReceived();
				}
				finally
				{
					Object.Destroy(host);
					Object.Destroy(prefab);
				}
			});
		}
	}
}
#endif
