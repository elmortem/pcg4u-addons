using System;
using PCG.Instances;
using UnityEditor;
using UnityEngine;

namespace PCG.BRG
{
	internal static class BrgMakerRegistration
	{
		public static void Ensure(IInstanceMakerContainer container)
		{
			foreach (var existing in container.InstanceMakers)
			{
				if (existing is BrgInstanceMaker maker && maker != null)
				{
					return;
				}
			}
			if (container is not PcgComponent component)
			{
				throw new InvalidOperationException("BRG Output requires a PcgComponent or a registered BrgInstanceMaker.");
			}

			if (!component.TryGetComponent<BrgInstanceMaker>(out var added))
			{
				added = Undo.AddComponent<BrgInstanceMaker>(component.gameObject);
				added.Parent = component.transform;
			}
			using var serialized = new SerializedObject(component);
			var array = serialized.FindProperty(nameof(PcgComponent.InstanceMakerComponents));
			for (int index = 0; index < array.arraySize; index++)
			{
				if (array.GetArrayElementAtIndex(index).objectReferenceValue == added)
				{
					return;
				}
			}
			array.arraySize++;
			array.GetArrayElementAtIndex(array.arraySize - 1).objectReferenceValue = added;
			serialized.ApplyModifiedProperties();
		}
	}
}
