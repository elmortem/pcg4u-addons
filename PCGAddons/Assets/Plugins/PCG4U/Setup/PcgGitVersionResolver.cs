using System.Collections.Generic;
using System.Threading.Tasks;

namespace PCG.Setup
{
	public static class PcgGitVersionResolver
	{
		public static string ChooseIdentifier(PcgGitDependency source, PcgGitTagState state)
		{
			if (state == PcgGitTagState.Missing)
				throw new System.InvalidOperationException("Missing pinned dependency: " + source.PackageName + "/" + source.Version);
			return PcgPackageIdentifier.Build(source.GitUrl, source.PackageName, source.Version);
		}

		public static PcgGitSourceResolution Resolve(PcgGitDependency source)
		{
			if (source.PackageName.StartsWith("com.elmortem.pcg.", System.StringComparison.Ordinal))
			{
				return PcgLocalExtras.Resolve(source);
			}
			if (string.IsNullOrEmpty(source.Version))
				return new PcgGitSourceResolution(source, PcgGitTagState.NotPinned, null, ChooseIdentifier(source, PcgGitTagState.NotPinned));
			var repositoryUrl = PcgGitRemote.GetRepositoryUrl(source.GitUrl);
			var tagName = PcgGitRemote.GetTagName(source.PackageName, source.Version);
			var state = PcgGitRemote.QueryTag(repositoryUrl, tagName, out var error);
			return new PcgGitSourceResolution(source, state, error, ChooseIdentifier(source, state));
		}

		public static Task<PcgGitSourceResolution[]> ResolveAsync(IReadOnlyList<PcgGitDependency> sources)
		{
			var tasks = new Task<PcgGitSourceResolution>[sources.Count];
			for (int i = 0; i < sources.Count; i++)
			{
				var source = sources[i];
				tasks[i] = Task.Run(() => Resolve(source));
			}
			return Task.WhenAll(tasks);
		}
	}
}
