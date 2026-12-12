using System.Collections.Generic;
using System.Threading;
using PCG.Points;
using PCG.Polygons;
using Unity.Mathematics;

namespace PCG.Grammar.Editors
{
	internal sealed class GrammarSectionLayout
	{
		public readonly List<(GrammarPlacement Slot, GrammarLayout Modules)> Rows = new();
		public readonly float Width;
		public bool Incomplete;
		public string Error;

		private readonly GrammarSegment _segment;
		private readonly float _start;
		private readonly float _end;
		private readonly float3 _up;
		private readonly float3 _lateral;
		private readonly float _height;

		public GrammarSectionLayout(PcgPointCloud source, int row, GrammarSegment segment, float width, bool miter)
		{
			_segment = segment;
			Width = width;
			if (miter)
			{
				float start = source.Attributes.GetColumn<float>("bendStart")?.Values[row] ?? 0;
				float end = source.Attributes.GetColumn<float>("bendEnd")?.Values[row] ?? 0;
				_start = math.tan(math.radians(start * 0.5f));
				_end = math.tan(math.radians(end * 0.5f));
				if (math.abs(start) >= 179.99f || math.abs(end) >= 179.99f)
				{
					Incomplete = true;
				}
			}
			_height = math.abs(source.GetScale3(row).y * PcgBoundsOps.Read(source, row).Extents.y);
			_up = math.mul(source[row].Rotation, math.up());
			_lateral = math.cross(segment.Direction, _up);
			Incomplete |= !math.all(math.isfinite(new float4(width, segment.Length, _start, _end)))
				|| width <= 0 || Length(width * 0.5f) <= 1e-5f || Length(-width * 0.5f) <= 1e-5f;
			if (Incomplete)
			{
				Error = "Invalid dimensions or crossing miter ends.";
			}
		}

		public float Length(float offset)
		{
			return _segment.Length - offset * (_start + _end);
		}

		private float3 Center(float offset)
		{
			return _segment.Center + _lateral * offset + _segment.Direction * (offset * (_start - _end) * 0.5f);
		}

		public void WriteTo(GrammarSectionProgram plan, PcgPointCloud input, int row, PcgPointCloud slots,
			PcgPointCloud results, RegionSet footprint, CancellationToken ct)
		{
			for (int i = 0; i < Rows.Count; i++)
			{
				ct.ThrowIfCancellationRequested();
				var (placement, modules) = Rows[i];
				var slot = plan.Slots[placement.Symbol];
				float offset = placement.Center - Width * 0.5f;
				var point = GrammarSplineFrame.Point(Center(offset) + _up * slot.Elevation,
					slot.Reverse ? -_segment.Direction : _segment.Direction, _up, GrammarAxis.X);
				point.Density = input[row].Density;
				int index = slots.Count;
				slots.AppendFrom(input, row, point);
				var attributes = slots.Attributes;
				attributes.Set(PcgPointAttributes.BoundsCenter, index, float3.zero);
				attributes.Set(PcgPointAttributes.BoundsExtents, index, new float3(Length(offset) * 0.5f, _height, placement.Length * 0.5f));
				attributes.Set(PcgPointAttributes.Scale3, index, new float3(1));
				attributes.Set("slotIndex", index, i);
				attributes.Set("slotSymbol", index, placement.Symbol);
				attributes.Set("slotHash", index, plan.CrossSection[placement.Symbol].Hash);
				attributes.Set("slotWidth", index, placement.Length);
				attributes.Set("lateralOffset", index, offset);
				if (modules != null)
				{
					var segment = new GrammarSegment(slots, index, GrammarAxis.X, 0, false, 0, null);
					segment.WriteTo(results, slots, index, slot.Program, modules, GrammarAxis.X, ct);
				}
			}

			if (Rows.Count == 0 || math.abs(_up.y) < 1e-6f)
			{
				return;
			}
			float half = Width * 0.5f;
			var a = Center(-half);
			var b = Center(half);
			var da = _segment.Direction * (Length(-half) * 0.5f);
			var db = _segment.Direction * (Length(half) * 0.5f);
			if (footprint.Count == 0)
			{
				footprint.PlaneY = _segment.Center.y;
			}
			footprint.Regions.Add(new Polygon2D { Outer = new[] { (a - da).xz, (a + da).xz, (b + db).xz, (b - db).xz } });
			footprint.Attributes.AppendRow(input.Attributes, row);
			footprint.Attributes.Set("sectionWidth", footprint.Count - 1, Width);
		}
	}
}
