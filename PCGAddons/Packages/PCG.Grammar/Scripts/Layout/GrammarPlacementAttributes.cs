using PCG.Attributes;
using PCG.Points;
using Unity.Mathematics;

namespace PCG.Grammar
{
	public static class GrammarPlacementAttributes
	{
		public static void Write(PcgAttributeSet attributes, int index, int i, int count,
			GrammarPlacement placement, GrammarPart part, float3 scale)
		{
			attributes.Set(PcgPointAttributes.BoundsCenter, index, part.Center);
			attributes.Set(PcgPointAttributes.BoundsExtents, index, part.Extents);
			attributes.Set(PcgPointAttributes.Scale3, index, scale);
			attributes.Set("symbol", index, placement.Symbol);
			attributes.Set("symbolHash", index, part.Hash);
			attributes.Set("moduleIndex", index, i);
			attributes.Set("isFirst", index, i == 0);
			attributes.Set("isFinal", index, i == count - 1);
			attributes.Set("size", index, part.Size);
			attributes.Set("moduleLength", index, placement.Length);
			attributes.Set("scalable", index, part.Scalable);
			attributes.Set("stretch", index, placement.Stretch);
			attributes.Set("debugColor", index, part.DebugColor);
		}
	}
}
