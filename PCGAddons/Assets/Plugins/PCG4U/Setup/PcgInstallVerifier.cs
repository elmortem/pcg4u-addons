using System.Collections.Generic;

namespace PCG.Setup
{
	public static class PcgInstallVerifier
	{
		public static void Verify(IReadOnlyDictionary<string, string> installedVersions, IReadOnlyList<PcgGitSourceResolution> resolutions, List<string> errors, List<string> warnings)
		{
			foreach (var resolution in resolutions)
			{
				var source = resolution.Source;
				if (!installedVersions.TryGetValue(source.PackageName, out var installedVersion))
				{
					errors.Add(source.PackageName + " is not installed.");
					continue;
				}
				if (resolution.State == PcgGitTagState.NotPinned || installedVersion == source.Version)
					continue;
				if (resolution.State == PcgGitTagState.Missing)
					warnings.Add(source.PackageName + " " + installedVersion + " is installed from the default branch, because tag " + PcgGitRemote.GetTagName(source.PackageName, source.Version) + " does not exist.");
				else
					errors.Add(source.PackageName + ": expected version " + source.Version + ", installed version " + installedVersion + ".");
			}
		}
	}
}
