using System;
using System.Collections.Generic;
using System.Reflection;
using PCG.Instances;
using UnityEngine;

namespace PCG.Geometry
{
	public static class GeometryMaterials
	{
		private static readonly FieldInfo Sections = typeof(MeshInstanceData).GetField("Sections");
		private static readonly Type SectionType = Sections?.FieldType.GetElementType();
		private static readonly FieldInfo SectionMaterial = SectionType?.GetField("Material");
		private static readonly FieldInfo SectionTriangles = SectionType?.GetField("Triangles");

		public static int[] Slots(Material[] palette)
		{
			var slots = new int[palette.Length];
			for (int i = 1; i < palette.Length; i++)
			{
				if (palette[i] == null)
				{
					continue;
				}
				slots[i] = i;
				for (int j = 0; j < i; j++)
				{
					if (palette[i] == palette[j])
					{
						slots[i] = j;
						break;
					}
				}
			}
			return slots;
		}

		public static int[][] Group(GeometryMesh mesh, int[] slots, GeometryWork work)
		{
			if (mesh == null || mesh.Count == 0)
			{
				return null;
			}
			var surface = mesh.Attributes.GetColumn<int>(GeometryMesh.Surface);
			if (surface == null)
			{
				return null;
			}
			var bins = new List<int>[slots.Length];
			for (int face = 0; face < mesh.Count; face++)
			{
				work.Step();
				int tag = surface.Values[face];
				int index = (uint)tag < slots.Length ? slots[tag] : 0;
				var bin = bins[index] ??= new List<int>();
				bin.Add(mesh.Triangles[face * 3]);
				bin.Add(mesh.Triangles[face * 3 + 1]);
				bin.Add(mesh.Triangles[face * 3 + 2]);
			}
			var result = new int[slots.Length][];
			for (int i = 0; i < bins.Length; i++)
			{
				if (bins[i] != null)
				{
					result[i] = bins[i].ToArray();
				}
			}
			return result;
		}

		public static void Append(List<MeshInstanceData> target, GeometryMesh mesh, string name, bool collider,
			Material[] palette, int[][] groups)
		{
			if (groups == null)
			{
				target.Add(Create(palette[0], mesh.Triangles));
				return;
			}
			int count = 0;
			foreach (var group in groups)
			{
				if (group != null)
				{
					count++;
				}
			}
			if (count == 1 || SectionType == null)
			{
				for (int i = 0; i < groups.Length; i++)
				{
					if (groups[i] != null)
					{
						target.Add(Create(palette[i], groups[i]));
					}
				}
				return;
			}

			var result = Create(palette[0], mesh.Triangles);
			var sections = Array.CreateInstance(SectionType, count);
			int index = 0;
			for (int i = 0; i < groups.Length; i++)
			{
				if (groups[i] == null)
				{
					continue;
				}
				var section = Activator.CreateInstance(SectionType);
				SectionMaterial.SetValue(section, palette[i]);
				SectionTriangles.SetValue(section, groups[i]);
				sections.SetValue(section, index++);
			}
			Sections.SetValue(result, sections);
			target.Add(result);

			MeshInstanceData Create(Material material, int[] triangles)
			{
				return new MeshInstanceData
				{
					Name = name,
					Material = material,
					Collider = collider,
					Vertices = mesh.Vertices,
					Uvs = mesh.Uvs,
					Triangles = triangles
				};
			}
		}
	}
}
