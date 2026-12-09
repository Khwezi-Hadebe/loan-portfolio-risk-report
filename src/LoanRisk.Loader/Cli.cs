using LoanRisk.Loader.Config;
using LoanRisk.Loader.Data;
using LoanRisk.Loader.Download;

namespace LoanRisk.Loader;

/// <summary>Maps a command name to the code that runs it. Kept deliberately small: no framework.</summary>
internal static class Cli
{
    private sealed record Command(string Description, Func<LoaderSettings, TextWriter, CancellationToken, Task> Run);

    private static readonly Dictionary<string, Command> Commands = new(StringComparer.OrdinalIgnoreCase)
    {
        ["config"] = new("Show the resolved settings (password masked)", ShowConfigAsync),
        ["ping"] = new("Check that SQL Server is reachable", PingAsync),
        ["download"] = new("Download the Lending Club CSV (1.6 GB) and verify its checksum", DownloadAsync),
        ["deploy"] = new("Create the database and run sql/deploy/*.sql", DeployAsync),
        ["load"] = new("Bulk-load the CSV into stg.loan, then build dw.loan", LoadAsync),
        ["build"] = new("Rebuild dw.loan from stg.loan without reloading the CSV", BuildAsync),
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
        catch (Exception ex) when (ex is InvalidOperationException or IOException or InvalidDataException
            or Microsoft.Data.SqlClient.SqlException or HttpRequestException)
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

    private static async Task DownloadAsync(LoaderSettings settings, TextWriter output, CancellationToken cancellationToken)
    {
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("loanrisk-loader/1.0");
        var downloader = new DatasetDownloader(http, output);
        await downloader.DownloadAsync(new Uri(DatasetSource.Url), settings.CsvPath, DatasetSource.Sha256, cancellationToken);
    }

    private static async Task DeployAsync(LoaderSettings settings, TextWriter output, CancellationToken cancellationToken)
    {
        await new DatabaseDeployer(settings, output).DeployAsync(cancellationToken);
        await output.WriteLineAsync("Deploy complete.");
    }

    private static async Task LoadAsync(LoaderSettings settings, TextWriter output, CancellationToken cancellationToken)
    {
        var workflow = new LoadWorkflow(settings.ConnectionString(), output);
        await workflow.RunAsync(settings.CsvPath, settings.MaxRows, cancellationToken);
    }

    private static async Task BuildAsync(LoaderSettings settings, TextWriter output, CancellationToken cancellationToken) =>
        await new LoadWorkflow(settings.ConnectionString(), output).BuildLoanBookAsync(cancellationToken);
}
