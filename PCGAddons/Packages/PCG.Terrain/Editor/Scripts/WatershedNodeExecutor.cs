using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Splines;
using PCG.Splines.Utilities;
using PCG.Terrains;
using PCG.Utilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.Splines;
using Object = UnityEngine.Object;

namespace PCG.Terrain
{
	public sealed class WatershedNodeExecutor : PcgAsyncPreviewNodeExecutor<WatershedNode>, INodeInfo
	{
		public PcgOutput<PcgTerrainPatch> Layer;
		public PcgOutput<PcgSplineSet> Channels;
		public PcgOutput<PcgTerrainPatch> GravelLayer;
		public PcgOutput<PcgTerrainPatch> StoneLayer;
		public PcgOutput<PcgTerrainPatch> SiltLayer;
		private TerrainPreview _preview;
		private PcgTerrainTile Previous => GetInputValue(nameof(Data.PreviousTile), Data.PreviousTile);
		private TerrainData Source => Previous?.Surface ?? GetInputValue(nameof(Data.Terrain), Data.Terrain);
		private Texture2D Rock => GetInputValue(nameof(Data.RockHeight), Data.RockHeight);
		public override bool CanCache => false;
		public override bool IsEmpty => Layer.Value == null && Channels.Value == null;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }

		public override int GetVersionSalt()
		{
			var source = GetInputPort(nameof(Data.PreviousTile)).IsConnected || GetInputPort(nameof(Data.Terrain)).IsConnected ? null : Data.Terrain;
			int salt = unchecked(3 * 397 ^ TerrainInput.Version(source, null));
			salt = unchecked(salt * 397 ^ PaintVersion(Data.Gravel));
			salt = unchecked(salt * 397 ^ PaintVersion(Data.Silt));
			salt = unchecked(salt * 397 ^ PaintVersion(Data.Stone));
			var rock = GetInputPort(nameof(Data.RockHeight)).IsConnected ? null : Data.RockHeight;
			if (rock != null)
			{
				salt = unchecked(salt * 397 ^ rock.imageContentsHash.GetHashCode() ^ (int)rock.updateCount ^ EditorUtility.GetDirtyCount(rock));
			}
			return salt;
		}

