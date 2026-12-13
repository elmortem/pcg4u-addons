using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Instances;
using PCG.Points;
using PCG.Splines;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class PlaceGroupNodeExecutor : PcgAsyncPreviewNodeExecutor<PlaceGroupNode>, IInstancesNode, INodeInfo
	{
		public PcgOutput<List<InstanceData>> Results;
		private PcgPort _placedModel;
		private PcgPort _placedProxy;
		private int _modelVersion;
		private int _distanceVersion;
		private float _height;
		private bool _smooth;
		private bool _canMove;
		public override bool IsEmpty => Results.Value == null || Results.Value.Count == 0;
		public bool HasNodeInfo => IsComputed;
		public string NodeInfo => IsEmpty ? "Empty" : $"Placed {((GroupBatch)Results.Value[0]).Placements.Length}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			PcgComputeSystem.ReportProgress(this);
			var result = new List<InstanceData>();
			if (Data.Enabled)
			{
				var points = GetInputValue(nameof(Data.Sites), Data.Sites);
				var parts = GetInputValue(nameof(Data.Model), Data.Model);
				if (points != null && parts != null && parts.Count > 0)
				{
					var lanes = GetInputValue(nameof(Data.Lanes), Data.Lanes);
					var routes = points.Attributes.GetColumn<int>("route");
					var distances = points.Attributes.GetColumn<float>("distance");
					var periods = points.Attributes.GetColumn<float>("routePeriod");
					var travel = new TravelSampler();
					var transforms = new List<Matrix4x4>();
					var slopes = points.Attributes.GetColumn<float>("pitchDegrees");
					var heights = points.Attributes.GetColumn<float>("heightScale");
					var ids = points.Attributes.GetColumn<int>("model");
					if (ids == null && points.Count > 0)
					{
						throw new System.ArgumentException("Connect Sites with a model attribute.");
					}
					for (int i = 0; i < points.Count; i++)
					{
						ct.ThrowIfCancellationRequested();
						if (ids.Values[i] == Data.ModelId)
						{
							if (lanes != null && routes != null && distances != null && Data.TravelSpeed > 0)
							{
								travel.Append(lanes, routes.Values[i], distances.Values[i], periods == null ? 0 : periods.Values[i]);
							}
							var point = points[i];
							var p = point.Position;
							float height = heights == null ? 1 : heights.Values[i];
							transforms.Add(Matrix4x4.TRS(new Vector3(p.x, p.y, p.z), Quaternion.Euler(slopes == null ? 0 : slopes.Values[i], point.Angle, 0), new Vector3(1, height, 1) * point.Scale));
						}
					}
					if (transforms.Count > 0)
					{
						var batch = new GroupBatch { Parts = parts.Cast<MeshInstanceData>().ToArray(), Placements = transforms.ToArray(), SmoothSeams = Data.SmoothSeams };
						var distant = GetInputValue(nameof(Data.Distance), Data.Distance);
						if (distant != null && distant.Count > 0)
						{
							batch.DistantParts = distant.Cast<MeshInstanceData>().ToArray();
							batch.RelativeHeight = Data.RelativeHeight;
						}
						batch.BodyScale = Data.BodyScale;
						batch.CurbHeight = Data.CurbHeight;
						batch.WheelPivot = Data.WheelPivot;
						batch.WheelRim = Data.WheelRim;
						batch.WheelTyre = Data.WheelTyre;
						travel.Store(batch, Data.TravelSpeed, Data.Stride);
						result.Add(batch);
					}
				}
			}
			Results.Value = result;
			if (Graph.Host is not IInstanceMakerContainer host || !(PcgGenerationScope.IsGeneratingFor(this) || IsPreviewLocal || IsPreviewGlobal))
			{
				return;
			}
			var output = GetOutputPort(nameof(Data.Results));
			if (!IsPreviewLocal && !IsPreviewGlobal && output.IsConnected && output.GetConnections().All(port => port.Owner is ScatterGroupsNodeExecutor))
			{
				return;
			}
			await PlaceAsync(host, ct);
		}

		internal async UniTask PlaceAsync(IInstanceMakerContainer host, CancellationToken ct)
		{
			var result = Results.Value;
			var key = Address.ToKey();
			var batch = result.Count > 0 ? (GroupBatch)result[0] : null;
			var model = GetInputPort(nameof(Data.Model));
			var distance = GetInputPort(nameof(Data.Distance));
			bool reusable = batch != null && batch.Travel == null && model.IsConnected && (distance.IsConnected || batch.DistantParts == null);
			int version = reusable ? model.Connection.Owner.EffectiveVersion : 0;
			int proxy = reusable && distance.IsConnected ? distance.Connection.Owner.EffectiveVersion : 0;
			if (reusable && _canMove && model.Connection == _placedModel && distance.Connection == _placedProxy
				&& version == _modelVersion && proxy == _distanceVersion && _height == batch.RelativeHeight && _smooth == batch.SmoothSeams)
			{
				foreach (var maker in host.InstanceMakers)
				{
					if (maker is SharedGroupMaker shared && shared.TryReposition(key, batch.Placements))
					{
						host.SetGeneratedVersion(key, EffectiveVersion, false);
						return;
					}
				}
			}
			_canMove = false;
			if (host.HasOwnedObjects(key))
			{
				await host.RemoveInstances(key, ct);
			}
			if (result.Count > 0)
			{
				host.Begin();
				try
				{
					await host.AddInstances(key, batch.Parts[0].Name, result, ct);
					_placedModel = model.Connection;
					_placedProxy = distance.Connection;
					_modelVersion = version;
					_distanceVersion = proxy;
					_height = batch.RelativeHeight;
					_smooth = batch.SmoothSeams;
					_canMove = reusable;
				}
				finally
				{
					host.End();
					PcgComputeSystem.ReportProgress(this);
				}
			}
			host.SetGeneratedVersion(key, EffectiveVersion, result.Count == 0);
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
			if (IsEmpty)
			{
				return;
			}
			var placements = ((GroupBatch)Results.Value[0]).Placements;
			var color = Gizmos.color;
			Gizmos.color = GetGizmosOptions().Color;
			int step = Mathf.Max(1, (placements.Length + 511) / 512);
			for (int i = 0; i < placements.Length; i += step)
			{
				var p = transform.TransformPoint(placements[i].GetColumn(3));
				Gizmos.DrawLine(p, p + Vector3.up * .25f);
			}
			Gizmos.color = color;
		}
	}
}
