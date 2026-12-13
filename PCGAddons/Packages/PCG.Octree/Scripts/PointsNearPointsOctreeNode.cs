using PCG.GraphModel;
using PCG.Points;
using Unity.Mathematics;

namespace PCG.Octree
{
	[System.Serializable]
	[PcgNodeInfo("Splits points by whether a neighbor lies within a radius, using an octree.",
		DisplayName = "Points Near Points Octree",
		Category = "Select Points",
		Tags = new[] { "points", "octree", "near", "select" })]
	public class PointsNearPointsOctreeNode : PcgPreviewNode
	{
		[Input]
		[PcgMemberInfo("Points to test for nearby neighbors.", Tags = new[] { "points", "source" })]
		public PcgPointCloud Points = new();

		[Input]
		[PcgMemberInfo("Points searched for as neighbors.", Tags = new[] { "points", "others" })]
		public PcgPointCloud OtherPoints = new();

		[Input]
		[PcgMemberInfo("Non-negative 3D distance to a neighbor, including the boundary.", Tags = new[] { "radius", "distance" })]
		public float Radius = 1f;

		[NodeEnum]
		[PcgMemberInfo("Radius uses the given distance. Legacy Diameter doubles it for graphs created before format 2.")]
		public PcgOctreeDistanceMode DistanceMode = PcgOctreeDistanceMode.Radius;

		[NodeEnum]
		[PcgMemberInfo("Skip points at identical coordinates, skip only the same input row, or include all points.")]
		public PcgOctreeCoincident Coincident = PcgOctreeCoincident.ExcludeSameRow;

		[PcgMemberInfo("World-space center of the octree bounds.", Tags = new[] { "center", "bounds" })]
		public float3 WorldCenter = new(500f, 0f, 500f);

		[PcgMemberInfo("World-space size of the octree bounds.", Tags = new[] { "size", "bounds" })]
		public float WorldSize = 1000f;

		[PcgMemberInfo("Also test against previously accepted points in input order.", Tags = new[] { "self", "duplicates" })]
		public bool RemoveThemselves;

		[PcgMemberInfo("Multiply the radius by the absolute scale of each point being tested.", Tags = new[] { "scale" })]
		public bool UseScale;

		[Output]
		[PcgMemberInfo("Points with no neighbor in the radius.", Tags = new[] { "points", "far", "results" })]
		public PcgPointCloud Results => default;

		[Output]
		[PcgMemberInfo("Points with a neighbor in the radius.", Tags = new[] { "points", "near" })]
		public PcgPointCloud NearPoints => default;
	}
}
