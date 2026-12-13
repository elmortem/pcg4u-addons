using System;
using System.Collections.Generic;
using System.Threading;
using Clipper2ZLib;
using PCG.Points;
using PCG.Polygons;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class StreetPlan
	{
		public readonly PcgPointCloud Crossings = new();
		public readonly RegionSet Lots = new() { PlaneY = StreetShape.Paving };
		public readonly List<(float3[] Knots, bool Closed)> Routes = new();
		public GeometryMesh Geometry { get; private set; } = new();

		internal readonly StreetNetworkNode Settings;
		internal readonly GeometryWork Work;
		internal readonly int ExistingRouteCount;
		internal readonly StreetSurface Surface;
		private readonly PcgPointCloud _output;
		private float2 _shift;
		internal readonly StreetDistrict City = new();
		internal readonly List<float2> CrossingEnds = new();
		internal float3[] Feeder;

		private StreetPlan(StreetNetworkNode settings, PcgPointCloud output, int routeCount, GeometryWork work)
		{
			Settings = settings;
			Work = work;
			Surface = new StreetSurface(work);
			_output = output;
			ExistingRouteCount = routeCount;
		}

		public static StreetPlan Build(StreetNetworkNode settings, StreetLine boundary, StreetLine[] streets,
			PcgPointCloud existing, int routeCount, PcgPointCloud output, CancellationToken ct, Action progress = null, float3[] feeder = null)
		{
			ct.ThrowIfCancellationRequested();
			var plan = new StreetPlan(settings, output, routeCount, new GeometryWork(ct, progress));
			plan.Validate(boundary, streets);
			var area = plan.District(settings.WholeCity ? boundary.Simplify(ct) : boundary, existing);
			if (area.Count == 0)
			{
				return plan;
			}
			int retained = output.Count;
			if (feeder != null)
			{
				plan.Feeder = new float3[feeder.Length];
				for (int i = 0; i < feeder.Length; i++)
				{
					plan.Feeder[i] = feeder[i] - new float3(plan._shift.x, 0, plan._shift.y);
				}
			}
			var axes = new StreetLine[streets.Length];
			for (int i = 0; i < streets.Length; i++)
			{
				axes[i] = streets[i].Simplify(ct);
			}
			var city = plan.BuildRoads(area, axes);
			var traffic = new StreetTraffic(plan);
			traffic.AddLanes(axes, area);
			traffic.AddFootpaths(city);
			var lots = StreetShape.Offset(city, -settings.Sidewalk);
			if (settings.WholeCity)
			{
				lots = plan.City.Lots(lots, plan.Surface);
			}
			new StreetParcels(plan).Subdivide(lots);
			if (settings.WholeCity && settings.ShrubModel >= 0 && plan.Surface.Gardens.Count > 0)
			{
				new StreetGardens(plan).Plant(plan.Surface.Gardens, output, retained);
			}
			plan.Surface.Pavement(city);
			plan.Geometry = plan.Surface.Finish();
			plan.TranslateDistrict(retained);
			if (settings.StreetModel >= 0)
			{
				plan.Add(settings.StreetModel, float2.zero, 0);
			}
			ct.ThrowIfCancellationRequested();
			return plan;
		}

		internal bool NearCrossing(float2 point, float distance)
		{
			foreach (var end in CrossingEnds)
			{
				if (math.distancesq(point, end) < distance * distance)
				{
					return true;
				}
			}
			return false;
		}

		internal void Add(int model, float2 position, float y, float yaw = 0, float size = 1,
			float height = 1, int route = -1, float distance = 0, float period = 0, float pitch = 0)
		{
			if (Settings.TreeModel >= 0 && model == Settings.TreeModel && NearCrossing(position, 12))
			{
				return;
			}
			int row = _output.Count;
			if (row >= 250000)
			{
				throw new ArgumentException("Reduce the area or increase the spacing between placements.");
			}
			_output.Add(new PointData
			{
				Position = new float3(position.x, y, position.y),
				Normal = math.up(),
				Density = 1,
				Scale = size,
				Angle = yaw
			});
			_output.Attributes.Set("model", row, model);
			_output.Attributes.Set("heightScale", row, height);
			_output.Attributes.Set("pitchDegrees", row, pitch);
			_output.Attributes.Set("route", row, route);
			_output.Attributes.Set("distance", row, distance);
			_output.Attributes.Set("routePeriod", row, period);
		}

		private void Validate(StreetLine boundary, StreetLine[] streets)
		{
			if (!boundary.Closed || boundary.Vertices.Length < 3)
			{
				throw new ArgumentException("Use a closed district outline with at least three knots.");
			}
			if (streets.Length > 128)
			{
				throw new ArgumentException("Use up to 128 centerlines per network.");
			}
			int count = 0;
			foreach (var line in streets)
			{
				count += line.Vertices.Length;
				if (count > 32768)
				{
					throw new ArgumentException("Increase the sample step or split the street network.");
				}
			}
			var s = Settings;
			if (!(s.Width >= 5 && s.Width <= 100 && s.Sidewalk >= 2 && s.Sidewalk <= 50 && s.LotSize >= 5 &&
				s.Footprint > 0 && s.Setback >= 0 && s.Pitch >= 5 && s.ProtectedRows >= 0 &&
				s.CarSpacing >= 6 && s.TreeSpacing >= 2 && s.WalkerSpacing >= 1 &&
				s.BuildingScale.x > 0 && s.BuildingScale.y >= s.BuildingScale.x &&
				s.HeightScale.x > 0 && s.HeightScale.y >= s.HeightScale.x))
			{
				throw new ArgumentException("Check road and sidewalk width, lot size, model scale and spacing.");
			}
		}

		private Paths64 District(StreetLine boundary, PcgPointCloud existing)
		{
			var region = StreetShape.Path(boundary);
			if (region.Count < 3 || Math.Abs(Clipper.Area(region)) < 1)
			{
				throw new ArgumentException("The district must enclose an area.");
			}
			if (existing == null)
			{
				return Clipper.Union(new Paths64 { region }, FillRule.EvenOdd);
			}
			var models = existing.Attributes.GetColumn<int>("model");
			if (!Settings.WholeCity && Settings.TileModel < 0 || existing.Count > 0 && models == null)
			{
				throw new ArgumentException("Use an existing grid with a model attribute and select its Tile Model.");
			}
			if (Settings.GroundModel >= 0)
			{
				for (int i = 0; i < existing.Count; i++)
				{
					Work.Step();
					if (models.Values[i] == Settings.GroundModel)
					{
						_shift = existing[i].Position.xz - (float2)Settings.GridOrigin;
						break;
					}
				}
			}
			if (Settings.WholeCity)
			{
				return City.Prepare(existing, _output, boundary, _shift, this);
			}
			var covered = new HashSet<int2>();
			var tiles = new Paths64();
			float half = Settings.Pitch / 2;
			for (int i = 0; i < existing.Count; i++)
			{
				Work.Step();
				if (models.Values[i] != Settings.TileModel)
				{
					continue;
				}
				float2 p = existing[i].Position.xz - _shift;
				var index = Cell(p);
				if (math.cmin(math.abs(index)) < Settings.ProtectedRows ||
					Clipper.PointInPolygon(StreetShape.Point(p), region) == PointInPolygonResult.IsOutside)
				{
					continue;
				}
				if (covered.Add(index))
				{
					tiles.Add(StreetShape.Rectangle(p, new float2(half, 0), new float2(0, half)));
				}
			}
			bool hasRoutes = existing.Attributes.HasColumn("route");
			bool hasHeights = existing.Attributes.HasColumn("heightScale");
			for (int i = 0; i < existing.Count; i++)
			{
				Work.Step();
				if (covered.Contains(Cell(existing[i].Position.xz - _shift)) && models.Values[i] != Settings.GroundModel)
				{
					continue;
				}
				_output.AppendFrom(existing, i);
				if (!hasHeights)
				{
					_output.Attributes.Set("heightScale", _output.Count - 1, 1f);
				}
				if (!hasRoutes || ExistingRouteCount == 0)
				{
					_output.Attributes.Set("route", _output.Count - 1, -1);
				}
			}
			return Clipper.Union(tiles, FillRule.NonZero);

			int2 Cell(float2 p)
			{
				return (int2)math.round((p - (float2)Settings.GridOrigin) / Settings.Pitch);
			}
		}

		private void TranslateDistrict(int first)
		{
			if (math.all(_shift == 0))
			{
				return;
			}
			var movement = new float3(_shift.x, 0, _shift.y);
			for (int i = first; i < _output.Count; i++)
			{
				Work.Step();
				var point = _output[i];
				point.Position += movement;
				_output[i] = point;
			}
			for (int i = 0; i < Crossings.Count; i++)
			{
				var p = Crossings[i];
				p.Position += movement;
				Crossings[i] = p;
			}
			for (int i = 0; i < Geometry.Vertices.Length; i++)
			{
				Work.Step();
				Geometry.Vertices[i] += (Vector3)movement;
			}
			foreach (var route in Routes)
			{
				for (int i = 0; i < route.Knots.Length; i++)
				{
					Work.Step();
					route.Knots[i] += movement;
				}
			}
			foreach (var region in Lots.Regions)
			{
				Move(region.Outer);
				foreach (var hole in region.Holes)
				{
					Move(hole);
				}
			}

			void Move(float2[] ring)
			{
				for (int i = 0; i < ring.Length; i++)
				{
					Work.Step();
					ring[i] += _shift;
				}
			}
		}

		private Paths64 BuildRoads(Paths64 area, StreetLine[] streets)
		{
			float radius = Settings.Width / 2;
			var road = new Paths64();
			var lines = new Paths64();
			var inside = StreetShape.Offset(area, -radius);
			for (int i = 0; i < streets.Length; i++)
			{
				Work.Step();
				road.AddRange(StreetShape.Buffer(streets[i], radius));
				var center = Settings.WholeCity && Settings.Width >= 12
					? StreetShape.Remove(StreetShape.Buffer(streets[i], .19f), StreetShape.Buffer(streets[i], .055f))
					: StreetShape.Buffer(streets[i], .09f);
				lines.AddRange(center);
			}
			if (Settings.WholeCity)
			{
				road.AddRange(City.Aprons);
			}
			var blocks = StreetShape.Remove(inside, Clipper.Union(road, FillRule.NonZero));
			Surface.Surface(area, 0, 0);
			Surface.Walls(area, -.15f, 0);
			if (Settings.WholeCity)
			{
				City.Ramps(Surface);
				float bevel = math.min(3.75f, Settings.Sidewalk * .75f);
				blocks = StreetShape.Offset(StreetShape.Offset(blocks, -bevel), bevel);
			}
			if (lines.Count > 0)
			{
				var crossings = StreetShape.Overlaps(road);
				crossings.AddRange(City.Aprons);
				Surface.Centerlines.AddRange(StreetShape.Remove(StreetShape.Intersection(lines, inside), crossings));
			}
			return blocks;
		}
	}
}
