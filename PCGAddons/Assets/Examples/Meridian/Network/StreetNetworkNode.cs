using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Points;
using PCG.Polygons;
using PCG.Splines;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	[Serializable]
	[PcgNodeInfo("Cut urban blocks with spline roads. Fit a building inside each parcel and distribute traffic on lanes.", DisplayName = "Street Network", Category = "Examples/Meridian")]
	public sealed class StreetNetworkNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use one closed XZ outline. In Whole City mode its contour clips all streets.")]
		public PcgSplineSet Boundary;
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Open streets and closed loops. Crossings share the same elevation.")]
		public PcgSplineSet Centerlines;
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Additional spline streets in the same network.")]
		public PcgSplineSet Avenues;
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Connect the District Grid placements. In Whole City mode use Express Only.")]
		public PcgPointCloud Existing;
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		public PcgSplineSet ExistingLanes;
		[Input]
		public int Seed = 1;
		[Input]
		[Range(0, 1)]
		public float Traffic = 1;
		[PcgMemberInfo("Full road width, excluding sidewalks.")]
		public float Width = 10;
		[PcgMemberInfo("Use the city outline for all streets. With an upstream District Grid enable its Express Only mode.")]
		public bool WholeCity;
		[PcgMemberInfo("Let Street Crossings place the zebra markings and stop bars. Keep ramp and curb geometry.")]
		public bool SeparateMarkings;
		public List<int> DowntownBuildings = new();
		public List<int> Walkers = new();
		public int ShelterModel = -1;
		public int LampModel = -1;
		public int SignModel = -1;
		public int BinModel = -1;
		[PcgMemberInfo("Low planting on open lawns and verges. Use shrubs up to 2.8 m wide, 1.8 m deep and 0.9 m tall.")]
		public int ShrubModel = -1;
		public float Sidewalk = 4;
		[PcgMemberInfo("Preferred parcel size in metres.")]
		public float LotSize = 68;
		public float Setback = 2;
		[PcgMemberInfo("Square footprint of the building model at scale 1.")]
		public float Footprint = 72;
		public Vector2 BuildingScale = new(.36f, 1);
		public Vector2 HeightScale = new(.86f, 1.18f);
		public List<int> Buildings = new();
		public List<int> Cars = new();
		public int WalkerModel = -1;
		public int TreeModel = -1;
		[PcgMemberInfo("Model ID for one placement at the origin. Connect the road geometry to the matching group.")]
		public int StreetModel = -1;
		[PcgMemberInfo("Tile model ID from the existing district layout.")]
		public int TileModel = -1;
		[PcgMemberInfo("Ground placement that anchors the district. Use -1 for fixed street coordinates.")]
		public int GroundModel = -1;
		public float Pitch = 96;
		[PcgMemberInfo("Grid origin at the time the street splines were drawn. Keep this value when moving the grid.")]
		public Vector2 GridOrigin;
		[PcgMemberInfo("Keep the inner grid axes free for the original elevated highways.")]
		public int ProtectedRows;
		public float CarSpacing = 19;
		[Range(0, 1)]
		[PcgMemberInfo("Allow kerbside parking on wide city streets. Density falls towards the suburbs.")]
		public float Parking = .46f;
		public float WalkerSpacing = 14;
		public float TreeSpacing = 18;
		public float SampleStep = 3;

		[Output]
		public PcgPointCloud Results => default;
		[Output]
		public GeometryMesh Geometry => default;
		[Output]
		public RegionSet Lots => default;
		[Output]
		public PcgSplineSet Lanes => default;
		[Output]
		[PcgMemberInfo("One site per crossing. Local X points across the road, +Z faces approaching traffic on the near side.")]
		public PcgPointCloud Crossings => default;

		public StreetNetworkNode Snapshot()
		{
			var copy = (StreetNetworkNode)MemberwiseClone();
			copy.Boundary = null;
			copy.Centerlines = null;
			copy.Avenues = null;
			copy.DowntownBuildings = new List<int>(DowntownBuildings);
			copy.Walkers = new List<int>(Walkers);
			copy.Existing = null;
			copy.ExistingLanes = null;
			copy.Buildings = new List<int>(Buildings);
			copy.Cars = new List<int>(Cars);
			return copy;
		}
	}
}
