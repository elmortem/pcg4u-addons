using System.Threading.Tasks;
using PCG.Terrain.Spike;

public static class Task_261212_0104_spike_undo
{
	public static async Task<string> Run()
	{
		return TerrainSpikeReport.Save("04-undo", await SpikeUndo.RunAsync());
	}
}
