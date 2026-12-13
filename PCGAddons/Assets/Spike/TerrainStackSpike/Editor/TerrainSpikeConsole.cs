using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCG.Terrain.Spike
{
	public sealed class TerrainSpikeConsole : IDisposable
	{
		private readonly List<string> _messages = new();

		public TerrainSpikeConsole()
		{
			Application.logMessageReceived += Receive;
		}

		private void Receive(string text, string trace, LogType type)
		{
			_messages.Add($"{type} {text}");
		}

		public string Capture(Action action)
		{
			_messages.Clear();
			try
			{
				action();
			}
			catch (Exception error)
			{
				_messages.Add($"{error.GetType().Name} {error.Message}");
			}
			return string.Join(" / ", _messages);
		}

		public void Dispose()
		{
			Application.logMessageReceived -= Receive;
		}
	}
}
