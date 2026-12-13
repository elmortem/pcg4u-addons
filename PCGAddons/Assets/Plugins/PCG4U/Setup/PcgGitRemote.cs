using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace PCG.Setup
{
	public static class PcgGitRemote
	{
		public const int QueryTimeoutMilliseconds = 30000;

		private const string PathParameter = "path=";

		public static string GetRepositoryUrl(string gitUrl)
		{
			if (string.IsNullOrEmpty(gitUrl))
				return string.Empty;
			var end = gitUrl.IndexOfAny(new[] { '?', '#' });
			return end < 0 ? gitUrl : gitUrl.Substring(0, end);
		}

		public static string GetPackagePath(string gitUrl)
		{
			if (string.IsNullOrEmpty(gitUrl))
				return string.Empty;
			var queryStart = gitUrl.IndexOf('?');
			if (queryStart < 0)
				return string.Empty;
			var fragmentStart = gitUrl.IndexOf('#', queryStart);
			var query = fragmentStart < 0
				? gitUrl.Substring(queryStart + 1)
				: gitUrl.Substring(queryStart + 1, fragmentStart - queryStart - 1);
			foreach (var parameter in query.Split('&'))
			{
				if (parameter.StartsWith(PathParameter, StringComparison.Ordinal))
					return Uri.UnescapeDataString(parameter.Substring(PathParameter.Length)).Trim('/');
			}
			return string.Empty;
		}

		public static string GetTagName(string packageName, string version)
		{
			return packageName + "/" + version;
		}

		public static PcgGitTagState QueryTag(string repositoryUrl, string tagName, out string error)
		{
			var arguments = "ls-remote --exit-code --tags \"" + repositoryUrl + "\" \"refs/tags/" + tagName + "\"";
			var exitCode = Run(arguments, null, QueryTimeoutMilliseconds, out _, out error);
			if (exitCode == 0)
				return PcgGitTagState.Exists;
			if (exitCode == 2)
				return PcgGitTagState.Missing;
			return PcgGitTagState.Failed;
		}

		public static int Run(string arguments, string workingDirectory, int timeoutMilliseconds, out string output, out string error)
		{
			var startInfo = new ProcessStartInfo("git", arguments)
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				StandardOutputEncoding = Encoding.UTF8,
				StandardErrorEncoding = Encoding.UTF8
			};
			if (!string.IsNullOrEmpty(workingDirectory))
				startInfo.WorkingDirectory = workingDirectory;
			startInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
			try
			{
				using (var process = Process.Start(startInfo))
				{
					var outputTask = process.StandardOutput.ReadToEndAsync();
					var errorTask = process.StandardError.ReadToEndAsync();
					if (!process.WaitForExit(timeoutMilliseconds))
					{
						process.Kill();
						output = string.Empty;
						error = "git " + arguments + " did not finish in " + timeoutMilliseconds / 1000 + " s.";
						return -1;
					}
					process.WaitForExit();
					output = outputTask.Result;
					error = errorTask.Result;
					return process.ExitCode;
				}
			}
			catch (Win32Exception exception)
			{
				output = string.Empty;
				error = "Git is not available: " + exception.Message;
				return -1;
			}
		}
	}
}
