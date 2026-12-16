using System.IO;

namespace TravelBook.Services;

public static class ApiEndpoint
{
    public static Uri BaseAddress { get; } = Resolve();

    private static Uri Resolve()
    {
        var value =
            Environment.GetEnvironmentVariable("TRAVELBOOK_API_URL");

        var config =
            Path.Combine(AppContext.BaseDirectory, "api-url.txt");

        if (string.IsNullOrWhiteSpace(value) && File.Exists(config))
        {
            value = File.ReadAllText(config).Trim();
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            value = "https://localhost:7090/";
        }

        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || uri.AbsolutePath != "/")
        {
            throw new InvalidOperationException(
                "TRAVELBOOK_API_URL must be an HTTPS server root URL without path, credentials, query, or fragment.");
        }

        return uri;
    }
}
