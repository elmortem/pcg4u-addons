using System.Threading.Tasks;
using PCG.Terrain.Spike;

public static class Task_261212_0102_spike_lock
{
	public static async Task<string> Run()
	{
		return TerrainSpikeReport.Save("02-lock", await SpikeLock.RunAsync());
	}
}
