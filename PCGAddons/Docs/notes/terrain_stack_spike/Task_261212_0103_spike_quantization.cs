using System.Threading.Tasks;
using PCG.Terrain.Spike;

public static class Task_261212_0103_spike_quantization
{
	public static Task<string> Run()
	{
		return Task.FromResult(TerrainSpikeReport.Save("03-quantization", SpikeQuantization.Run()));
	}
}
