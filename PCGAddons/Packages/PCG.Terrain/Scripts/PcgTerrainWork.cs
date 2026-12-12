using System;
using System.Threading;

namespace PCG.Terrain
{
	public struct PcgTerrainWork
	{
		private readonly CancellationToken _token;
		private readonly Action _progress;
		private int _step;

		public PcgTerrainWork(CancellationToken token, Action progress = null)
		{
			_token = token;
			_progress = progress;
			_step = 0;
		}

		public void Step()
		{
			if ((_step++ & 1023) == 0)
			{
				_token.ThrowIfCancellationRequested();
				_progress?.Invoke();
			}
		}
	}
}
