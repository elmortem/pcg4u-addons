using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Splines;
using PCG.Splines.Utilities;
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
		public PcgOutput<PcgTerrainPatch> GravelLayer;
		public PcgOutput<PcgTerrainPatch> StoneLayer;
		public PcgOutput<PcgTerrainPatch> SiltLayer;
		private TerrainPreview _preview;
		private PcgTerrainTile Previous => GetInputValue(nameof(Data.PreviousTile), Data.PreviousTile);
		private TerrainData Source => Previous?.Surface ?? GetInputValue(nameof(Data.Terrain), Data.Terrain);
		private Texture2D Rock => GetInputValue(nameof(Data.RockHeight), Data.RockHeight);
		public override bool CanCache => false;
		public override bool IsEmpty => Layer.Value == null;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }

		public override int GetVersionSalt()
		{
			var source = Source;
			int salt = TerrainInput.Version(source, Data.Gravel);
			salt = unchecked(salt * 397 ^ TerrainInput.Version(source, Data.Silt));
			salt = unchecked(salt * 397 ^ TerrainInput.Version(source, Data.Stone));
			var rock = Rock;
			if (rock != null)
			{
				salt = unchecked(salt * 397 ^ rock.imageContentsHash.GetHashCode() ^ (int)rock.updateCount ^ EditorUtility.GetDirtyCount(rock));
			}
			return salt;
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			TerrainInput.Collect(Source, Data.Gravel, result);
			if (Data.Stone != null)
			{
				result.Add(Data.Stone);
			}
			if (Data.Silt != null)
			{
				result.Add(Data.Silt);
			}
			var rock = Rock;
			if (rock != null)
			{
				result.Add(rock);
			}
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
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
			var source = Source;
			if (source == null)
			{
				NodeInfo = "Connect terrain data.";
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
			float width = GetInputValue(nameof(Data.Width), Data.Width);
			if (!float.IsFinite(width) || width <= 0)
			{
				throw new ArgumentException("Use a positive finite river width.");
			}
			var current = await Sample(nameof(Data.Rivers), width, ct);
			var old = await Sample(nameof(Data.FormerChannels), width, ct);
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
			var work = new PcgTerrainWork(ct, () => PcgComputeSystem.ReportProgress(this));
			var patches = await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				var rock = pixels == null ? null : new RockField(w, h, pixels);
				var grid = new WatershedGrid(heights, origin, size);
				var basin = new Watershed(grid, work);
				basin.Erode(current, old, depth, bank, bias, fill, rock, scale, cut, strength, catchment, sediment);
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
			NodeInfo = $"Grid {n} × {n} · reaches {current.Length} + {old.Length}";

			PcgTerrainPatch Paint(int i)
			{
				return patches[i + 1] == null ? null : new PcgTerrainPatch(source, origin, layers[i], patches[i + 1], salt);
			}
		}

		private async UniTask<RiverReach[]> Sample(string port, float width, CancellationToken ct)
		{
			var list = new List<RiverReach>();
			using var scope = OperationScope.Start(this);
			const int steps = 25;
			foreach (var set in GetInputValues<PcgSplineSet>(port))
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
					SplinesCache.GetCachedPositions(spline, steps, out var points);
					float radius = 0;
					for (int i = 0; i < points.Length; i++)
					{
						int sample = i % steps;
						float knot = i / steps + sample / (steps - 1f);
						float t = SplineUtility.ConvertIndexUnit(spline, knot, PathIndexUnit.Knot, PathIndexUnit.Normalized);
						float next = .5f * SplineWidthUtility.Evaluate(spline, t, width);
						if (sample > 0)
						{
							Vector3 a = points[i - 1];
							Vector3 b = points[i];
							Vector3 u = a - (Vector3)points[Math.Max(0, i - 6)];
							Vector3 v = (Vector3)points[Math.Min(points.Length - 1, i + 5)] - b;
							u.y = 0;
							v.y = 0;
							u.Normalize();
							v.Normalize();
							list.Add(new RiverReach(a, b, radius, next, 2 * (u.x * v.z - u.z * v.x)));
						}
						radius = next;
						if (scope.ShouldYield(ct: ct))
						{
							await scope.YieldAsync(ct);
						}
					}
				}
			}
			return list.ToArray();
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
