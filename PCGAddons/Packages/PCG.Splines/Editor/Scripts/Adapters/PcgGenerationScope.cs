using PCG.Exec;

namespace PCG.Splines
{
	public static class PcgGenerationScope
	{
		public static bool IsGeneratingFor(PcgNodeExecutor executor)
		{
			return PcgComputeSystem.IsGeneratingFor(executor);
		}
	}
}
