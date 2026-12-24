using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Splines;
using PCG.Splines.Utilities;
using PCG.Utilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.Splines;
using Object = UnityEngine.Object;

namespace PCG.Terrain
{
	public abstract class TerrainLayerExecutor<T> : PcgAsyncPreviewNodeExecutor<T>, INodeInfo where T : TerrainLayerNode
	{
		public PcgOutput<PcgTerrainPatch> Layer;
		private TerrainPreview _preview;
		public override bool CanCache => false;
		public override bool IsEmpty => Layer.Value == null;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }

		protected virtual TerrainLayer Paint => null;
		protected virtual PcgTerrainChannel Channel => PcgTerrainChannel.Height;
		protected virtual PcgTerrainHeightMode HeightMode => PcgTerrainHeightMode.Alpha;
		protected virtual PcgTerrainHoleMode HoleMode => PcgTerrainHoleMode.Cut;
		protected virtual PcgTerrainSplatMode SplatMode => PcgTerrainSplatMode.Alpha;
		protected virtual float Falloff => 0;
		protected virtual float HeightOffset => 0;
		protected virtual float Opacity => 1;
		protected virtual float[] Profile => Array.Empty<float>();
		protected virtual bool BySlope => false;
		protected virtual bool Whole => BySlope;
		protected virtual Vector2 Degrees => default;
		protected virtual float Feather => 0;
		protected abstract UniTask<List<TerrainBrush>> Brushes(CancellationToken ct);

		protected virtual TerrainField Field(TerrainData source, Vector3 origin, IReadOnlyList<TerrainBrush> brushes)
		{
			return null;
		}

		private PcgTerrainTile Previous => GetInputValue(nameof(Data.PreviousTile), Data.PreviousTile);
		private TerrainData Source => Previous?.Surface ?? GetInputValue(nameof(Data.Terrain), Data.Terrain);
		private TerrainData Authored => TerrainInput.Authored(GetInputPort(nameof(Data.PreviousTile)), GetInputPort(nameof(Data.Terrain)), Data.Terrain);

