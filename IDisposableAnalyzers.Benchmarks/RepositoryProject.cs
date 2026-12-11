namespace IDisposableAnalyzers.Benchmarks;

using System;
using System.IO;

/// <summary>
/// Finds the projects of this repository from the location of the running assembly.
/// Gu.Roslyn.Asserts.ProjectFile.Find searches only below a .sln file, and the solution is a .slnx file.
/// </summary>
internal static class RepositoryProject
{
    private const string SolutionFileName = "IDisposableAnalyzers.slnx";

    /// <summary>
    /// Gets the directory that contains the solution file.
    /// </summary>
    internal static DirectoryInfo SolutionDirectory { get; } = FindSolutionDirectory(new DirectoryInfo(AppContext.BaseDirectory));

    /// <summary>
    /// Finds a project file, in the folder of the same name below the solution directory.
    /// </summary>
    /// <param name="projectFile">The name of the project file, such as ValidCode.csproj.</param>
    /// <returns>The project file.</returns>
    internal static FileInfo Find(string projectFile)
    {
        FileInfo file = new(Path.Combine(SolutionDirectory.FullName, Path.GetFileNameWithoutExtension(projectFile), projectFile));
        return file.Exists
            ? file
            : throw new InvalidOperationException($"Did not find {projectFile} in {SolutionDirectory.FullName}.");
    }

    private static DirectoryInfo FindSolutionDirectory(DirectoryInfo directory)
    {
        if (File.Exists(Path.Combine(directory.FullName, SolutionFileName)))
        {
            return directory;
        }

        return directory.Parent is { } parent
            ? FindSolutionDirectory(parent)
            : throw new InvalidOperationException($"Did not find {SolutionFileName} in the parent directories of {AppContext.BaseDirectory}.");
    }
}
