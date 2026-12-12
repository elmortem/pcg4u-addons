using System;

namespace PCG.Geometry
{
	public sealed class LoftSectionsNodeExecutor : GeometryProducer<LoftSectionsNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var sections = GetInputValues<GeometrySection>(nameof(Data.Sections));
			bool caps = GetInputValue(nameof(Data.Caps), Data.Caps);
			return work => SectionLoft.Build(sections, caps, work);
		}
	}
}
