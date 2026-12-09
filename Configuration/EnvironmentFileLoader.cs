using DotNetEnv;

namespace PerformanceMonitoring.Configuration;

/// <summary>
/// Locates the git-ignored Neon environment files so the application reads the same
/// configuration whether it is started from the project directory, from the build
/// output, or through a published deployment. Without this, <c>dotnet run</c> only
/// found <c>.env.local</c> when the current working directory happened to be the
/// project root.
/// </summary>
internal static class EnvironmentFileLoader
{
    private static readonly string[] FileNames = [".env.local", ".env"];

    /// <summary>
    /// How far above the application binaries to look for environment files. The
    /// development output directory (<c>bin/Debug/net10.0</c>) sits three levels below
    /// the project root.
    /// </summary>
    private const int MaxAncestorDepth = 5;

    /// <summary>
    /// Loads the nearest environment files without overriding variables that are
    /// already present in the process environment, and returns the files that were used.
    /// </summary>
    public static IReadOnlyList<string> Load()
    {
        var files = FindFiles();
        if (files.Count > 0)
        {
            Env.NoClobber().LoadMulti(files.ToArray());
        }

        return files;
    }

    private static List<string> FindFiles()
    {
        var directories = CandidateDirectories();
        var files = new List<string>();

        // Local overrides (.env.local) are always considered before .env.
        foreach (var fileName in FileNames)
        {
            foreach (var directory in directories)
            {
                var candidate = Path.Combine(directory, fileName);
                if (!File.Exists(candidate))
                {
                    continue;
                }

                if (!files.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                {
                    files.Add(candidate);
                }
            }
        }

        return files;
    }

    private static List<string> CandidateDirectories()
    {
        var directories = AddDirectoryWithAncestors(Directory.GetCurrentDirectory(), []);
        return AddDirectoryWithAncestors(AppContext.BaseDirectory, directories);
    }

    private static List<string> AddDirectoryWithAncestors(string start, List<string> directories)
    {
        DirectoryInfo? current;
        try
        {
            current = new DirectoryInfo(start);
        }
        catch (ArgumentException)
        {
            return directories;
        }

        for (var depth = 0; depth <= MaxAncestorDepth && current is not null; depth++)
        {
            if (!directories.Contains(current.FullName, StringComparer.OrdinalIgnoreCase))
            {
                directories.Add(current.FullName);
            }

            current = current.Parent;
        }

        return directories;
    }
}
