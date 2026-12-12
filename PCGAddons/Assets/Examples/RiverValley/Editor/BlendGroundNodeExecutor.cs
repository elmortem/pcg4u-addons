using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Instances;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class BlendGroundNodeExecutor : PcgAsyncPreviewNodeExecutor<BlendGroundNode>
	{
		public PcgOutput<List<MeshInstanceData>> Results;
		public override bool IsEmpty => Results.Value == null || Results.Value.Count == 0;

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var source = GetInputValue(nameof(Data.Geometry), Data.Geometry);
			var material = GetInputValue(nameof(Data.Material), Data.Material);
			var result = new List<MeshInstanceData>();
			if (source != null && source.Count > 0)
			{
				if (!material || !material.IsKeywordEnabled("_LAYER_MASK_VERTEX_COLOR_MUL") || !material.IsKeywordEnabled("_LAYEREDLIT_4_LAYERS"))
				{
					throw new ArgumentException("Use HDRP Layered Lit with 4 layers and Vertex Color Mode set to Multiply.");
				}
				var layers = new[] { Data.Layer1.ToArray(), Data.Layer2.ToArray(), Data.Layer3.ToArray() };
				int passes = Data.BlendPasses;
				var work = new GeometryWork(ct, () => PcgComputeSystem.ReportProgress(this));
				var weights = await PcgWorkerScheduler.RunWithProgressAsync(this, () => Blend(source, layers, passes, work), ct);
				var model = new LayeredMesh
				{
					Name = Data.Name, Material = material, Vertices = source.Vertices, Triangles = source.Triangles,
					Uvs = source.Uvs, Weights = weights
				};
				typeof(MeshInstanceData).GetField("Colors")?.SetValue(model, weights);
				result.Add(model);
			}
			Results.Value = result;
		}

		public static Color32[] Blend(GeometryMesh source, int[][] layers, int passes, GeometryWork work)
		{
			if (layers.Length != 3 || passes < 0 || passes > 12)
			{
				throw new ArgumentException("Set three mask channels and 0 to 12 smoothing passes.");
			}
			var palette = new Dictionary<int, float3>();
			for (int i = 0; i < layers.Length; i++)
			{
				var color = float3.zero;
				color[i] = 1;
				foreach (int id in layers[i])
				{
					if (!palette.TryAdd(id, color))
					{
						throw new ArgumentException($"Surface {id} appears in more than one channel.");
					}
				}
			}
			var tags = source.Attributes.GetColumn<int>(GeometryMesh.Surface);
			var indices = source.Triangles;
			int n = source.Vertices.Length;
			var field = new float3[n];
			var degree = new int[n];
			var next = new float3[n];
			for (int i = 0; i < source.Count; i++)
			{
				work.Step();
				palette.TryGetValue(tags == null ? 0 : tags.Values[i], out var color);
				for (int j = 0; j < 3; j++)
				{
					int v = indices[i * 3 + j];
					field[v] += color;
					degree[v]++;
				}
			}
			for (int i = 0; i < n; i++)
			{
				work.Step();
				field[i] /= math.max(1, degree[i]);
			}
			for (int pass = 0; pass < passes; pass++)
			{
				Array.Clear(next, 0, n);
				for (int i = 0; i < indices.Length; i += 3)
				{
					work.Step();
					int a = indices[i];
					int b = indices[i + 1];
					int c = indices[i + 2];
					var sum = field[a] + field[b] + field[c];
					next[a] += sum;
					next[b] += sum;
					next[c] += sum;
				}
				for (int i = 0; i < n; i++)
				{
					work.Step();
					next[i] /= 3 * math.max(1, degree[i]);
				}
				(field, next) = (next, field);
			}
			var result = new Color32[n];
			for (int i = 0; i < n; i++)
			{
				work.Step();
				var rgb = (int3)math.round(math.saturate(field[i]) * 255f);
				int green = math.min(rgb.y, 255 - rgb.x);
				int blue = math.min(rgb.z, 255 - rgb.x - green);
				result[i] = new Color32((byte)rgb.x, (byte)green, (byte)blue, 255);
			}
			return result;
		}

		public override void DrawPreview(Transform transform)
		{
			if (!IsEmpty)
			{
				var ground = (LayeredMesh)Results.Value[0];
				var color = Gizmos.color;
				int stride = math.max(1, (ground.Vertices.Length + 1023) / 1024);
				for (int i = 0; i < ground.Vertices.Length; i += stride)
				{
					Gizmos.color = ground.Weights[i];
					var p = transform.TransformPoint(ground.Vertices[i]);
					Gizmos.DrawLine(p, p + Vector3.up * .16f);
				}
				Gizmos.color = color;
			}
		}
	}
}
