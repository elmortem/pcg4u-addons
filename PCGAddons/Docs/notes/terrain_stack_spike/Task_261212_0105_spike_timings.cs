using System.Threading.Tasks;
using PCG.Terrain.Spike;

public static class Task_261212_0105_spike_timings
{
	public static Task<string> Run()
	{
		return Task.FromResult(TerrainSpikeReport.Save("05-timings", SpikeTimings.Run()));
	}
}
