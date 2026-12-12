using System.Threading.Tasks;
using PCG.Terrain.Spike;

public static class Task_261212_0101_spike_callbacks
{
	public static async Task<string> Run()
	{
		return TerrainSpikeReport.Save("01-callbacks", await SpikeCallbacks.RunAsync());
	}
}