		public override int GetVersionSalt()
		{
			int salt = TerrainInput.Version(Authored, Paint);
			return Data is TerrainBankNode ? unchecked(397 * salt ^ 2) : salt;
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			TerrainInput.Collect(Authored, Paint, result);
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			Layer.Value = null;
			_preview = null;
			NodeInfo = null;
			if (!Data.Enabled)
			{
				NodeInfo = "Disabled";
				return;
			}
			var previous = Previous;
			if (previous != null && !previous.IsCurrent)
			{
				throw new InvalidOperationException("Recompute the previous terrain stage before reading it.");
			}
			var source = Source;
			if (source == null)
			{
				NodeInfo = "Connect terrain data.";
				return;
			}
			var paint = Paint;
			string guid = "";
			var channel = Channel;
			if (channel == PcgTerrainChannel.Splat)
			{
				if (paint == null || !AssetDatabase.IsMainAsset(paint))
				{
					NodeInfo = "Select a saved Terrain Layer.";
					return;
				}
				guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(paint));
			}
			var order = new PcgTerrainOrder(GetInputValue(nameof(Data.Stage), Data.Stage),
				GetInputValue(nameof(Data.Priority), Data.Priority), Address.ToKey());
			var origin = previous?.Origin ?? GetInputValue(nameof(Data.Offset), Data.Offset);
			int resolution = channel == PcgTerrainChannel.Height ? source.heightmapResolution :
				channel == PcgTerrainChannel.Splat ? source.alphamapResolution : source.holesResolution;
			var size = source.size;
			var grid = PcgTerrainGrid.Create(origin.x, origin.z, size.x, size.z, resolution, channel != PcgTerrainChannel.Height);
			float falloff = Falloff;
			float offset = HeightOffset;
			float opacity = Opacity;
			var profile = Profile;
			var heightMode = HeightMode;
			var holeMode = HoleMode;
			var splatMode = SplatMode;
			bool slope = BySlope;
			bool whole = Whole;
			var degrees = Degrees;
			float feather = Feather;
			int salt = TerrainInput.Version(source, paint);
			var brushes = await Brushes(ct);
			var field = Field(source, origin, brushes);
			var heights = slope ? source.GetHeights(0, 0, source.heightmapResolution, source.heightmapResolution) : null;
			var work = new PcgTerrainWork(ct, () => PcgComputeSystem.ReportProgress(this));
			TerrainGrading grading = null;
			if (Data is TerrainBankNode shape)
			{
				float width = GetInputValue(nameof(shape.ChannelWidth), shape.ChannelWidth);
				float blend = GetInputValue(nameof(shape.BankBlend), shape.BankBlend);
				float side = 0;
				float limit = 0;
				if (shape is TerrainGradingNode grade)
				{
					side = GetInputValue(nameof(grade.SideSlope), grade.SideSlope);
					limit = GetInputValue(nameof(grade.ShoulderLimit), grade.ShoulderLimit);
				}
				float distance = 0;
				float freeboard = 0;
				bool fit = Data is FlattenAroundPointsNode && heightMode != PcgTerrainHeightMode.Add;
				if (Data is FlattenAroundPointsNode sites)
				{
					distance = GetInputValue(nameof(sites.FloodDistance), sites.FloodDistance);
					freeboard = GetInputValue(nameof(sites.Freeboard), sites.Freeboard);
				}
				var rivers = await RiverBrushes(width, size, source.heightmapResolution - 1, ct);
				var surface = side > 0 && falloff > 0 && limit > falloff && heightMode != PcgTerrainHeightMode.Add
					? source.GetHeights(0, 0, resolution, resolution) : null;
				grading = new TerrainGrading(rivers, blend, distance, freeboard, side, limit, surface, origin.y, size.y);
				if (fit && rivers.Count > 0)
				{
					await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
					{
						grading.FitSites(brushes, offset, work);
						return true;
					}, ct);
				}
			}
			var raster = await PcgWorkerScheduler.RunWithProgressAsync(this,
				() => new TerrainRaster(grid, resolution, brushes, falloff, offset, heightMode, profile, whole, work, grading), ct);
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, raster.BandCount, band =>
			{
				if (field != null)
				{
					field.Band(raster, band, work);
				}
				else if (slope)
				{
					raster.SlopeBand(band, heights, size, degrees, feather, work);
				}
				else
				{
					raster.PaintBand(band, work);
				}
			}, ct);
			var patch = await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				switch (channel)
				{
					case PcgTerrainChannel.Height:
						return PcgTerrainLayerPayload.Height(order, raster.Window, raster.Meters, raster.Mask, heightMode, opacity, work);
					case PcgTerrainChannel.Splat:
						return PcgTerrainLayerPayload.Splat(order, raster.Window, guid, raster.Mask, splatMode, opacity, work);
					default:
						return PcgTerrainLayerPayload.Holes(order, raster.Window, raster.Mask, holeMode, work);
				}
			}, ct);
			ct.ThrowIfCancellationRequested();
			_preview = new TerrainPreview(source, origin, grid, raster.Window, patch);
			Layer.Value = new PcgTerrainPatch(source, origin, paint, patch, salt);
			NodeInfo = $"{channel} · {patch.Bounds.width} × {patch.Bounds.height}";
		}

		protected async UniTask<List<TerrainBrush>> Centers(Vector3 fallback, float radius, CancellationToken ct)
		{
			var brushes = new List<TerrainBrush>();
			if (GetInputPort("Points").Connections.Count == 0)
			{
				brushes.Add(new TerrainBrush(fallback, fallback, radius, radius));
				return brushes;
			}
			using var scope = OperationScope.Start(this);
			foreach (var cloud in GetInputValues<PcgPointCloud>("Points"))
			{
				if (cloud == null)
				{
					continue;
				}
				for (int i = 0; i < cloud.Count; i++)
				{
					var point = cloud[i];
					float scaled = radius * Math.Abs(point.Scale);
					brushes.Add(new TerrainBrush(point.Position, point.Position, scaled, scaled));
					if (scope.ShouldYield(ct: ct))
					{
						await scope.YieldAsync(ct);
					}
				}
			}
			return brushes;
		}

		private async UniTask<List<TerrainBrush>> RiverBrushes(float width, Vector3 size, int cells, CancellationToken ct)
		{
			using var scope = OperationScope.Start(this);
			return await TerrainChannels.ReadAsync(GetInputValues<PcgSplineSet>(nameof(TerrainBankNode.Channels)),
				width, size.x / cells, size.z / cells, scope, ct);
		}

		protected async UniTask<List<TerrainBrush>> Corridors(float width, bool channel, int segments, CancellationToken ct, float smoothing = 0)
		{
			if (segments < 2 || segments > 4096)
			{
				throw new ArgumentOutOfRangeException(nameof(segments), "Use 2 to 4096 samples per curve.");
			}
			var brushes = new List<TerrainBrush>();
			using var scope = OperationScope.Start(this);
			if (!float.IsFinite(smoothing) || smoothing < 0)
			{
				throw new ArgumentException("Use a nonnegative smoothing distance.");
			}
			var ranges = new List<(int Start, bool Closed)>();
			foreach (var set in GetInputValues<PcgSplineSet>("Splines"))
			{
				if (set == null)
				{
					continue;
				}
				foreach (var spline in set.Splines)
				{
					if (spline.Count < 2)
					{
						continue;
					}
					SplinesCache.GetCachedPositions(spline, segments, out var positions);
					if (smoothing > 0)
					{
						ranges.Add((brushes.Count, spline.Closed));
					}
					var times = channel ? NormalizedTimes(spline, positions, segments) : null;
					float r = Width(0);
					for (int i = 1; i < positions.Length; i++)
					{
						int sample = i % segments;
						float next = Width(i);
						if (sample > 0)
						{
							brushes.Add(new TerrainBrush(positions[i - 1], positions[i], r, next));
						}
						r = next;
						if (scope.ShouldYield(ct: ct))
						{
							await scope.YieldAsync(ct);
						}
					}

					float Width(int index)
					{
						if (!channel)
						{
							return width * 0.5f;
						}
						return SplineWidthUtility.Evaluate(spline, times[index], width) * 0.5f;
					}
				}
			}
			if (ranges.Count > 0)
			{
				var work = new PcgTerrainWork(ct, () => PcgComputeSystem.ReportProgress(this));
				await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
				{
					for (int i = ranges.Count - 1; i >= 0; i--)
					{
						var range = ranges[i];
						int end = i + 1 < ranges.Count ? ranges[i + 1].Start : brushes.Count;
						RoadProfile.Smooth(brushes, range.Start, range.Closed, smoothing, work, end);
					}
					return true;
				}, ct);
			}
			return brushes;
		}

		private static float[] NormalizedTimes(Spline spline, Vector3[] positions, int segments)
		{
			var times = new float[positions.Length];
			float length = spline.GetLength();
			if (length <= 0)
			{
				return times;
			}
			float start = 0;
			for (int first = 0; first < positions.Length; first += segments)
			{
				float chord = 0;
				for (int i = first + 1; i < first + segments; i++)
				{
					chord += Vector3.Distance(positions[i - 1], positions[i]);
					times[i] = chord;
				}
				float curve = spline.GetCurveLength(first / segments);
				float scale = chord > 0 ? curve / chord : 0;
				for (int i = first; i < first + segments; i++)
				{
					times[i] = Mathf.Clamp01((start + times[i] * scale) / length);
				}
				start += curve;
			}
			return times;
		}

		public override void DrawPreview(Transform transform)
		{
			if (!IsEmpty)
			{
				_preview.Draw(GetGizmosOptions().Color);
			}
		}
	}
}
