using System;
using UnityEditor;
using UnityEngine;

namespace PCG.Terrain.Spike
{
	public sealed class TerrainSpikeHistory
	{
		public readonly int Group;
		private readonly TerrainSpikeChunk _marker;
		private readonly string _name;

		public TerrainSpikeHistory(TerrainSpikeStand stand, string name)
		{
			_name = name;
			_marker = stand.Own(ScriptableObject.CreateInstance<TerrainSpikeChunk>());
			AssetDatabase.CreateAsset(_marker, stand.NewAssetPath());
			Undo.IncrementCurrentGroup();
			Group = Undo.GetCurrentGroup();
			Undo.RegisterCompleteObjectUndo(_marker, name);
			_marker.Version = 1;
			Undo.SetCurrentGroupName(name);
		}

		public void UndoStroke(bool revert = false)
		{
			if (Undo.GetCurrentGroupName() != _name)
			{
				throw new InvalidOperationException("Undo history changed. Refusing to undo unrelated edits.");
			}
			Undo.IncrementCurrentGroup();
			if (revert)
			{
				Undo.RevertAllDownToGroup(Group);
			}
			else
			{
				Undo.PerformUndo();
			}
			if (_marker.Version != 0)
			{
				throw new InvalidOperationException("The spike Undo group was not restored.");
			}
		}
	}
}
