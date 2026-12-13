using System;
using System.Collections.Generic;
using System.Threading;
using BRG;
using Cysharp.Threading.Tasks;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.BRG
{
	internal sealed class BrgSpatialBlock
	{
		public BrgPart[] Parts;
		public BrgPlacement[] Items;
		public Bounds Bounds;
		public int2 Cell;

		public static async UniTask Build(object owner, int index, BrgHierarchyData batch, float4x4 host,
			List<BrgSpatialBlock> output, CancellationToken ct)
		{
			int cap = math.min(BrgHierarchyRenderer.Capacity(), batch.MaxItems);
			if (cap < 1 || !math.isfinite(batch.CellSize) || batch.CellSize <= 0)
			{
				throw new InvalidOperationException($"BRG prototype {index} needs positive Cell Size and Max Items.");
			}
			var parts = batch.Parts;
			var matrices = new float4x4[parts.Length];
			var centers = new float3[parts.Length];
			var extents = new float3[parts.Length];
			for (int i = 0; i < parts.Length; i++)
			{
				ct.ThrowIfCancellationRequested();
				var part = parts[i];
				if (part?.Mesh == null || part.Submesh < 0 || part.Submesh >= part.Mesh.subMeshCount ||
					part.Submesh > ushort.MaxValue || part.Material == null || part.Material.shader == null ||
					!part.Material.shader.isSupported || !part.Material.HasProperty("_BaseColor") && !part.Material.HasProperty("_UnlitColor") ||
					part.MinHeight < 0 || !(part.MaxHeight > part.MinHeight) || Mathf.Abs(part.LocalMatrix.determinant) < 1e-12f)
				{
					throw new InvalidOperationException($"BRG prototype {index}, part {i}. Check mesh, material, LOD thresholds and local transform.");
				}
				matrices[i] = part.LocalMatrix;
				var bounds = part.Mesh.bounds;
				centers[i] = bounds.center;
				extents[i] = bounds.extents;
			}

			var cloud = batch.Points;
			var colors = cloud.Attributes.GetColumn<float4>(BrgHierarchyData.ColorColumn);
			var items = new BrgPlacement[cloud.Count];
			var cells = new int2[cloud.Count];
			float4x4 lodLocal = batch.LodLocalMatrix.ToMath();
			float3 lodCenter = batch.LodCenter.ToMath();
			float lodSize = batch.LodSize;
			await PcgEditorBridge.RunIndexed(owner, (items.Length + 127) / 128, block =>
			{
				int end = math.min(items.Length, (block + 1) * 128);
				for (int row = block * 128; row < end; row++)
				{
					var point = cloud[row];
					var matrix = math.mul(host, float4x4.TRS(point.Position, point.Rotation, cloud.GetScale3(row)));
					var pivot = math.floor((double2)matrix.c3.xz / batch.CellSize);
					var color = colors?.Values[row] ?? new float4(1);
					if (!math.all(math.isfinite(color)) || !math.all(math.isfinite(pivot)) || math.any(pivot < int.MinValue) ||
						math.any(pivot > int.MaxValue) || !(math.abs(math.determinant(matrix)) > 1e-12f))
					{
						throw new InvalidOperationException($"BRG prototype {index} row {row}. Invalid color, cell or transform.");
					}
					float3 min = new(float.PositiveInfinity);
					float3 max = new(float.NegativeInfinity);
					for (int j = 0; j < matrices.Length; j++)
					{
						if ((j & 1023) == 0)
						{
							ct.ThrowIfCancellationRequested();
						}
						var part = math.mul(matrix, matrices[j]);
						float3 center = math.transform(part, centers[j]);
						float3 extent = math.abs(part.c0.xyz) * extents[j].x + math.abs(part.c1.xyz) * extents[j].y + math.abs(part.c2.xyz) * extents[j].z;
						min = math.min(min, center - extent);
						max = math.max(max, center + extent);
					}
					if (!math.all(math.isfinite(max - min)))
					{
						throw new InvalidOperationException($"BRG prototype {index} row {row}. Invalid transformed bounds.");
					}
					var reference = (min + max) * 0.5f;
					float height = math.cmax(max - min);
					if (lodSize > 0)
					{
						var lodWorld = math.mul(matrix, lodLocal);
						reference = math.transform(lodWorld, lodCenter);
						height = lodSize * math.max(math.length(lodWorld.c0.xyz),
							math.max(math.length(lodWorld.c1.xyz), math.length(lodWorld.c2.xyz)));
						if (!math.all(math.isfinite(reference)) || !math.isfinite(height) || height <= 0)
						{
							throw new InvalidOperationException($"BRG prototype {index} row {row}. Invalid LOD group transform or size.");
						}
					}
					cells[row] = (int2)pivot;
					items[row] = new BrgPlacement
					{
						Matrix = matrix,
						Color = color,
						Center = reference.ToUnity(),
						Height = height,
						Bounds = new Bounds((min + max) * 0.5f, max - min)
					};
				}
			}, ct);

			await PcgEditorBridge.RunIndexed(owner, 1, _ =>
			{
				var groups = new Dictionary<int2, List<int>>();
				var ordered = new List<int2>();
				for (int i = 0; i < cells.Length; i++)
				{
					if ((i & 1023) == 0)
					{
						ct.ThrowIfCancellationRequested();
					}
					if (!groups.TryGetValue(cells[i], out var rows))
					{
						groups.Add(cells[i], rows = new List<int>());
						ordered.Add(cells[i]);
					}
					rows.Add(i);
				}
				foreach (var cell in ordered)
				{
					var rows = groups[cell];
					for (int start = 0; start < rows.Count; start += cap)
					{
						int count = math.min(cap, rows.Count - start);
						var block = new BrgSpatialBlock
						{
							Cell = cell, Parts = parts, Items = new BrgPlacement[count], Bounds = items[rows[start]].Bounds
						};
						for (int i = 0; i < count; i++)
						{
							if ((i & 1023) == 0)
							{
								ct.ThrowIfCancellationRequested();
							}
							block.Items[i] = items[rows[start + i]];
							block.Bounds.Encapsulate(block.Items[i].Bounds);
						}
						output.Add(block);
					}
				}
			}, ct);
		}
	}
}
