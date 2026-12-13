using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Attributes;
using PCG.Collections;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Masks;
using PCG.Points;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace PCG.SelectPoints
{
	public sealed class WaterCoverageNodeExecutor : PcgAsyncPreviewNodeExecutor<WaterCoverageNode>, IPointsCount, INodeInfo
	{
		private static readonly string[] OutputNames = { nameof(Above), nameof(Below), nameof(Shore), nameof(Outside) };
		public PcgOutput<PcgPointCloud> Above;
		public PcgOutput<PcgPointCloud> Below;
		public PcgOutput<PcgPointCloud> Shore;
		public PcgOutput<PcgPointCloud> Outside;

		private WaterCoveragePreview _preview;
		public override bool CanCache => false;
		public override bool IsEmpty => Above.Collection == null;
		public int PointsCount { get; private set; }
		public bool HasNodeInfo => !IsEmpty;
		public string NodeInfo { get; private set; }

		private WaterSurface Surface => GetInputValue(nameof(Data.WaterSurface),
			GetInputPort(nameof(Data.WaterSurface)).IsConnected ? null : Data.WaterSurface);

		private PaintMaskData[] Masks => Data.Coverage == WaterCoverageMode.Masks
			? GetInputValues(nameof(Data.Mask), Data.Mask) : Array.Empty<PaintMaskData>();

		public override int GetVersionSalt()
		{
			return new WaterSurfaceSources(this, Data.WaterSurface, Data.Coverage, Data.Mask).Hash;
		}

		public override void CollectExternalObjects(List<UnityEngine.Object> result)
		{
			new WaterSurfaceSources(this, Data.WaterSurface, Data.Coverage, Data.Mask, result);
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			var input = GetInputElements<PcgPointCloud>(nameof(Data.Points));
			IReadOnlyList<PcgElement> elements = input.State == PcgInputState.Unconnected
				? new[] { PcgElement.Create(Data.Points) } : input.Elements;
			var mode = Data.Coverage;
			string address = Address.ToKey();
			var clouds = new PcgPointCloud[elements.Count];
			var depths = new float[elements.Count][];
			var batches = new List<(int Element, int Start, int End)>();
			using var scope = OperationScope.Start(this);
			int total = 0;
			for (int i = 0; i < elements.Count; i++)
			{
				var cloud = clouds[i] = (PcgPointCloud)elements[i].Data;
				if (cloud.Attributes.Count != cloud.Count
					|| cloud.Attributes.TryGetColumnType("waterDepth", out var type) && type != PcgAttributeType.Float)
				{
					throw new ArgumentException($"{address} Points element {i}. Supply one attribute row per point and use Float for waterDepth.");
				}
				total += cloud.Count;
				depths[i] = new float[cloud.Count];
				for (int start = 0; start < cloud.Count; start += 1024)
				{
					batches.Add((i, start, math.min(cloud.Count, start + 1024)));
				}
				await scope.Step(ct: ct);
			}
			var water = Surface;
			if (total > 0 && water == null)
			{
				throw new ArgumentException($"{address} Water Surface is required for nonempty Points.");
			}
			float height = water != null ? water.transform.position.y : 0;
			float level = height + GetInputValue(nameof(Data.Offset), Data.Offset);
			float band = GetInputValue(nameof(Data.Band), Data.Band);
			float threshold = mode == WaterCoverageMode.Masks ? GetInputValue(nameof(Data.Threshold), Data.Threshold) : 0;
			if (!math.isfinite(level) || !math.isfinite(band) || band < 0 || !(threshold >= 0 && threshold <= 1))
			{
				throw new ArgumentException($"{address} Supply a finite level, a nonnegative finite Band and a Threshold from 0 to 1.");
			}
			var host = Graph.GetHostTransform();
			float4x4 matrix = host != null ? (float4x4)host.localToWorldMatrix : float4x4.identity;
			var preview = new WaterCoveragePreview(level);
			var masks = new List<PcgMaskPixels>();
			WaterMeshIndex index = null;
			bool flatOnly = false;
			if (total > 0 && mode == WaterCoverageMode.SurfaceMeshes)
			{
				var meshes = new List<(Vector3[], int[], float4x4)>();
				new WaterSurfaceSources(water, meshes, address);
				await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
				{
					index = WaterMeshIndex.Build(address, meshes, height, preview.Contour, out flatOnly, ct);
				}, ct);
			}
			if (total > 0 && mode == WaterCoverageMode.Masks)
			{
				var sources = Masks;
				for (int i = 0; i < sources.Length; i++)
				{
					var mask = sources[i];
					if (mask?.Mask == null || mask.Mask.Texture == null)
					{
						throw new ArgumentException($"{address} Mask element {i}. Supply a mask with a texture.");
					}
					masks.Add(new PcgMaskPixels(mask, $"{address} Mask element {i}"));
					await scope.Step(ct: ct);
				}
				if (masks.Count == 0)
				{
					throw new ArgumentException($"{address} Masks coverage requires a paint mask.");
				}
				await PcgWorkerScheduler.RunWithProgressAsync(this, () => preview.TraceMasks(masks, threshold, ct), ct);
			}

			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, batches.Count, batch =>
			{
				var (element, start, end) = batches[batch];
				for (int row = start; row < end; row++)
				{
					ct.ThrowIfCancellationRequested();
					float3 point = math.transform(matrix, clouds[element][row].Position);
					float depth = level - point.y;
					if (!math.all(math.isfinite(point)) || !math.isfinite(depth))
					{
						throw new ArgumentException($"{address} Points element {element}, row {row}. Expected a finite position and depth.");
					}
					bool covered = mode == WaterCoverageMode.Plane || (mode == WaterCoverageMode.Masks
						? InMasks(point.xz, masks, threshold) : index.Contains(point.xz));
					depths[element][row] = covered ? depth : float.NaN;
				}
			}, ct);

			var leases = new PcgElementLease<PcgPointCloud>[elements.Count, OutputNames.Length];
			try
			{
				for (int i = 0; i < elements.Count; i++)
				{
					for (int port = 0; port < OutputNames.Length; port++)
					{
						leases[i, port] = RentElement<PcgPointCloud>(OutputNames[port], elements[i]);
					}
					await scope.Step(ct: ct);
				}
				await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, clouds.Length, i =>
				{
					for (int port = 0; port < OutputNames.Length; port++)
					{
						var attributes = leases[i, port].Value.Attributes;
						attributes.AppendRows(clouds[i].Attributes, Array.Empty<int>());
						if (port != 3)
						{
							attributes.EnsureColumn<float>("waterDepth");
						}
					}
					for (int row = 0; row < clouds[i].Count; row++)
					{
						ct.ThrowIfCancellationRequested();
						float depth = depths[i][row];
						int port = math.isnan(depth) ? 3 : band > 0 && math.abs(depth) <= band ? 2 : depth > 0 ? 1 : 0;
						var target = leases[i, port].Value;
						target.AppendFrom(clouds[i], row);
						if (port != 3)
						{
							target.Attributes.Set("waterDepth", target.Count - 1, depth);
						}
					}
				}, ct);
				ct.ThrowIfCancellationRequested();
				Above.Release();
				Below.Release();
				Shore.Release();
				Outside.Release();
				var counts = new int[OutputNames.Length];
				for (int i = 0; i < elements.Count; i++)
				{
					for (int port = 0; port < OutputNames.Length; port++)
					{
						counts[port] += leases[i, port].Value.Count;
						leases[i, port].Publish();
					}
				}
				PointsCount = total;
				_preview = preview;
				NodeInfo = $"Above {counts[0]}, below {counts[1]}, shore {counts[2]}, outside {counts[3]}";
				if (flatOnly)
				{
					NodeInfo += "\nMesh heights differ. Depth uses the horizontal water level only.";
				}
			}
			finally
			{
				foreach (var lease in leases)
				{
					lease?.Dispose();
				}
			}
		}

		internal static bool InMasks(float2 point, List<PcgMaskPixels> masks, float threshold)
		{
			foreach (var mask in masks)
			{
				if (mask.TrySample(point, out float value) && value >= threshold)
				{
					return true;
				}
			}
			return false;
		}

		public override void DrawPreview(Transform transform)
		{
			if (!IsEmpty)
			{
				_preview.Draw(transform, Above.Collection, Below.Collection, Shore.Collection, Outside.Collection);
			}
		}
	}
}
