using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace PCG.Terrain.Tests
{
	internal sealed class TerrainTestAssets : IDisposable
	{
		private const string Root = "Assets/__PcgValidationFixtures__";
		private readonly bool _createdRoot;
		private readonly string _rootGuid;
		private readonly string _guid;
		public string Folder { get; }

		public TerrainTestAssets()
		{
			_createdRoot = !AssetDatabase.IsValidFolder(Root);
			if (_createdRoot)
			{
				Assert.IsFalse(Directory.Exists(Root) || File.Exists(Root) || File.Exists(Root + ".meta"));
				_rootGuid = AssetDatabase.CreateFolder("Assets", Path.GetFileName(Root));
			}
			else
			{
				_rootGuid = AssetDatabase.AssetPathToGUID(Root);
			}
			CheckFolder(Root, _rootGuid);
			string name = Guid.NewGuid().ToString("N");
			Folder = Root + "/" + name;
			_guid = AssetDatabase.CreateFolder(Root, name);
			CheckFolder(Folder, _guid);
		}

		private static void CheckFolder(string path, string guid)
		{
			Assert.IsNotEmpty(guid, path);
			Assert.AreEqual(path, AssetDatabase.GUIDToAssetPath(guid));
			Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets));
			Assert.AreEqual(0, (int)(File.GetAttributes(path) & FileAttributes.ReparsePoint));
		}

		public void Dispose()
		{
			CheckFolder(Root, _rootGuid);
			CheckFolder(Folder, _guid);
			Assert.IsTrue(AssetDatabase.DeleteAsset(Folder));
			if (_createdRoot && !Directory.EnumerateFileSystemEntries(Root).Any())
			{
				Assert.IsTrue(AssetDatabase.DeleteAsset(Root));
			}
		}
	}
}
