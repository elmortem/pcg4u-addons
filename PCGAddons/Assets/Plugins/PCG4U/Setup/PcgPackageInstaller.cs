using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace PCG.Setup
{
	public static class PcgPackageInstaller
	{
		private const string DialogTitle = "PCG4U Setup";

		public static event Action Completed;

		private static Task<PcgGitSourceResolution[]> _resolveTask;
		private static List<string> _fixedIdentifiers;
		private static PcgGitSourceResolution[] _resolutions;
		private static AddAndRemoveRequest _request;

		public static bool IsResolving => _resolveTask != null;

		public static bool IsBusy => IsResolving || (_request != null && !_request.IsCompleted);

		public static void Install(string[] identifiers)
		{
			InstallResolved(Array.Empty<PcgGitDependency>(), identifiers);
		}

		public static void InstallResolved(IReadOnlyList<PcgGitDependency> gitSources, IReadOnlyList<string> fixedIdentifiers)
		{
			if (IsBusy)
				return;
			_fixedIdentifiers = new List<string>(fixedIdentifiers);
			_resolveTask = PcgGitVersionResolver.ResolveAsync(gitSources);
			EditorApplication.update += OnResolveUpdate;
		}

		private static void OnResolveUpdate()
		{
			if (!_resolveTask.IsCompleted)
				return;
			EditorApplication.update -= OnResolveUpdate;
			var task = _resolveTask;
			var identifiers = _fixedIdentifiers;
			_resolveTask = null;
			_fixedIdentifiers = null;
			if (task.IsFaulted)
			{
				EditorUtility.DisplayDialog(DialogTitle, "Package version check failed:\n" + task.Exception.GetBaseException().Message, "OK");
				Completed?.Invoke();
				return;
			}
			_resolutions = task.Result;
			var index = 0;
			foreach (var resolution in _resolutions)
			{
				ReportResolution(resolution);
				identifiers.Insert(index++, resolution.Identifier);
			}
			if (identifiers.Count == 0)
			{
				_resolutions = null;
				Completed?.Invoke();
				return;
			}
			_request = Client.AddAndRemove(identifiers.ToArray());
			EditorApplication.update += OnInstallUpdate;
		}

		private static void OnInstallUpdate()
		{
			if (!_request.IsCompleted)
				return;
			EditorApplication.update -= OnInstallUpdate;
			var request = _request;
			var resolutions = _resolutions;
			_request = null;
			_resolutions = null;
			if (request.Status == StatusCode.Failure)
				EditorUtility.DisplayDialog(DialogTitle,
					"Package installation failed:\n" + request.Error.message +
					"\n\nIf you installed via Git, make sure Git is installed and available in PATH.",
					"OK");
			else
				Verify(request.Result, resolutions);
			Completed?.Invoke();
		}

		private static void ReportResolution(PcgGitSourceResolution resolution)
		{
			var source = resolution.Source;
			if (resolution.State == PcgGitTagState.Missing)
				Debug.LogWarning("PCG4U Extras: tag '" + PcgGitRemote.GetTagName(source.PackageName, source.Version) + "' is not found in " + PcgGitRemote.GetRepositoryUrl(source.GitUrl) + ". " + source.PackageName + " is installed from the default branch.");
			else if (resolution.State == PcgGitTagState.Failed)
				Debug.LogWarning("PCG4U Extras: cannot check the tag of " + source.PackageName + " " + source.Version + ", the pinned version is installed. " + resolution.Error.Trim());
		}

		private static void Verify(PackageCollection packages, IReadOnlyList<PcgGitSourceResolution> resolutions)
		{
			var installedVersions = new Dictionary<string, string>();
			foreach (var package in packages)
				installedVersions[package.name] = package.version;
			var errors = new List<string>();
			var warnings = new List<string>();
			PcgInstallVerifier.Verify(installedVersions, resolutions, errors, warnings);
			foreach (var warning in warnings)
				Debug.LogWarning("PCG4U Extras: " + warning);
			if (errors.Count == 0)
				return;
			foreach (var error in errors)
				Debug.LogError("PCG4U Extras: " + error);
			EditorUtility.DisplayDialog(DialogTitle, "Package installation finished with problems:\n" + string.Join("\n", errors), "OK");
		}
	}
}
