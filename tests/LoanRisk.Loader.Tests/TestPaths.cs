namespace LoanRisk.Loader.Tests;

internal static class TestPaths
{
    /// <summary>The folder that holds LoanRisk.slnx, found by walking up from the test binaries.</summary>
    public static string RepositoryRoot { get; } = FindRoot();

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "LoanRisk.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Could not find LoanRisk.slnx above the test output folder.");
    }
}
