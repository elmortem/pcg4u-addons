namespace PCG.Terrain
{
	public abstract class TerrainField
	{
		public abstract void Band(TerrainRaster raster, int band, PcgTerrainWork work);
	}
}
