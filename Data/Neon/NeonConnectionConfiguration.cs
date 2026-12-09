using System.Net;
using Npgsql;

namespace PerformanceMonitoring.Data.Neon;

/// <summary>
/// Validated Neon PostgreSQL connection settings.
///
/// The value is checked before Npgsql is asked to connect, so a missing, malformed or
/// placeholder <c>DATABASE_URL</c> fails with an actionable message instead of a raw
/// DNS error from inside the database initializer. The password is never included in
/// exception messages or log output.
/// </summary>
public sealed class NeonConnectionConfiguration
{
    public const string VariableName = "DATABASE_URL";

    private const int DefaultPort = 5432;

    private static readonly string[] PlaceholderHostNames =
    [
        "host",
        "hostname",
        "your-host",
        "your-hostname",
        "your_neon_host",
        "db",
        "database",
        "example.com",
        "placeholder",
        "changeme"
    ];

    private static readonly string[] PlaceholderHostFragments =
    [
        "your-",
        "your_",
        "placeholder",
        "changeme",
        "replace-me",
        "xxx",
        "example.",
        "<",
        ">"
    ];

    private NeonConnectionConfiguration(
        string host,
        int port,
        string database,
        string username,
        string password,
        string source)
    {
        Host = host;
        Port = port;
        Database = database;
        Username = username;
        Password = password;
        Source = source;
    }

    public string Host { get; }

    public int Port { get; }

    public string Database { get; }

    public string Username { get; }

    internal string Password { get; }

    /// <summary>Where the effective value came from, for safe startup diagnostics.</summary>
    public string Source { get; }

    /// <summary>
    /// Secret-free summary that is safe to log: host, port, database and whether a
    /// password is present.
    /// </summary>
    public string Describe() =>
        $"{Host}:{Port}/{Database} (password {(string.IsNullOrEmpty(Password) ? "missing" : "set")})";

    public override string ToString() => Describe();

    /// <summary>
    /// Reads the effective <c>DATABASE_URL</c> after the environment files have been
    /// loaded and validates it. <paramref name="valueSetBeforeFileLoad"/> distinguishes a
    /// value inherited from the process environment (which takes precedence over
    /// <c>.env.local</c>) from one supplied by an environment file.
    /// </summary>
    public static NeonConnectionConfiguration Load(
        string? valueSetBeforeFileLoad,
        IReadOnlyList<string> environmentFiles)
    {
        var source = DescribeSource(valueSetBeforeFileLoad, environmentFiles);
        return Parse(Environment.GetEnvironmentVariable(VariableName), source);
    }

    /// <summary>
    /// Validates a PostgreSQL connection URL. <paramref name="source"/> is used in error
    /// messages only; the value itself is never echoed because it contains a password.
    /// </summary>
    public static NeonConnectionConfiguration Parse(string? rawValue, string source)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            throw new InvalidOperationException(
                $"""
                {VariableName} is not set.
                Source: {source}.
                Add the Neon pooled connection URL to the git-ignored .env.local file in the
                project root, or set the {VariableName} environment variable before starting
                the application. Run `neon link` (or `neon env pull`) to write it.
                """);
        }

        var value = rawValue.Trim();

        if (value.StartsWith('"') || value.StartsWith('\''))
        {
            throw new InvalidOperationException(
                $"""
                {VariableName} is wrapped in quotes.
                Source: {source}.
                Remove the surrounding quotes in the environment file; the value itself is
                not shown here because it contains the database password.
                """);
        }

        if (!value.Contains("://", StringComparison.Ordinal) && value.Contains('='))
        {
            throw new InvalidOperationException(
                $"""
                {VariableName} looks like a libpq keyword/value connection string.
                Source: {source}.
                Use the URL form instead: postgresql://<user>:<password>@<endpoint>/<database>
                """);
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != "postgres" && uri.Scheme != "postgresql"))
        {
            throw new InvalidOperationException(
                $"""
                {VariableName} is not a valid PostgreSQL URL.
                Source: {source}.
                It must start with postgres:// or postgresql:// followed by
                <user>:<password>@<host>:<port>/<database>. The value is not shown here
                because it contains the database password.
                """);
        }

        var host = uri.Host;
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException(
                $"""
                {VariableName} has no host name.
                Source: {source}.
                Copy the complete pooled connection URL for the branch, for example
                postgresql://<user>:<password>@<endpoint>-pooler.<region>.aws.neon.tech/<database>.
                """);
        }

        if (IsPlaceholderHost(host))
        {
            throw new InvalidOperationException(
                $"""
                {VariableName} still contains a placeholder host name: {host}
                Source: {source}.
                Replace it with the real endpoint host from the Neon console (Project ->
                Connection string) or by running `neon env pull`. Do not start the
                application with placeholder connection settings.
                """);
        }

        if (!IsLocalHost(host) && !IPAddress.TryParse(host, out _) && !host.Contains('.'))
        {
            throw new InvalidOperationException(
                $"""
                {VariableName} uses an incomplete host name: {host}
                Source: {source}.
                Neon endpoints are fully qualified, for example
                <endpoint>-pooler.<region>.aws.neon.tech. Check that the connection URL was
                copied completely.
                """);
        }

        var database = Uri.UnescapeDataString(uri.AbsolutePath.Trim('/'));
        if (string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException(
                $"""
                {VariableName} does not name a database.
                Source: {source}.
                The URL must end with the database name, for example .../<database>.
                """);
        }

        var credentials = uri.UserInfo.Split(':', 2);
        if (credentials.Length != 2 ||
            string.IsNullOrWhiteSpace(credentials[0]) ||
            string.IsNullOrWhiteSpace(credentials[1]))
        {
            throw new InvalidOperationException(
                $"""
                {VariableName} is missing the database user name or password.
                Source: {source}.
                The URL must include both, for example postgresql://<user>:<password>@<host>/<database>.
                """);
        }

        return new NeonConnectionConfiguration(
            host,
            uri.IsDefaultPort ? DefaultPort : uri.Port,
            database,
            Uri.UnescapeDataString(credentials[0]),
            Uri.UnescapeDataString(credentials[1]),
            source);
    }

    private static bool IsPlaceholderHost(string host)
    {
        var normalized = host.Trim().ToLowerInvariant();
        if (PlaceholderHostNames.Contains(normalized))
        {
            return true;
        }

        return PlaceholderHostFragments.Any(fragment => normalized.Contains(fragment, StringComparison.Ordinal));
    }

    private static bool IsLocalHost(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("::1", StringComparison.OrdinalIgnoreCase);

    private static string DescribeSource(
        string? valueSetBeforeFileLoad,
        IReadOnlyList<string> environmentFiles)
    {
        if (valueSetBeforeFileLoad is not null)
        {
            return $"the process environment (it takes precedence over {Path.GetFileName(environmentFiles.FirstOrDefault() ?? ".env.local")})";
        }

        if (environmentFiles.Count > 0)
        {
            return $"the {Path.GetFileName(environmentFiles[0])} file";
        }

        return "the process environment or an environment file (none found)";
    }
}
