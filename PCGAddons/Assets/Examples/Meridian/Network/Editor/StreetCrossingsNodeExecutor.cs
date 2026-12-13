using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Instances;
using PCG.Points;
using PCG.Splines;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class StreetCrossingsNodeExecutor : PcgAsyncPreviewNodeExecutor<StreetCrossingsNode>, IInstancesNode, INodeInfo
	{
		public PcgOutput<PcgPointCloud> Markings;
		public PcgOutput<PcgPointCloud> Poles;
		public PcgOutput<List<InstanceData>> Results;

		public override bool IsEmpty => Results.Value == null || Results.Value.Count == 0;
		public bool HasNodeInfo => IsComputed;
		public string NodeInfo => IsEmpty ? "No crossings" : $"Crossings {Markings.Value.Count}   Poles {Poles.Value.Count}";

		public override int GetVersionSalt()
		{
			return unchecked(Dependency(Data.CrossingPrefab) * 397 ^ Dependency(Data.SignalPrefab));
		}

		private static int Dependency(GameObject source)
		{
			if (!source)
			{
				return 0;
			}
			string path = AssetDatabase.GetAssetPath(source);
			return string.IsNullOrEmpty(path) ? 0 : AssetDatabase.GetAssetDependencyHash(path).GetHashCode();
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var input = GetInputValue(nameof(Data.Crossings), Data.Crossings);
			var result = new List<InstanceData>();
			using var markings = Markings.RentLease(0);
			using var poles = Poles.RentLease(0);
			if (input != null && input.Count > 0)
			{
				var batch = Build(Data, input, markings.Value, poles.Value, ct);
				if (batch.Markings || batch.Program.Mode != CrossingMode.Uncontrolled)
				{
					result.Add(batch);
				}
			}
			markings.Publish();
			poles.Publish();
			Results.Value = result;
			if (Graph.Host is not IInstanceMakerContainer host || !(PcgGenerationScope.IsGeneratingFor(this) || IsPreviewLocal || IsPreviewGlobal))
			{
				return;
			}
			var key = Address.ToKey();
			if (host.HasOwnedObjects(key))
			{
				await host.RemoveInstances(key, ct);
			}
			if (result.Count > 0)
			{
				host.Begin();
				try
				{
					await host.AddInstances(key, "Crossings " + Data.NodeId, result, ct);
				}
				finally
				{
					host.End();
				}
			}
			host.SetGeneratedVersion(key, EffectiveVersion, result.Count == 0);
		}

		public static CrossingBatch Build(StreetCrossingsNode settings, PcgPointCloud input, PcgPointCloud markings,
			PcgPointCloud poles, CancellationToken ct)
		{
			var program = settings.Program();
			bool controlled = program.Mode != CrossingMode.Uncontrolled;
			if (controlled)
			{
				program.Validate();
				if (!settings.SignalPrefab)
				{
					throw new ArgumentException("Assign a signal prefab or select Uncontrolled.");
				}
			}
			bool separate = input.Attributes.Get<int>("separate", 0) != 0;
			if (separate != (bool)settings.CrossingPrefab)
			{
				throw new ArgumentException("Pair Separate Markings on Street Network with a Crossing Prefab here. Disable both to keep the generated stripes.");
			}
			if (settings.ReferenceSize.x <= 0 || settings.ReferenceSize.y <= 0 || math.cmin((float3)settings.CrossingScale) <= 0 ||
				math.cmin((float3)settings.SignalScale) <= 0 || settings.Stagger < 0)
			{
				throw new ArgumentException("Use positive source dimensions and scales, and non-negative stagger.");
			}
			var batch = new CrossingBatch
			{
				Program = program,
				Crossings = new CrossingSite[input.Count],
				Markings = settings.CrossingPrefab,
				Signal = settings.SignalPrefab,
				MarkingTransforms = new Matrix4x4[input.Count],
				PoleTransforms = new Matrix4x4[controlled ? 2 * input.Count : 0]
			};
			for (int i = 0; i < input.Count; i++)
			{
				ct.ThrowIfCancellationRequested();
				var p = input[i];
				float width = input.Attributes.Get<float>("width", i);
				float paving = input.Attributes.Get<float>("paving", i);
				float sidewalk = input.Attributes.Get<float>("sidewalk", i);
				var facing = Quaternion.Euler(0, p.Angle, 0);
				var across = facing * Vector3.right;
				var center = (Vector3)p.Position;
				float random = (math.hash((int2)math.round(p.Position.xz * 10)) & 0xffffu) / 65535f;
				var site = new CrossingSite
				{
					Center = center,
					Across = across,
					Width = width,
					Offset = settings.Offset + random * settings.Stagger
				};
				batch.Crossings[i] = site;
				var fit = new Vector3(width / settings.ReferenceSize.x, 1, 3.6f / settings.ReferenceSize.y);
				var rotation = Quaternion.Euler(settings.CrossingRotation);
				var transform = Matrix4x4.TRS(center + facing * settings.CrossingOffset, facing, fit) *
					Matrix4x4.TRS(Vector3.zero, rotation, settings.CrossingScale);
				if (separate)
				{
					transform *= Matrix4x4.TRS(Vector3.zero, batch.Markings.transform.localRotation, batch.Markings.transform.localScale);
				}
				batch.MarkingTransforms[i] = transform;
				Append(markings, transform, i, width);
				if (!controlled)
				{
					continue;
				}
				for (int side = 0; side < 2; side++)
				{
					var look = facing * Quaternion.Euler(0, side * 180, 0);
					var local = new Vector3(-.5f * width - Mathf.Min(.88f, sidewalk * .29f), paving, 3.25f);
					var position = center + look * (local + settings.SignalOffset);
					var template = batch.Signal.transform;
					var orientation = look * Quaternion.Euler(settings.SignalRotation) * template.localRotation;
					var scale = Vector3.Scale(settings.SignalScale, template.localScale);
					var matrix = Matrix4x4.TRS(position, orientation, scale);
					batch.PoleTransforms[2 * i + side] = matrix;
					Append(poles, matrix, i, width);
				}
			}
			return batch;
		}

		private static void Append(PcgPointCloud cloud, Matrix4x4 matrix, int crossing, float width)
		{
			int index = cloud.Count;
			cloud.Add(new PointData
			{
				Position = (Vector3)matrix.GetColumn(3),
				Angle = matrix.rotation.eulerAngles.y,
				Scale = matrix.lossyScale.y,
				Normal = matrix.rotation * Vector3.up,
				Density = 1
			});
			cloud.Attributes.Set("crossing", index, crossing);
			cloud.Attributes.Set("width", index, width);
			cloud.Attributes.Set("scale3", index, (float3)matrix.lossyScale);
			cloud.Attributes.Set("forward", index, (float3)(matrix.rotation * Vector3.forward));
		}

		public async UniTask ClearInstancesAsync(CancellationToken ct = default)
		{
			if (Graph.Host is IInstanceMakerContainer host && host.HasOwnedObjects(Address.ToKey()))
			{
				await host.RemoveInstances(Address.ToKey(), ct);
			}
			LastComputedVersion = 0;
		}

		public override void DrawPreview(Transform transform)
		{
			if (!IsEmpty)
			{
				var options = GetGizmosOptions();
				GizmosUtility.DrawPoints(this, Markings.Value, options, transform);
				GizmosUtility.DrawPoints(this, Poles.Value, options, transform);
			}
		}
	}
}
