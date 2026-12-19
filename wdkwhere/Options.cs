using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

using CommandLine;

using Microsoft.Win32;

namespace Nefarius.Tools.WDKWhere;

[SuppressMessage("ReSharper", "UnusedMember.Global")]
internal enum SubDirectory
{
    Bin,
    Build,
    CoreSystem,
    CrossCertificates,
    Include,
    Lib,
    Licenses,
    Manifests,
    Tools
}

/// <summary>
///     Common options shared across all commands.
/// </summary>
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global")]
internal abstract class GlobalOptions
{
    [Option("build", HelpText = "Looks for a specific WDK build version (e.g. \"10.0.22621.0\").")]
    public Version? Build { get; set; } = null;

    [Option("subdir", HelpText = "The subdirectory within the SDK root.")]
    public SubDirectory SubDirectory { get; set; } = SubDirectory.Bin;

    [Option("arch", HelpText = "The architecture (where the SDK subdirectory is organized by architecture).")]
    public Architecture Architecture { get; set; } = RuntimeInformation.OSArchitecture;

    public string ResolvePath()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new InvalidOperationException("This tool is only useful on Windows.");
        }

        const string installedRootsPath = @"SOFTWARE\Microsoft\Windows Kits\Installed Roots";

        using RegistryKey registry32 = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using RegistryKey registry64 = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey? installedRoots32 = registry32.OpenSubKey(installedRootsPath);
        using RegistryKey? installedRoots64 = registry64.OpenSubKey(installedRootsPath);
        string? kitsRoot10 = installedRoots32?.GetValue("KitsRoot10") as string
            ?? installedRoots64?.GetValue("KitsRoot10") as string;

        if (string.IsNullOrEmpty(kitsRoot10))
        {
            throw new InvalidOperationException("KitsRoot10 registry value not found.");
        }

        string subdirectory = Path.Combine(kitsRoot10, SubDirectory.ToString());
        if (!Directory.Exists(subdirectory))
        {
            throw new InvalidOperationException($"Path {subdirectory} not found.");
        }

        string? path = Directory.EnumerateDirectories(subdirectory)
            .Select(directory => (Directory: directory, Version: Version.TryParse(Path.GetFileName(directory),
                out Version? version) ? version : null))
            .Where(candidate => candidate.Version is not null && (Build is null || candidate.Version == Build))
            .OrderByDescending(candidate => candidate.Version)
            .Select(candidate => SubDirectory is SubDirectory.Include or SubDirectory.Lib or SubDirectory.Build
                ? candidate.Directory
                : Path.Combine(candidate.Directory, Architecture.ToString()))
            .FirstOrDefault(Directory.Exists);

        return path ?? throw new InvalidOperationException(Build is null
            ? $"No installed SDK path found under {subdirectory} for {Architecture}."
            : $"No installed SDK path found under {subdirectory} for build {Build} and {Architecture}.");
    }
}

/// <summary>
///     The default verb that just prints the absolute installation path on success.
/// </summary>
[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global")]
[Verb("query", true, HelpText = "Query the WDK path.")]
internal sealed class QueryOptions : GlobalOptions
{
}

/// <summary>
///     Runs an application within the WDK directory and optional supplied arguments.
/// </summary>
[Verb("run", HelpText = "Run the program with the specified filename and arguments.")]
[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global")]
internal sealed class RunOptions : GlobalOptions
{
    /// <summary>
    ///     The relative program filename including extension.
    /// </summary>
    [Value(0, MetaName = "filename", HelpText = "The filename to process.", Required = true)]
    public required string Filename { get; set; }
}

/// <summary>
///     Opens the WDK path in explorer.
/// </summary>
[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global")]
[Verb("open", HelpText = "Opens the WDK path in explorer.")]
internal sealed class OpenOptions : GlobalOptions
{
}