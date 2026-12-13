using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PCG.Geometry.Examples
{
	public static class MeridianViews
	{
		private const string Menu = "Tools/PCG/Meridian Views/";

		[MenuItem(Menu + "Skyline")]
		public static void Skyline()
		{
			Frame(new Vector3(-56f, 111f, -249f), new Vector3(-17.5837f, 103.9726f, -156.9413f), 47);
		}

		[MenuItem(Menu + "Interchange")]
		public static void Interchange()
		{
			Frame(new Vector3(121f, 69f, 132f), new Vector3(-10f, 2f, 3f), 56);
		}

		[MenuItem(Menu + "Bus stop")]
		public static void Busstop()
		{
			Frame(new Vector3(-42.97f, 1.682f, -389.632f), new Vector3(-39.51f, 1.932f, -383.932f), 54);
		}

		[MenuItem(Menu + "Street")]
		public static void Street()
		{
			Frame(new Vector3(200.789f, 1.54f, 242.9f), new Vector3(207.359f, 1.21f, 247.12f), 40);
		}

		[MenuItem(Menu + "Pedestrian")]
		public static void Pedestrian()
		{
			Frame(new Vector3(-29.2f, 1.783f, 249.982f), new Vector3(-35.673f, 1.368f, 253.122f), 32);
		}

		[MenuItem(Menu + "Traffic")]
		public static void Traffic()
		{
			Frame(new Vector3(39.901f, 1.38f, -4.864f), new Vector3(44.731f, 1.11f, 1.336f), 32);
		}

		[MenuItem(Menu + "Crossing")]
		public static void Crossing()
		{
			Frame(new Vector3(-226.802f, 1.76f, 108.35f), new Vector3(-229.929f, 1.581f, 104.114f), 31);
		}

		[MenuItem(Menu + "Shopfront")]
		public static void Shopfront()
		{
			Frame(new Vector3(-155.71f, 1.74f, 105.55f), new Vector3(-167.17f, 2.169f, 103.64f), 52);
		}

		[MenuItem(Menu + "Cafe")]
		public static void Cafe()
		{
			Frame(new Vector3(-165.451f, 1.751f, 103.258f), new Vector3(-162.395f, 2.059f, 117.01f), 60);
		}

		[MenuItem(Menu + "Office")]
		public static void Office()
		{
			Frame(new Vector3(-159.244f, 9.142f, 88.36f), new Vector3(-169.08f, 9.23f, 96.955f), 43);
		}

		private static void Frame(Vector3 eye, Vector3 target, float fieldOfView)
		{
			var scene = SceneManager.GetActiveScene();
			var roots = scene.GetRootGameObjects();
			var city = roots.FirstOrDefault(o => o.name == "Meridian - Open Graph");
			if (!city || !city.TryGetComponent<SharedGroupMaker>(out var groups) || groups.ObjectsCount == 0)
			{
				Debug.LogWarning("Open Tools > PCG > Examples > Meridian, then click Generate.");
				return;
			}
			var camera = roots.SelectMany(o => o.GetComponentsInChildren<Camera>()).FirstOrDefault(c => c.CompareTag("MainCamera"));
			if (!camera)
			{
				Debug.LogWarning("Meridian requires a camera with the MainCamera tag.");
				return;
			}
			Undo.RecordObjects(new Object[] { camera, camera.transform }, "Set Meridian camera");
			var frame = city.transform;
			var position = frame.TransformPoint(eye);
			var direction = frame.TransformPoint(target) - position;
			camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction, frame.up));
			camera.fieldOfView = fieldOfView;
			SceneView.RepaintAll();
		}
	}
}
