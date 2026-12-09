using LoanRisk.Loader.Config;
using LoanRisk.Loader.Data;

namespace LoanRisk.Loader;

/// <summary>Maps a command name to the code that runs it. Kept deliberately small: no framework.</summary>
internal static class Cli
{
    private sealed record Command(string Description, Func<LoaderSettings, TextWriter, CancellationToken, Task> Run);

    private static readonly Dictionary<string, Command> Commands = new(StringComparer.OrdinalIgnoreCase)
    {
        ["config"] = new("Show the resolved settings (password masked)", ShowConfigAsync),
        ["ping"] = new("Check that SQL Server is reachable", PingAsync),
    };

    public static async Task<int> RunAsync(
        string[] args,
        Func<LoaderSettings> loadSettings,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        if (args.Length != 1 || !Commands.TryGetValue(args[0], out var command))
        {
            await WriteUsageAsync(args.Length == 0 ? null : args[0], error);
            return 2;
        }

        try
        {
            await command.Run(loadSettings(), output, cancellationToken);
            return 0;
        }
        catch (OperationCanceledException)
        {
            await error.WriteLineAsync("Cancelled.");
            return 130;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or Microsoft.Data.SqlClient.SqlException or HttpRequestException)
        {
            await error.WriteLineAsync($"Error: {ex.Message}");
            return 1;
        }
    }

    private static async Task WriteUsageAsync(string? unknown, TextWriter error)
    {
        if (unknown is not null)
        {
            await error.WriteLineAsync($"Unknown command '{unknown}'.");
        }

        await error.WriteLineAsync("Usage: loanrisk <command>");
        foreach (var (name, command) in Commands)
        {
            await error.WriteLineAsync($"  {name,-10} {command.Description}");
        }
    }

    private static async Task ShowConfigAsync(LoaderSettings settings, TextWriter output, CancellationToken _)
    {
        foreach (var line in settings.Describe())
        {
            await output.WriteLineAsync(line);
        }
    }

    private static async Task PingAsync(LoaderSettings settings, TextWriter output, CancellationToken cancellationToken)
    {
        var version = await SqlServer.GetVersionAsync(settings.ConnectionString("master"), cancellationToken);
        await output.WriteLineAsync($"Connected to {settings.SqlHost},{settings.SqlPort}: {version}");
    }
}
