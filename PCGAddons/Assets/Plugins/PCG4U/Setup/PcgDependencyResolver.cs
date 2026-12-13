using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCG.Setup
{
	public static class PcgDependencyResolver
	{
		public static bool TryCollect(PcgExtrasPackageEntry entry, PcgExtrasCatalog catalog, List<PcgGitDependency> sources)
		{
			return TryCollect(entry, catalog, NeedsInstall, sources);
		}

		public static bool TryCollect(PcgExtrasPackageEntry entry, PcgExtrasCatalog catalog, Func<PcgGitDependency, bool> filter, List<PcgGitDependency> sources)
		{
			var visited = new HashSet<string> { entry.PackageName };
			return Collect(entry, catalog, filter, visited, sources);
		}

		public static PcgGitDependency ToSource(PcgExtrasPackageEntry entry)
		{
			return new PcgGitDependency
			{
				PackageName = entry.PackageName,
				GitUrl = entry.GitUrl,
				Version = entry.Version,
				MinimumCore = entry.MinimumCore
			};
		}

		public static PcgExtrasPackageEntry FindEntry(PcgExtrasCatalog catalog, string packageName)
		{
			foreach (var candidate in catalog.Packages)
			{
				if (candidate.PackageName == packageName)
					return candidate;
			}
			return null;
		}

		private static bool Collect(PcgExtrasPackageEntry entry, PcgExtrasCatalog catalog, Func<PcgGitDependency, bool> filter, HashSet<string> visited, List<PcgGitDependency> sources)
		{
			foreach (var addonName in entry.AddonDependencies)
			{
				if (!visited.Add(addonName))
					continue;
				var addonEntry = FindEntry(catalog, addonName);
				if (addonEntry == null)
				{
					Debug.LogError("PCG4U Extras: dependency '" + addonName + "' is not found in PcgExtrasCatalog. Installation aborted.");
					return false;
				}
				if (!Collect(addonEntry, catalog, filter, visited, sources))
					return false;
				var addonSource = ToSource(addonEntry);
				if (filter(addonSource))
					sources.Add(addonSource);
			}
			foreach (var gitDependency in entry.GitDependencies)
			{
				if (!visited.Add(gitDependency.PackageName))
					continue;
				if (filter(gitDependency))
					sources.Add(gitDependency);
			}
			return true;
		}

		private static bool NeedsInstall(PcgGitDependency source)
		{
			var installedVersion = PcgPackageUtility.GetInstalledVersion(source.PackageName);
			if (installedVersion == null)
				return true;
			if (string.IsNullOrEmpty(source.Version))
				return false;
			return installedVersion != source.Version;
		}
	}
}
