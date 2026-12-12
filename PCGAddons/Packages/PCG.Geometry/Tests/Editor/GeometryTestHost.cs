using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Instances;

namespace PCG.Geometry.Tests
{
	internal sealed class GeometryTestHost : IInstanceMakerContainer
	{
		private readonly Dictionary<string, int> _objects = new();
		private readonly Dictionary<string, int> _versions = new();

		public IEnumerable<IInstanceMaker> InstanceMakers => Array.Empty<IInstanceMaker>();
		public int ObjectsCount { get; private set; }
		public int Depth { get; private set; }

		public bool HasOwnedObjects(string ownerKey)
		{
			return _objects.ContainsKey(ownerKey);
		}

		public void CollectOwnerKeys(ICollection<string> keys)
		{
			foreach (var key in _objects.Keys)
			{
				keys.Add(key);
			}
		}

		public int GetGeneratedVersion(string ownerKey)
		{
			return _versions.TryGetValue(ownerKey, out int version) ? version : 0;
		}

		public bool IsGenerated(string ownerKey, int version)
		{
			return _versions.TryGetValue(ownerKey, out int actual) && actual == version;
		}

		public void SetGeneratedVersion(string ownerKey, int version, bool empty)
		{
			_versions[ownerKey] = version;
		}

		public void SetGeneratedVersion(string ownerKey, int version)
		{
			SetGeneratedVersion(ownerKey, version, false);
		}

		public void Begin()
		{
			Depth++;
		}

		public UniTask AddInstances(string ownerKey, string groupName, IReadOnlyCollection<InstanceData> instances, CancellationToken ct = default)
		{
			ct.ThrowIfCancellationRequested();
			_objects.Add(ownerKey, instances.Count);
			ObjectsCount += instances.Count;
			return UniTask.CompletedTask;
		}

		public UniTask RemoveInstances(string ownerKey, CancellationToken ct = default)
		{
			ct.ThrowIfCancellationRequested();
			ObjectsCount -= _objects[ownerKey];
			_objects.Remove(ownerKey);
			return UniTask.CompletedTask;
		}

		public void End()
		{
			Depth--;
		}
	}
}
