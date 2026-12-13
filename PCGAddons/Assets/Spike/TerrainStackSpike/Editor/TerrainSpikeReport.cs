using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace PCG.Terrain.Spike
{
	public sealed class TerrainSpikeReport
	{
		private readonly StringBuilder _text = new();

		public void Section(string text)
		{
			Line("## " + text);
			Line("");
		}

		public void Line(string text)
		{
			_text.AppendLine(text);
		}

		public void Table(string[] header, IEnumerable<string[]> rows)
		{
			Line("| " + string.Join(" | ", header) + " |");
			Line("| " + string.Join(" | ", header.Select(_ => "---")) + " |");
			foreach (var row in rows)
			{
				Line("| " + string.Join(" | ", row.Select(value => value.Replace("|", "\\|").Replace("\r", "").Replace("\n", " "))) + " |");
			}
			Line("");
		}

		public static string F(double value)
		{
			return value.ToString("0.######", CultureInfo.InvariantCulture);
		}

		public static Task Tick()
		{
			var pending = new TaskCompletionSource<bool>();
			EditorApplication.update += Complete;
			return pending.Task;

			void Complete()
			{
				EditorApplication.update -= Complete;
				pending.TrySetResult(true);
			}
		}

		public static string Save(string part, string text)
		{
			const string folder = "Library/TerrainSpike";
			Directory.CreateDirectory(folder);
			File.WriteAllText($"{folder}/{part}.md", text);
			File.WriteAllText($"{folder}/09-config.md",
				$"## 9. Configuration\n\nUnity {Application.unityVersion}, {SystemInfo.operatingSystem}, " +
				$"{SystemInfo.processorType}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, " +
				$"copyTextureSupport={SystemInfo.copyTextureSupport}, globalTextureMipmapLimit={QualitySettings.globalTextureMipmapLimit}, " +
				$"heightmapFormat={UnityEngine.Terrain.heightmapFormat}, UTC {DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)}\n");
			return text;
		}

		public override string ToString()
		{
			return _text.ToString();
		}
	}
}
