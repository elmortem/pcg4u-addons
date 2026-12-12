using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Sweep;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class GeometrySectionNodeExecutor : PcgAsyncPreviewNodeExecutor<GeometrySectionNode>, INodeInfo
	{
		public PcgOutput<SweepProfile> Profile;
		public PcgOutput<GeometrySection> Section;

		public override bool IsEmpty => Section.Value == null || Section.Value.Count == 0;
		public bool HasNodeInfo => !IsEmpty && (IsComputed || IsComputing);
		public string NodeInfo => $"Points {Section.Value.Count}   Z {Section.Value.Station:0.###}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			var outline = Data.Outline.ToArray();
			bool closed = Data.Closed;
			var scale = GetInputValue(nameof(Data.Scale), Data.Scale);
			float rotation = GetInputValue(nameof(Data.Rotation), Data.Rotation);
			var offset = GetInputValue(nameof(Data.Offset), Data.Offset);
			float station = GetInputValue(nameof(Data.Station), Data.Station);
			float cut = GetInputValue(nameof(Data.CornerCut), Data.CornerCut);
			int steps = GetInputValue(nameof(Data.CornerSteps), Data.CornerSteps);
			var work = new GeometryWork(ct, () => PcgComputeSystem.ReportProgress(this));
			var result = await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				var section = SectionMath.Build(source, outline, closed, scale, rotation, offset, station, cut, steps, work);
				return (section, profile: SectionMath.Profile(section));
			}, ct);
			Section.Value = result.section;
			Profile.Value = result.profile;
		}

		public override void DrawPreview(Transform transform)
		{
			if (!IsEmpty)
			{
				GeometryPreview.Draw(Section.Value, GetGizmosOptions().Color);
			}
		}
	}
}
