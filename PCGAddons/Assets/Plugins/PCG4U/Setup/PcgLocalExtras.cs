using System;
using System.IO;
using System.Text.RegularExpressions;

namespace PCG.Setup
{
	public static class PcgLocalExtras
	{
		public const string Root = "Assets/PCG4UExtras";
		private const string Cache = "PCG4UArchives~";

		public static bool Supports(string current, string minimum)
		{
			return Version.TryParse(current, out var actual) && Version.TryParse(minimum, out var required) && actual >= required;
		}

		public static string ReadCoreVersion()
		{
			var json = File.ReadAllText("Assets/Plugins/PCG4U/package.json");
			return Regex.Match(json, "\"version\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value;
		}

		public static PcgGitSourceResolution Resolve(PcgGitDependency source)
		{
			if (!Regex.IsMatch(source.PackageName, @"^com\.elmortem\.pcg\.[a-z0-9]+$") || !Version.TryParse(source.Version, out _))
			{
				throw new InvalidDataException("Invalid PCG package identifier.");
			}
			var version = ReadCoreVersion();
			if (!Supports(version, source.MinimumCore))
			{
				throw new InvalidOperationException(source.PackageName + " requires PCG4U " + source.MinimumCore + " or later. Installed: " + version);
			}
			var file = source.PackageName + "-" + source.Version + ".tgz";
			var package = Path.Combine(Root, file + ".bytes");
			if (!File.Exists(package))
			{
				throw new FileNotFoundException("Import the matching Extras .unitypackage first. Missing " + package);
			}
			var directory = Path.Combine("Packages", Cache);
			Directory.CreateDirectory(directory);
			var target = Path.Combine(directory, file);
			if (!File.Exists(target))
			{
				File.Copy(package, target);
			}
			else if (!System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(package), File.ReadAllBytes(target)))
			{
				throw new InvalidDataException("Two different archives have the same version: " + file);
			}
			return new PcgGitSourceResolution(source, PcgGitTagState.Local, null, "file:" + Cache + "/" + file);
		}
	}
}
