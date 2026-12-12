using System;
using PCG.Exec;

namespace PCG.Splines
{
	public static class PcgGenerationScope
	{
		private static readonly Func<PcgNodeExecutor, bool> Check = BindScope();

		public static bool IsGeneratingFor(PcgNodeExecutor executor) => Check(executor);

		private static Func<PcgNodeExecutor, bool> BindScope()
		{
			var system = typeof(PcgComputeSystem);
			var scoped = system.GetMethod("IsGeneratingFor", new[] { typeof(PcgNodeExecutor) });
			if (scoped != null)
			{
				return (Func<PcgNodeExecutor, bool>)scoped.CreateDelegate(typeof(Func<PcgNodeExecutor, bool>));
			}

			var global = (Func<bool>)system.GetProperty("IsGenerating").GetMethod.CreateDelegate(typeof(Func<bool>));
			return _ => global();
		}
	}
}
