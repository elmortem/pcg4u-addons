using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.TerrainTools;
using UnityTerrain = UnityEngine.Terrain;
using Pass = UnityEngine.TerrainTools.TerrainBuiltinPaintMaterialPasses;

namespace PCG.Terrain.Spike
{
	public static class TerrainStrokeEmulator
	{
		public static readonly Vector2 Center = new(0.5f, 0.5f);

		public static double RaiseLower(UnityTerrain terrain, Vector2 uv, float brushSize, float strength)
		{
			var transform = TerrainPaintUtility.CalculateBrushTransform(terrain, uv, brushSize, 0);
			var context = TerrainPaintUtility.BeginPaintHeightmap(terrain, transform.GetBrushXYBounds());
			Paint(context, transform, Pass.RaiseLowerHeight, new Vector4(strength * 0.01f, 0, 0, 0));
			var watch = Stopwatch.StartNew();
			TerrainPaintUtility.EndPaintHeightmap(context, "Spike Raise");
			return watch.Elapsed.TotalMilliseconds;
		}

		public static void PaintTexture(UnityTerrain terrain, Vector2 uv, float brushSize, TerrainLayer layer)
		{
			var transform = TerrainPaintUtility.CalculateBrushTransform(terrain, uv, brushSize, 0);
			var context = TerrainPaintUtility.BeginPaintTexture(terrain, transform.GetBrushXYBounds(), layer);
			Paint(context, transform, Pass.PaintTexture, new Vector4(1, 1, 0, 0));
			TerrainPaintUtility.EndPaintTexture(context, "Spike Texture");
		}

		public static void PaintHoles(UnityTerrain terrain, Vector2 uv, float brushSize)
		{
			var half = Vector2.one * (0.5f / terrain.terrainData.holesResolution);
			var transform = TerrainPaintUtility.CalculateBrushTransform(terrain, uv - half, brushSize, 0);
			var context = TerrainPaintUtility.BeginPaintHoles(terrain, transform.GetBrushXYBounds());
			Paint(context, transform, Pass.PaintHoles, new Vector4(-0.99f, 0, 0, 0));
			TerrainPaintUtility.EndPaintHoles(context, "Spike Holes");
		}

		private static void Paint(PaintContext context, BrushTransform transform, Pass pass, Vector4 parameters)
		{
			try
			{
				var material = TerrainPaintUtility.GetBuiltinPaintMaterial();
				material.SetTexture("_BrushTex", Texture2D.whiteTexture);
				material.SetVector("_BrushParams", parameters);
				TerrainPaintUtility.SetupTerrainToolMaterialProperties(context, in transform, material);
				Graphics.Blit(context.sourceRenderTexture, context.destinationRenderTexture, material, (int)pass);
			}
			catch
			{
				TerrainPaintUtility.ReleaseContextResources(context);
				throw;
			}
		}

		public static void ApplyDelayed()
		{
			PaintContext.ApplyDelayedActions();
		}

		public static void WriteGpu(UnityTerrain terrain, float[,] heights01, RectInt dest, TerrainHeightmapSyncControl sync)
		{
			if (heights01.GetLength(0) != dest.height || heights01.GetLength(1) != dest.width)
			{
				throw new ArgumentException("Height data does not fit the destination.");
			}
			var previous = RenderTexture.active;
			var rt = RenderTexture.GetTemporary(dest.width, dest.height, 0, UnityTerrain.heightmapRenderTextureFormat, RenderTextureReadWrite.Linear);
			var texture = new Texture2D(dest.width, dest.height, TextureFormat.R16, false, true) { filterMode = FilterMode.Point };
			try
			{
				var pixels = texture.GetRawTextureData<ushort>();
				for (int y = 0; y < dest.height; y++)
				{
					for (int x = 0; x < dest.width; x++)
					{
						pixels[y * dest.width + x] = (ushort)Mathf.RoundToInt(Mathf.Clamp01(heights01[y, x]) * 32766f);
					}
				}
				texture.Apply(false);
				Graphics.Blit(texture, rt);
				RenderTexture.active = rt;
				terrain.terrainData.CopyActiveRenderTextureToHeightmap(new RectInt(Vector2Int.zero, dest.size), dest.min, sync);
			}
			finally
			{
				RenderTexture.active = previous;
				RenderTexture.ReleaseTemporary(rt);
				UnityEngine.Object.DestroyImmediate(texture);
			}
		}

		public static float[,] Patch(int side, float value)
		{
			var result = new float[side, side];
			for (int z = 0; z < side; z++)
			{
				for (int x = 0; x < side; x++)
				{
					result[z, x] = value;
				}
			}
			return result;
		}

		public static bool Same(float[,] expected, float[,] actual, int xStart = 0, int zStart = 0)
		{
			for (int z = 0; z < actual.GetLength(0); z++)
			{
				for (int x = 0; x < actual.GetLength(1); x++)
				{
					if (BitConverter.SingleToInt32Bits(expected[z + zStart, x + xStart]) != BitConverter.SingleToInt32Bits(actual[z, x]))
					{
						return false;
					}
				}
			}
			return true;
		}
	}
}
