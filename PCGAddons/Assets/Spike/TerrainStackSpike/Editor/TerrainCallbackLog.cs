using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityTerrain = UnityEngine.Terrain;

namespace PCG.Terrain.Spike
{
	public sealed class TerrainCallbackLog : IDisposable
	{
		public readonly List<TerrainCallbackEntry> Entries = new();
		private readonly List<TerrainChangedProbe> _probes = new();
		private readonly Dictionary<int, string> _watched = new();

		public TerrainCallbackLog()
		{
			TerrainCallbacks.heightmapChanged += Height;
			TerrainCallbacks.textureChanged += Texture;
			Undo.undoRedoEvent += History;
			ObjectChangeEvents.changesPublished += Objects;
		}

		public void Watch(UnityEngine.Object item)
		{
			_watched[item.GetInstanceID()] = item.name;
		}

		public void Attach(UnityTerrain terrain)
		{
			Watch(terrain.terrainData);
			var probe = terrain.gameObject.AddComponent<TerrainChangedProbe>();
			probe.hideFlags = HideFlags.HideAndDontSave;
			string label = terrain.name;
			probe.Changed = flags => Add(label, "onTerrainChanged", flags.ToString());
			_probes.Add(probe);
		}

		private void Height(UnityTerrain terrain, RectInt region, bool synched)
		{
			if (_watched.ContainsKey(terrain.terrainData.GetInstanceID()))
			{
				Add(terrain.name, "heightmap", "", region, synched);
			}
		}

		private void Texture(UnityTerrain terrain, string key, RectInt region, bool synched)
		{
			if (_watched.ContainsKey(terrain.terrainData.GetInstanceID()))
			{
				Add(terrain.name, "texture", key, region, synched);
			}
		}

		private void History(in UndoRedoInfo info)
		{
			var kind = info.isRedo ? "Redo" : "Undo";
			Add("-", "undoRedo", $"{kind} {info.undoGroup} {info.undoName}");
		}

		private void Objects(ref ObjectChangeEventStream stream)
		{
			for (int i = 0; i < stream.length; i++)
			{
				if (stream.GetEventType(i) != ObjectChangeKind.ChangeAssetObjectProperties)
				{
					continue;
				}
				stream.GetChangeAssetObjectPropertiesEvent(i, out var asset);
				if (_watched.TryGetValue(asset.instanceId, out string name))
				{
					Add(name, "objectChange", "ChangeAssetObjectProperties");
				}
			}
		}

		internal void Add(string terrain, string kind, string label, RectInt region = default, bool synched = false)
		{
			var frames = new StackTrace(true).GetFrames().Select(f => f.GetMethod())
				.Where(m => m.DeclaringType != null && m.DeclaringType.Namespace != typeof(TerrainCallbackLog).Namespace)
				.Take(3).Select(m => $"{m.DeclaringType.Name}.{m.Name}");
			Entries.Add(new TerrainCallbackEntry
			{
				Terrain = terrain, Kind = kind, TextureName = label, Region = region,
				Synched = synched, Stack = string.Join(" → ", frames)
			});
		}

		public void Clear()
		{
			Entries.Clear();
		}

		public string Describe(string kind)
		{
			var values = Entries.Where(e => e.Kind == kind).Select(e =>
				kind == "heightmap" || kind == "texture"
					? $"{e.Terrain} {e.TextureName} {Rect(e.Region)} {e.Synched}"
					: $"{e.Terrain} {e.TextureName}");
			return string.Join(", ", values.DefaultIfEmpty("—"));
		}

		private static string Rect(RectInt r)
		{
			return $"({r.x},{r.y}) {r.width}x{r.height}";
		}

		public string ToMarkdown()
		{
			var report = new TerrainSpikeReport();
			report.Table(new[] { "Terrain", "Kind", "Texture / flags", "Region", "Synched", "Stack" },
				Entries.Select(e => new[] { e.Terrain, e.Kind, e.TextureName, Rect(e.Region), e.Synched.ToString(), e.Stack }));
			return report.ToString();
		}

		public void Dispose()
		{
			TerrainCallbacks.heightmapChanged -= Height;
			TerrainCallbacks.textureChanged -= Texture;
			Undo.undoRedoEvent -= History;
			ObjectChangeEvents.changesPublished -= Objects;
			foreach (var probe in _probes)
			{
				if (probe)
				{
					UnityEngine.Object.DestroyImmediate(probe);
				}
			}
		}
	}
}
