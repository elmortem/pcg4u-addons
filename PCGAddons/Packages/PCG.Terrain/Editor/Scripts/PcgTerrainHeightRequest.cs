using UnityEditor;
using UnityEngine;

namespace PCG.Terrain
{
	internal sealed class PcgTerrainHeightRequest
	{
		private readonly TerrainData _output;
		private readonly int _outputCount;
		private readonly int _previewCount;
		private readonly int _revision;
		private readonly RectInt _bounds;

		public PcgTerrainHeightRequest(PcgTerrainHeightStackAsset stack, TerrainData preview, RectInt bounds)
		{
			_output = stack.Output;
			_outputCount = EditorUtility.GetDirtyCount(stack.Output);
			_previewCount = EditorUtility.GetDirtyCount(preview);
			_revision = stack.Revision;
			_bounds = bounds;
		}

		public bool Matches(PcgTerrainHeightStackAsset stack, TerrainData preview, RectInt bounds)
		{
			return _output == stack.Output && _revision == stack.Revision && _bounds.Equals(bounds)
				&& _outputCount == EditorUtility.GetDirtyCount(stack.Output) && _previewCount == EditorUtility.GetDirtyCount(preview);
		}
	}
}
