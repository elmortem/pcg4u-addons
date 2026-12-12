using System.Threading.Tasks;
using PCG.Terrain.Spike;

public static class Task_261212_0107_spike_draw
{
	public static Task<string> Run()
	{
		return Task.FromResult(TerrainSpikeReport.Save("07-draw", SpikeDrawInstanced.Run()));
	}
}
