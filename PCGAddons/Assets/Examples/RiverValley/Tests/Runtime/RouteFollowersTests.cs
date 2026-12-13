using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class RouteFollowersTests
	{
		[UnityTest]
		public IEnumerator WalkersTurnIndependentlyAndReleaseTheirPoses()
		{
			var rest = new[] { new Vector3(-.1f, .08f, 0), new Vector3(.1f, .08f, 0), new Vector3(0, 1.6f, 0) };
			var source = new Mesh { vertices = rest, triangles = new[] { 0, 1, 2 } };
			var root = new GameObject("Route test");
			root.transform.SetPositionAndRotation(new Vector3(12, 3, -6), Quaternion.Euler(0, 35, 0));
			Mesh firstPose = null;
			Mesh secondPose = null;
			try
			{
				var followers = root.AddComponent<RouteFollowers>();
				followers.Speed = 2;
				followers.Stride = .7f;
				followers.Paths = new[]
				{
					new TravelPath
					{
						Points = new[]
						{
							Vector3.zero, new Vector3(0, 0, 20), new Vector3(20, 0, 20),
							new Vector3(20, 0, 0), Vector3.zero
						},
						Stations = new[] { 0f, 20f, 40f, 60f, 80f }
					}
				};
				var first = Walker(root.transform, source, 5);
				var second = Walker(root.transform, source, 7);
				followers.Items = new[] { first, second };
				Assert.AreSame(source, first.Filter.sharedMesh);
				Assert.AreSame(source, second.Filter.sharedMesh);

				yield return null;
				firstPose = first.Filter.sharedMesh;
				secondPose = second.Filter.sharedMesh;
				Assert.AreNotSame(source, firstPose);
				Assert.AreNotSame(source, secondPose);
				Assert.AreNotSame(firstPose, secondPose);
				var before = first.Target.localPosition;
				var beforeOther = second.Target.localPosition;
				var beforePose = firstPose.vertices;
				var beforeOtherPose = secondPose.vertices;
				yield return null;
				Assert.Greater(first.Target.localPosition.z, before.z);
				Assert.Greater(second.Target.localPosition.z, beforeOther.z);
				CollectionAssert.AreNotEqual(beforePose, firstPose.vertices);
				CollectionAssert.AreNotEqual(beforeOtherPose, secondPose.vertices);
				CollectionAssert.AreEqual(rest, source.vertices);

				followers.Sample(0);
				AssertPose(first.Target, new Vector3(0, 0, 5), Vector3.forward);
				AssertPose(second.Target, new Vector3(0, 0, 7), Vector3.forward);
				followers.Sample(.5f * followers.Stride / followers.Speed);
				Assert.Greater(firstPose.vertices[1].z, .1f);
				Assert.Less(secondPose.vertices[1].z, -.1f);
				Assert.AreSame(firstPose, first.Filter.sharedMesh);
				Assert.AreSame(secondPose, second.Filter.sharedMesh);

				followers.Sample(7.5f);
				AssertPose(first.Target, new Vector3(0, 0, 20), (Vector3.right + Vector3.forward).normalized);
				followers.Sample(10);
				AssertPose(first.Target, new Vector3(5, 0, 20), Vector3.right);
				AssertPose(second.Target, new Vector3(7, 0, 20), Vector3.right);
				followers.Sample(37.499f);
				var incoming = first.Target.localRotation;
				followers.Sample(37.501f);
				Assert.Less(Quaternion.Angle(incoming, first.Target.localRotation), 1f);
				followers.Sample(40);
				AssertPose(first.Target, new Vector3(0, 0, 5), Vector3.forward);

				followers.Speed = 9f;
				followers.Items[0].Period = 16f;
				followers.Sample(4f);
				AssertPose(first.Target, new Vector3(5, 0, 20), Vector3.right);
				AssertPose(second.Target, new Vector3(20, 0, 17), Vector3.back);
				followers.Sample(16f);
				AssertPose(first.Target, new Vector3(0, 0, 5), Vector3.forward);

				Object.Destroy(root);
				yield return null;
				yield return null;
				Assert.IsTrue(first.Target == null && second.Target == null);
				Assert.IsTrue(firstPose == null && secondPose == null);
				Assert.IsTrue(source != null);
				CollectionAssert.AreEqual(rest, source.vertices);
				CollectionAssert.AreEqual(new[] { 0, 1, 2 }, source.triangles);
			}
			finally
			{
				if (root)
				{
					Object.Destroy(root);
				}
				if (firstPose && firstPose != source)
				{
					Object.Destroy(firstPose);
				}
				if (secondPose && secondPose != source && secondPose != firstPose)
				{
					Object.Destroy(secondPose);
				}
				Object.Destroy(source);
			}
		}

		private static TravelItem Walker(Transform parent, Mesh source, float station)
		{
			var target = new GameObject("Walker");
			target.transform.SetParent(parent, false);
			var filter = target.AddComponent<MeshFilter>();
			filter.sharedMesh = source;
			return new TravelItem { Target = target.transform, Filter = filter, Path = 0, Start = station };
		}

		private static void AssertPose(Transform target, Vector3 position, Vector3 forward)
		{
			Assert.Less(Vector3.Distance(position, target.localPosition), .001f);
			Assert.Greater(Vector3.Dot(forward, target.localRotation * Vector3.forward), .999f);
		}
	}
}
