using LoanRisk.Loader;
using LoanRisk.Loader.Config;

DotEnv.LoadIfPresent(".env");

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

return await Cli.RunAsync(args, LoaderSettings.FromEnvironment, Console.Out, Console.Error, cancellation.Token);
