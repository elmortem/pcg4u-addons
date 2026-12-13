namespace PCG.Setup
{
	public class PcgGitSourceResolution
	{
		public PcgGitDependency Source { get; }
		public PcgGitTagState State { get; }
		public string Error { get; }
		public string Identifier { get; }

		public PcgGitSourceResolution(PcgGitDependency source, PcgGitTagState state, string error, string identifier)
		{
			Source = source;
			State = state;
			Error = error ?? string.Empty;
			Identifier = identifier;
		}
	}
}
