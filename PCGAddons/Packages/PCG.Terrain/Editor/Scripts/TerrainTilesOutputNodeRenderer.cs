using System;
using System.Threading;
using PCG.Editors;
using UnityEditor;
using UnityEngine;

namespace PCG.Terrain
{
	[CustomPcgNodeRenderer(typeof(TerrainTilesOutputNodeExecutor))]
	public sealed class TerrainTilesOutputNodeRenderer : PcgNodeRenderer
	{
		public override void DrawExtras()
		{
			var executor = (TerrainTilesOutputNodeExecutor)Node;
			using (new EditorGUI.DisabledScope(!executor.CanApply || !executor.IsComputed))
			{
				if (!GUILayout.Button("Apply Tiles"))
				{
					return;
				}
			}
			using var cancellation = new CancellationTokenSource();
			try
			{
				int changed = executor.Apply(cancellation.Token, (step, total) =>
				{
					string phase = step < total / 2 ? "Check tile data" : "Apply layers";
					if (EditorUtility.DisplayCancelableProgressBar("PCG Terrain", phase, (float)step / total))
					{
						cancellation.Cancel();
					}
				});
				Debug.Log($"PCG Terrain updated {changed} tiles.");
			}
			catch (OperationCanceledException)
			{
				Debug.Log("PCG Terrain canceled the operation and restored the output data.");
			}
			catch (Exception error) when (error is ArgumentException || error is InvalidOperationException)
			{
				Debug.LogError(error.Message);
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
		}
	}
}
