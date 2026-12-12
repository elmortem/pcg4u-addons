using System.Threading.Tasks;
using PCG.Terrain.Spike;

public static class Task_261212_0106_spike_tiles
{
	public static async Task<string> Run()
	{
		return TerrainSpikeReport.Save("06-tiles", await SpikeTiles.RunAsync());
	}
}