		private static int PaintVersion(TerrainLayer layer)
		{
			return layer == null ? 0 : PcgTerrainContentVersion.Get(layer);
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			var source = GetInputPort(nameof(Data.PreviousTile)).IsConnected || GetInputPort(nameof(Data.Terrain)).IsConnected ? null : Data.Terrain;
			TerrainInput.Collect(source, Data.Gravel, result);
			if (Data.Stone != null)
			{
				result.Add(Data.Stone);
			}
			if (Data.Silt != null)
			{
				result.Add(Data.Silt);
			}
			var rock = GetInputPort(nameof(Data.RockHeight)).IsConnected ? null : Data.RockHeight;
			if (rock != null)
			{
				result.Add(rock);
			}
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			Channels.Value = null;
			Layer.Value = GravelLayer.Value = StoneLayer.Value = SiltLayer.Value = null;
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
				throw new InvalidOperationException("Recompute the previous terrain stage first.");
			}
			float width = GetInputValue(nameof(Data.Width), Data.Width);
			if (!float.IsFinite(width) || width <= 0)
			{
				throw new ArgumentException("Use a positive finite river width.");
			}
			float gap = GetInputValue(nameof(Data.JoinDistance), Data.JoinDistance);
			float tolerance = GetInputValue(nameof(Data.JoinHeight), Data.JoinHeight);
			var work = new PcgTerrainWork(ct, () => PcgComputeSystem.ReportProgress(this));
			var channels = new PcgSplineSet();
			var current = await Sample(nameof(Data.Rivers), width, channels, ct);
			int joins = await PcgWorkerScheduler.RunWithProgressAsync(this, () => WatershedPath.Resolve(current, gap, tolerance, work), ct);
			using (var scope = OperationScope.Start(this))
			{
				for (int i = 0; i < current.Count; i++)
				{
					ct.ThrowIfCancellationRequested();
					channels[i] = current[i].Channel(work);
					await scope.Step(ct: ct);
				}
			}
			var source = Source;
			if (source == null)
			{
				ct.ThrowIfCancellationRequested();
				Channels.Value = channels;
				NodeInfo = $"Channels {channels.Count} · joins {joins} · connect terrain data to carve";
				return;
			}
			var texture = Rock;
			if (texture != null && !texture.isReadable)
			{
				throw new ArgumentException("Enable Read/Write on the rock height texture. Use a single linear channel.");
			}
			ct.ThrowIfCancellationRequested();
			var origin = previous?.Origin ?? GetInputValue(nameof(Data.Offset), Data.Offset);
			var order = new PcgTerrainOrder(GetInputValue(nameof(Data.Stage), Data.Stage),
				GetInputValue(nameof(Data.Priority), Data.Priority), Address.ToKey());
			var layers = new[] { Data.Gravel, Data.Stone, Data.Silt };
			var guids = new string[3];
			for (int i = 0; i < layers.Length; i++)
			{
				if (layers[i] == null)
				{
					continue;
				}
				if (!AssetDatabase.IsMainAsset(layers[i]))
				{
					throw new ArgumentException("Save each terrain layer as an asset.");
				}
				guids[i] = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(layers[i]));
			}
			var old = await Sample(nameof(Data.FormerChannels), width, null, ct);
			int n = source.heightmapResolution;
			int m = source.alphamapResolution;
			var size = source.size;
			int salt = GetVersionSalt();
			float depth = GetInputValue(nameof(Data.Depth), Data.Depth);
			float bank = GetInputValue(nameof(Data.BankWidth), Data.BankWidth);
			float strength = GetInputValue(nameof(Data.RainCut), Data.RainCut);
			float catchment = GetInputValue(nameof(Data.Catchment), Data.Catchment);
			float scale = GetInputValue(nameof(Data.RockScale), Data.RockScale);
			float cut = GetInputValue(nameof(Data.RockCut), Data.RockCut);
			float fill = Data.Infill;
			float sediment = Data.Sediment;
			float bias = Data.BendBias;
			int w = texture == null ? 0 : texture.width;
			int h = texture == null ? 0 : texture.height;
			int mip = 0;
			while (Math.Max(w, h) > 2048 && mip + 1 < texture.mipmapCount)
			{
				mip++;
				w = Math.Max(1, w / 2);
				h = Math.Max(1, h / 2);
			}
			if (Math.Max(w, h) > 4096)
			{
				throw new ArgumentException("Enable mipmaps on the rock height texture or reduce its size to 4096.");
			}
			var pixels = texture == null ? null : texture.GetPixels(mip);
			var heights = source.GetHeights(0, 0, n, n);
			var patches = await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				var rock = pixels == null ? null : new RockField(w, h, pixels);
				var grid = new WatershedGrid(heights, origin, size);
				var basin = new Watershed(grid, work);
				basin.Erode(WatershedPath.Reaches(current, work), WatershedPath.Reaches(old, work), depth, bank,
					bias, fill, rock, scale, cut, strength, catchment, sediment);
				var outputs = new PcgTerrainLayerPayload[4];
				outputs[0] = PcgTerrainLayerPayload.Height(order, new RectInt(0, 0, n, n), grid.Height, grid.Change, work: work);
				var fields = new[] { grid.Gravel, grid.Stone, grid.Silt };
				for (int i = 0; i < fields.Length; i++)
				{
					if (guids[i] != null)
					{
						var paintOrder = new PcgTerrainOrder(order.Stage, order.Priority, order.Id + "/paint" + i);
						outputs[i + 1] = PcgTerrainLayerPayload.Splat(paintOrder, new RectInt(0, 0, m, m), guids[i],
							grid.Paint(fields[i], m, work), work: work);
					}
				}
				return outputs;
			}, ct);
			ct.ThrowIfCancellationRequested();
			var indices = PcgTerrainGrid.Create(origin.x, origin.z, size.x, size.z, n, false);
			_preview = new TerrainPreview(source, origin, indices, patches[0].Bounds, patches[0]);
			Layer.Value = new PcgTerrainPatch(source, origin, null, patches[0], salt);
			GravelLayer.Value = Paint(0);
			StoneLayer.Value = Paint(1);
			SiltLayer.Value = Paint(2);
			Channels.Value = channels;
			NodeInfo = $"Grid {n} × {n} · channels {channels.Count} · joins {joins} · former {old.Count}";

			PcgTerrainPatch Paint(int i)
			{
				return patches[i + 1] == null ? null : new PcgTerrainPatch(source, origin, layers[i], patches[i + 1], salt);
			}
		}

		private async UniTask<List<WatershedPath>> Sample(string port, float width, PcgSplineSet rows, CancellationToken ct)
		{
			var list = new List<WatershedPath>();
			using var scope = OperationScope.Start(this);
			foreach (var set in GetInputValues<PcgSplineSet>(port))
			{
				if (set == null)
				{
					continue;
				}
				for (int row = 0; row < set.Count; row++)
				{
					var spline = set[row];
					if (spline.Count < 2)
					{
						continue;
					}
					float length = spline.GetLength();
					if (!float.IsFinite(length))
					{
						throw new ArgumentException($"{port} spline {row} has a non-finite length.");
					}
					if (length <= .001f)
					{
						continue;
					}
					var points = new List<Vector3>(spline.Count + 1);
					var radii = new List<float>(spline.Count + 1);
					bool perKnot = spline.TryGetFloatData(SplineWidthUtility.DataKey, out var widths) &&
						widths != null && widths.Count == spline.Count && widths.PathIndexUnit == PathIndexUnit.Normalized;
					float offset = 0;
					int curves = spline.Closed ? spline.Count : spline.Count - 1;
					for (int index = 0; index < curves; index++)
					{
						var curve = spline.GetCurve(index);
						float arc = spline.GetCurveLength(index);
						int next = (index + 1) % spline.Count;
						bool sampled = perKnot && Mathf.Abs(widths[index].Index - offset / length) <= .0000001f &&
							(next == 0 || Mathf.Abs(widths[next].Index - (offset + arc) / length) <= .0000001f) &&
							WatershedPath.IsSampledEdge(spline[index], spline[next]);
						int steps = 1;
						if (!sampled)
						{
							float first = SplineWidthUtility.Evaluate(spline, offset / length, width);
							float middle = SplineWidthUtility.Evaluate(spline, (offset + arc * .5f) / length, width);
							float last = SplineWidthUtility.Evaluate(spline, (offset + arc) / length, width);
							float spacing = Mathf.Clamp(Mathf.Min(first, Mathf.Min(middle, last)) * .2f, .25f, 3f);
							steps = Mathf.Max(4, Mathf.CeilToInt(arc / spacing));
						}
						var local = new BezierCurve(default, curve.P1 - curve.P0, curve.P2 - curve.P0, curve.P3 - curve.P0);
						for (int sample = index == 0 ? 0 : 1; sample <= steps; sample++)
						{
							if (scope.ShouldYield(ct: ct))
							{
								await scope.YieldAsync(ct);
							}
							float distance = arc * (sample / (float)steps);
							Vector3 point = sample == steps ? spline[next].Position : sample == 0 ? spline[index].Position :
								curve.P0 + CurveUtility.EvaluatePosition(local, spline.GetCurveInterpolation(index, distance));
							float radius = .5f * (sampled ? widths[sample == 0 ? index : next].Value :
								SplineWidthUtility.Evaluate(spline, (offset + distance) / length, width));
							if (!float.IsFinite(point.sqrMagnitude + radius) || radius <= 0)
							{
								throw new ArgumentException($"{port} spline {row}, curve {index} needs finite positions and positive widths.");
							}
							if (points.Count > 0)
							{
								var delta = point - points[points.Count - 1];
								if (delta.x * delta.x + delta.z * delta.z < .000001f)
								{
									if (Mathf.Abs(delta.y) > .001f)
									{
										throw new ArgumentException($"{port} spline {row}, curve {index} has a vertical river segment.");
									}
									continue;
								}
							}
							points.Add(point);
							radii.Add(radius);
						}
						offset += arc;
					}
					if (points.Count >= (spline.Closed ? 4 : 2))
					{
						list.Add(new WatershedPath(points.ToArray(), radii.ToArray(), spline.Closed));
						if (rows != null)
						{
							rows.AppendFrom(set, row);
						}
					}
				}
			}
			return list;
		}

		public override void DrawPreview(Transform transform)
		{
			if (_preview != null)
			{
				_preview.Draw(GetGizmosOptions().Color);
			}
			if (Channels.Value != null)
			{
				var matrix = Gizmos.matrix;
				var color = Gizmos.color;
				try
				{
					Gizmos.color = GetGizmosOptions().Color;
					SplinesGizmoUtility.DrawGizmos(Channels.Value.Splines);
				}
				finally
				{
					Gizmos.color = color;
					Gizmos.matrix = matrix;
				}
			}
		}
	}
}
