using System;
using System.Threading;

namespace PCG.Geometry
{
	public sealed class GeometryWork
	{
		public const int MaxVertices = 2_000_000;
		public const int MaxTriangles = 2_000_000;
		public const int MaxProfilePoints = 4096;

		private readonly CancellationToken _token;
		private readonly Action _progress;
		private int _steps;

		public GeometryWork(CancellationToken token = default, Action progress = null)
		{
			_token = token;
			_progress = progress;
		}

		public void Step()
		{
			if ((_steps++ & 1023) == 0)
			{
				Checkpoint();
			}
		}

		internal void Checkpoint()
		{
			_token.ThrowIfCancellationRequested();
			_progress?.Invoke();
		}

		public static void CheckSize(long vertices, long triangles)
		{
			if (vertices > MaxVertices || triangles > MaxTriangles)
			{
				throw new ArgumentException("Geometry exceeds the mesh budget. Reduce the section or segment count.");
			}
		}
	}
}
