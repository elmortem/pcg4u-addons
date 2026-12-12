using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Sweep;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class ArcProfileNodeExecutor : PcgAsyncPreviewNodeExecutor<ArcProfileNode>, INodeInfo
	{
		public PcgOutput<SweepProfile> Profile;
		public PcgOutput<GeometrySection> Section;

		public override bool IsEmpty => Section.Value == null || Section.Value.Count == 0;
		public bool HasNodeInfo => !IsEmpty && (IsComputed || IsComputing);
		public string NodeInfo => $"Points {Section.Value.Count}   Z {Section.Value.Station:0.###}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var center = GetInputValue(nameof(Data.Center), Data.Center);
			var radii = GetInputValue(nameof(Data.Radii), Data.Radii);
			float start = GetInputValue(nameof(Data.Start), Data.Start);
			float sweep = GetInputValue(nameof(Data.Sweep), Data.Sweep);
			int segments = GetInputValue(nameof(Data.Segments), Data.Segments);
			var extension = GetInputValue(nameof(Data.Extension), Data.Extension);
			bool closed = GetInputValue(nameof(Data.Closed), Data.Closed);
			float station = GetInputValue(nameof(Data.Station), Data.Station);
			var work = new GeometryWork(ct, () => PcgComputeSystem.ReportProgress(this));
			var result = await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				var section = ArcProfile.Build(center, radii, start, sweep, segments, extension, closed, station, work);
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
