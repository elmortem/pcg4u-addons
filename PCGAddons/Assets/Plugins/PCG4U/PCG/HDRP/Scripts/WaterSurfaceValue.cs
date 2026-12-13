using System;
using System.Collections.Generic;
using PCG.Utilities;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace PCG.Values
{
	[Serializable]
	[PcgValueMenuPath("HDRP/Water Surface")]
	public sealed class WaterSurfaceValue : PcgValue
	{
		public WaterSurface Surface;

		public override Type ValueType => typeof(WaterSurface);

		public override object GetValue(Transform transform) => Surface;

		public override int GetContentProbe() => GetContentHash();

		public override int GetContentHash()
		{
			if (Surface == null)
			{
				return 0;
			}
			unchecked
			{
				int hash = PcgObjectIdentity.Get(Surface);
				hash = hash * 397 ^ Surface.transform.localToWorldMatrix.GetHashCode();
				return hash * 397 ^ Surface.isActiveAndEnabled.GetHashCode();
			}
		}

		public override void CollectExternalObjects(List<UnityEngine.Object> result)
		{
			if (Surface != null)
			{
				result.Add(Surface);
				result.Add(Surface.gameObject);
				result.Add(Surface.transform);
			}
		}
	}
}
