using System;
using UnityEngine;

namespace PCG.Grammar
{
	[Serializable]
	public sealed class GrammarModule
	{
		public string Symbol;
		public float Size = 1f;
		public float Height = 1f;
		public float Depth = 1f;
		public bool Scalable;
		public Color DebugColor = Color.white;
		public GameObject Prefab;
		public bool GuessSize;
		public float Padding;
	}
}
