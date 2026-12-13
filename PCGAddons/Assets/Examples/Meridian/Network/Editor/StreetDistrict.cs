using System.Collections.Generic;
using Clipper2ZLib;
using PCG.Points;
using Unity.Mathematics;

namespace PCG.Geometry.Examples
{
	internal sealed class StreetDistrict
	{
		public float2 Downtown;
		public float Falloff = 480;
		public readonly Paths64 Aprons = new();
		public readonly Paths64 Barriers = new();
		private readonly Paths64 _reserved = new();
		private readonly List<(float2 Center, float2 Half)> _bounds = new();
		private readonly List<(float2 Start, float2 Along)> _ramps = new();

		public Paths64 Prepare(PcgPointCloud input, PcgPointCloud output, StreetLine boundary, float2 shift, StreetPlan plan)
		{
			var area = new Path64(boundary.Vertices.Length);
			foreach (var v in boundary.Vertices)
			{
				area.Add(StreetShape.Point(v - shift));
			}
			var extent = input.Attributes.GetColumn<float2>("clearance");
			var links = input.Attributes.GetColumn<int>("feeder");
			var exits = input.Attributes.GetColumn<int>("apron");
			float half = plan.Settings.Pitch * .5f;
			for (int i = 0; i < input.Count; i++)
			{
				plan.Work.Step();
				if (links != null && links.Values[i] != 0)
				{
					continue;
				}
				output.AppendFrom(input, i);
				if (!input.Attributes.HasColumn("heightScale"))
				{
					output.Attributes.Set("heightScale", output.Count - 1, 1f);
				}
				if (!input.Attributes.HasColumn("route") || plan.ExistingRouteCount == 0)
				{
					output.Attributes.Set("route", output.Count - 1, -1);
				}
				if (input.Attributes.Get<int>("model", i) == plan.Settings.GroundModel && input.Attributes.HasColumn("downtown"))
				{
					Downtown = input.Attributes.Get<float2>("downtown", i) + (float2)plan.Settings.GridOrigin;
					Falloff = math.max(1, input.Attributes.Get<float>("falloff", i));
				}
				if (extent == null || math.cmin(extent.Values[i]) <= 0)
				{
					continue;
				}
				var size = extent.Values[i];
				var center = input[i].Position.xz - shift;
				_bounds.Add((center, size));
				_reserved.Add(StreetShape.Rectangle(center, new float2(size.x, 0), new float2(0, size.y)));
				if (exits != null && exits.Values[i] != 0)
				{
					var along = math.normalize(center - (float2)plan.Settings.GridOrigin);
					var side = new float2(along.y, -along.x);
					var landing = center + along * half;
					_ramps.Add((landing, along));
					Barriers.Add(StreetShape.Rectangle(center + along * 9, side * 28, along * (half - 1)));
					Aprons.Add(StreetShape.Rectangle(landing + along * 8, side * (half + 8), along * 10));
					Aprons.Add(StreetShape.Rectangle(center, side * 15, along * half));
					Aprons.Add(StreetShape.Rectangle(center - along * half, side * (half + 8), along * 8));
					Aprons.Add(StreetShape.Rectangle(center + side * half, side * 8, along * (half + 8)));
					Aprons.Add(StreetShape.Rectangle(center - side * half, side * 8, along * (half + 8)));
				}
			}
			var all = new Paths64(Aprons);
			if (!Clipper.IsPositive(area))
			{
				area.Reverse();
			}
			all.Add(area);
			return Clipper.Union(all, FillRule.NonZero);
		}

		public bool Clear(float2 point, float margin)
		{
			foreach (var box in _bounds)
			{
				if (math.cmax(math.abs(point - box.Center) - box.Half) < margin)
				{
					return false;
				}
			}
			return true;
		}

		public bool OpenVerge(float2 point, StreetNetworkNode settings)
		{
			if (_bounds.Count == 0)
			{
				return true;
			}
			var axes = math.abs(point - (float2)settings.GridOrigin);
			float half = settings.Pitch * .5f;
			if (math.cmin(axes) < 15.4f)
			{
				return false;
			}
			foreach (var box in _bounds)
			{
				if (math.cmin(box.Half) > half && math.all(axes < box.Half + 2) &&
					math.cmin(axes) < half && math.cmax(axes) > half * .68f)
				{
					return false;
				}
			}
			return true;
		}

		public Paths64 Lots(Paths64 lots, StreetSurface surface)
		{
			if (_reserved.Count == 0)
			{
				return lots;
			}
			var parks = Clipper.Union(_reserved, FillRule.NonZero);
			surface.Grass(StreetShape.Intersection(lots, parks));
			return StreetShape.Remove(lots, parks);
		}

		public void Ramps(StreetSurface surface)
		{
			foreach (var ramp in _ramps)
			{
				var side = new float2(ramp.Along.y, -ramp.Along.x);
				for (int sign = -1; sign <= 1; sign += 2)
				{
					surface.Ramp(ramp.Start + 9 * ramp.Along, side * sign, ramp.Along);
				}
			}
		}
	}
}
