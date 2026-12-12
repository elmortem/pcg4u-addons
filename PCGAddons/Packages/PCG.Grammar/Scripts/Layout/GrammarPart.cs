using Unity.Mathematics;

namespace PCG.Grammar
{
	public readonly struct GrammarPart
	{
		public readonly string Symbol;
		public readonly int Hash;
		public readonly float Size;
		public readonly bool Scalable;
		public readonly float3 Extents;
		public readonly float3 Center;
		public readonly float3 DebugColor;

		public GrammarPart(string symbol, float size, bool scalable = false,
			float3 extents = default, float3 center = default, float3 debugColor = default)
		{
			Symbol = symbol;
			Size = size;
			Scalable = scalable;
			Extents = extents;
			Center = center;
			DebugColor = debugColor;
			Hash = StableHash(symbol);
		}

		public static int StableHash(string text)
		{
			unchecked
			{
				int hash = (int)2166136261u;
				if (text != null)
				{
					foreach (char c in text)
					{
						hash = (hash ^ c) * 16777619;
					}
				}
				return hash;
			}
		}
	}
}
