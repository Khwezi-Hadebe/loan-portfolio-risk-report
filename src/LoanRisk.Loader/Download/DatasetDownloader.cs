using System.Security.Cryptography;

namespace LoanRisk.Loader.Download;

/// <summary>
/// Downloads a file once and proves it is the expected one with a SHA-256 checksum.
/// Writes to a <c>.part</c> file first, so an interrupted download never looks complete.
/// </summary>
internal sealed class DatasetDownloader(HttpClient http, TextWriter log)
{
    private const long ProgressEveryBytes = 200L * 1024 * 1024;

    public async Task DownloadAsync(Uri url, string destination, string expectedSha256, CancellationToken cancellationToken)
    {
        if (File.Exists(destination))
        {
            await log.WriteLineAsync($"{destination} already exists; verifying checksum...");
            await using var existing = File.OpenRead(destination);
            var actual = await ComputeSha256Async(existing, cancellationToken);
            EnsureChecksum(actual, expectedSha256, destination);
            await log.WriteLineAsync("Checksum OK, nothing to download.");
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var partial = destination + ".part";
        await log.WriteLineAsync($"Downloading {url}");

        using (var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var target = File.Create(partial);
            var actual = await CopyAndHashAsync(source, target, response.Content.Headers.ContentLength, cancellationToken);
            EnsureChecksum(actual, expectedSha256, url.ToString());
        }

        File.Move(partial, destination, overwrite: true);
        await log.WriteLineAsync($"Saved {destination} (checksum OK).");
    }

    public static async Task<string> ComputeSha256Async(Stream stream, CancellationToken cancellationToken)
    {
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexStringLower(hash);
    }

    public static void EnsureChecksum(string actual, string expected, string what)
    {
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                $"Checksum mismatch for {what}: expected {expected}, got {actual}. Delete the file and download again.");
        }
    }

    private async Task<string> CopyAndHashAsync(Stream source, Stream target, long? totalBytes, CancellationToken cancellationToken)
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[1024 * 1024];
        long copied = 0;
        long nextReport = ProgressEveryBytes;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            hasher.AppendData(buffer, 0, read);
            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            copied += read;
            if (copied >= nextReport)
            {
                await log.WriteLineAsync(FormatProgress(copied, totalBytes));
                nextReport += ProgressEveryBytes;
            }
        }

        return Convert.ToHexStringLower(hasher.GetHashAndReset());
    }

    private static string FormatProgress(long copied, long? total) =>
        total is > 0
            ? $"  {copied / 1_048_576:N0} of {total.Value / 1_048_576:N0} MB ({100.0 * copied / total.Value:F0}%)"
            : $"  {copied / 1_048_576:N0} MB";
}
