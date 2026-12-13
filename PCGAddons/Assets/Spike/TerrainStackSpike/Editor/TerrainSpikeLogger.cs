using System.IO;
using UnityEditor;

namespace PCG.Terrain.Spike
{
	public static class TerrainSpikeLogger
	{
		private static TerrainCallbackLog _log;

		[MenuItem("Tools/PCG Spike/Terrain Logger On")]
		public static void On()
		{
			Off();
			_log = new TerrainCallbackLog();
			foreach (var terrain in UnityEngine.Terrain.activeTerrains)
			{
				_log.Attach(terrain);
			}
			AssemblyReloadEvents.beforeAssemblyReload += Off;
		}

		[MenuItem("Tools/PCG Spike/Terrain Logger Dump")]
		public static void Dump()
		{
			Directory.CreateDirectory("Library/TerrainSpike");
			File.AppendAllText("Library/TerrainSpike/manual.md", _log.ToMarkdown());
			_log.Clear();
		}

		[MenuItem("Tools/PCG Spike/Terrain Logger Dump", true)]
		private static bool CanDump()
		{
			return _log != null;
		}

		[MenuItem("Tools/PCG Spike/Terrain Logger Off")]
		public static void Off()
		{
			AssemblyReloadEvents.beforeAssemblyReload -= Off;
			if (_log != null)
			{
				_log.Dispose();
				_log = null;
			}
		}
	}
}
