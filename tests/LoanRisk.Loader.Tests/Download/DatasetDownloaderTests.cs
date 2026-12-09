using System.Net;
using System.Text;
using LoanRisk.Loader.Download;

namespace LoanRisk.Loader.Tests.Download;

public class DatasetDownloaderTests
{
    // SHA-256 of the ASCII text "hello".
    private const string HelloSha256 = "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824";

    private sealed class StubHandler(string body) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.ASCII) });
        }
    }

    private static string TempFile() => Path.Combine(Path.GetTempPath(), $"loanrisk-{Guid.NewGuid():N}.csv");

    [Fact]
    public async Task Downloads_verifies_and_renames_the_file()
    {
        var destination = TempFile();
        using var handler = new StubHandler("hello");
        using var http = new HttpClient(handler);
        try
        {
            await new DatasetDownloader(http, TextWriter.Null)
                .DownloadAsync(new Uri("https://example.test/x.csv"), destination, HelloSha256, TestContext.Current.CancellationToken);

            Assert.Equal("hello", await File.ReadAllTextAsync(destination, TestContext.Current.CancellationToken));
            Assert.False(File.Exists(destination + ".part"));
        }
        finally
        {
            File.Delete(destination);
        }
    }

    [Fact]
    public async Task Wrong_checksum_fails_and_leaves_no_complete_file()
    {
        var destination = TempFile();
        using var handler = new StubHandler("tampered");
        using var http = new HttpClient(handler);
        try
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => new DatasetDownloader(http, TextWriter.Null)
                .DownloadAsync(new Uri("https://example.test/x.csv"), destination, HelloSha256, TestContext.Current.CancellationToken));

            Assert.False(File.Exists(destination));
        }
        finally
        {
            File.Delete(destination + ".part");
        }
    }

    [Fact]
    public async Task Existing_file_with_right_checksum_is_not_downloaded_again()
    {
        var destination = TempFile();
        await File.WriteAllTextAsync(destination, "hello", TestContext.Current.CancellationToken);
        using var handler = new StubHandler("other");
        using var http = new HttpClient(handler);
        try
        {
            await new DatasetDownloader(http, TextWriter.Null)
                .DownloadAsync(new Uri("https://example.test/x.csv"), destination, HelloSha256, TestContext.Current.CancellationToken);

            Assert.Equal(0, handler.Calls);
        }
        finally
        {
            File.Delete(destination);
        }
    }
}
