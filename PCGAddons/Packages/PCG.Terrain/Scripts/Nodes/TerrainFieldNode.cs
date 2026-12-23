using System;
using PCG.GraphModel;
using PCG.Noises;
using PCG.Points;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	public abstract class TerrainFieldNode : TerrainLayerNode
	{
		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Limit the layer to circles around these points. Leave empty to cover the whole terrain.")]
		public PcgPointCloud Points;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Circle radius in meters. Point scale multiplies it.")]
		public float Radius = 100;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Distance in meters over which the layer fades outside each circle.")]
		public float Falloff = 40;

		[Input(Connection = PcgConnectionType.Override, Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Noise from any noise node. World coordinates are divided by Wavelength before sampling. Set Scale to 1 on the noise node to keep Wavelength in meters.")]
		public NoiseData Noise;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Size of one noise cell in meters.")]
		public float Wavelength = 200;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Bend the noise by up to this distance in meters. Zero keeps it straight.")]
		public float WarpDistance;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Size of the bends in meters.")]
		public float WarpLength = 300;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("World height interval in meters where the layer has full strength.")]
		public Vector2 Heights = new(-100000, 100000);

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Blend distance outside the height interval in meters.")]
		public float HeightFeather = 10;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Slope interval in degrees from horizontal where the layer has full strength.")]
		public Vector2 Degrees = new(0, 90);

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Blend distance outside the slope interval in degrees.")]
		public float SlopeFeather = 5;
	}
}
