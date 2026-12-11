using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RikerCommander.ViewModels.Implementations.Menu;

/// <summary>
/// Managed replacement for Total Commander's historical parallel-port transport.
/// The user-facing server/client workflow is retained, while the byte transport uses
/// authenticated TCP so it works on current Windows, Linux and macOS systems.
/// </summary>
public static class PortConnectionProtocol
{
    public const string Scheme = "riker-port";
    public const int DefaultPort = 54837;
    public const int MaximumMessageBytes = 256 * 1024;
    public const int MaximumDirectoryEntries = 50_000;
    public const string Version = "RIKER-PORT/1";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string GenerateAccessCode()
    {
        Span<byte> bytes = stackalloc byte[18];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static bool IsValidAccessCode(string value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length is >= 12 and <= 128 &&
        value.All(character => char.IsLetterOrDigit(character) || character is '-' or '_');

    public static Uri CreateUri(string host, int port)
    {
        host = host?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(host) || port is < 1 or > 65535)
        {
            throw new InvalidDataException("Enter a computer name or IP address and a valid TCP port.");
        }

        var builder = new UriBuilder(Scheme, host, port) {Path = "/"};
        return builder.Uri;
    }

    public static void ValidateUri(Uri uri)
    {
        if (uri is null || !string.Equals(uri.Scheme, Scheme, StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo) ||
            uri.Port is < 1 or > 65535)
        {
            throw new InvalidDataException($"A credential-free {Scheme}://host:port/ URI is required.");
        }
    }

    internal static async Task WriteMessageAsync<T>(Stream stream, T value, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(value, JsonOptions);
        if (payload.Length > MaximumMessageBytes)
        {
            throw new InvalidDataException("The PORT protocol message is too large.");
        }

        var header = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(header, payload.Length);
        await stream.WriteAsync(header, cancellationToken);
        await stream.WriteAsync(payload, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    internal static async Task<T> ReadMessageAsync<T>(Stream stream, CancellationToken cancellationToken)
    {
        var header = new byte[sizeof(int)];
        await ReadExactlyAsync(stream, header, cancellationToken);
        var length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length is <= 0 or > MaximumMessageBytes)
        {
            throw new InvalidDataException("The PORT protocol message length is invalid.");
        }

        var payload = new byte[length];
        await ReadExactlyAsync(stream, payload, cancellationToken);
        return JsonSerializer.Deserialize<T>(payload, JsonOptions)
               ?? throw new InvalidDataException("The PORT protocol message is empty.");
    }

    internal static async Task ReadExactlyAsync(Stream stream, Memory<byte> buffer,
        CancellationToken cancellationToken)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer[offset..], cancellationToken);
            if (read == 0)
            {
                throw new EndOfStreamException("The PORT peer closed the connection unexpectedly.");
            }
            offset += read;
        }
    }

    internal static async Task CopyExactlyAsync(Stream input, Stream output, long length,
        CancellationToken cancellationToken)
    {
        if (length < 0)
        {
            throw new InvalidDataException("The PORT payload length is invalid.");
        }

        var buffer = new byte[81920];
        var remaining = length;
        while (remaining > 0)
        {
            var requested = (int) Math.Min(buffer.Length, remaining);
            var read = await input.ReadAsync(buffer.AsMemory(0, requested), cancellationToken);
            if (read == 0)
            {
                throw new EndOfStreamException("The PORT peer closed the file stream unexpectedly.");
            }
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            remaining -= read;
        }
    }
}

internal sealed record PortConnectionRequest(
    string Protocol,
    string Command,
    string AccessCode,
    string Path,
    string TargetPath,
    long Length);

internal sealed record PortConnectionResponse(
    bool Success,
    string Error,
    IReadOnlyList<PortConnectionEntry> Entries,
    long Length)
{
    public static PortConnectionResponse Ok(IReadOnlyList<PortConnectionEntry> entries = null, long length = 0) =>
        new(true, string.Empty, entries ?? Array.Empty<PortConnectionEntry>(), length);

    public static PortConnectionResponse Fail(string error) =>
        new(false, error ?? "The PORT operation failed.", Array.Empty<PortConnectionEntry>(), 0);
}

public sealed record PortConnectionEntry(string Name, bool IsDirectory, long? Size, DateTimeOffset? Modified);

/// <summary>
/// Sandboxed PORT server. Every path is resolved under one explicitly shared root;
/// traversal, absolute paths and symbolic-link/reparse-point traversal are rejected.
/// </summary>
public sealed class PortConnectionServer : IAsyncDisposable
{
    private readonly string _rootDirectory;
    private readonly string _rootPrefix;
    private readonly string _accessCode;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cancellation = new();
    private Task _acceptLoop;

    public int Port => ((IPEndPoint) _listener.LocalEndpoint).Port;
    public string RootDirectory => _rootDirectory;

    public PortConnectionServer(string rootDirectory, int port, string accessCode)
    {
        if (port is < 0 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }
        if (!PortConnectionProtocol.IsValidAccessCode(accessCode))
        {
            throw new InvalidDataException("The PORT access code must contain 12-128 letters, digits, '-' or '_'.");
        }

        _rootDirectory = Path.GetFullPath(rootDirectory ?? string.Empty);
        if (!Directory.Exists(_rootDirectory))
        {
            throw new DirectoryNotFoundException($"The shared directory does not exist: {_rootDirectory}");
        }
        EnsureNotReparsePoint(_rootDirectory);
        _rootPrefix = _rootDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                      Path.DirectorySeparatorChar;
        _accessCode = accessCode;
        _listener = new TcpListener(IPAddress.Any, port);
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_acceptLoop is not null)
        {
            throw new InvalidOperationException("The PORT server is already running.");
        }
        _listener.Start();
        _acceptLoop = AcceptLoopAsync(_cancellation.Token);
        return Task.CompletedTask;
    }

    public string ResolvePath(string escapedPath, bool requireExisting = true)
    {
        var segments = (escapedPath ?? string.Empty)
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(Uri.UnescapeDataString)
            .ToArray();
        if (segments.Any(segment => string.IsNullOrWhiteSpace(segment) || segment is "." or ".." ||
                                    segment.Contains('/') || segment.Contains('\\') || segment.Contains('\0') ||
                                    Path.IsPathRooted(segment)))
        {
            throw new InvalidDataException("The remote path contains an unsafe segment.");
        }

        var candidate = segments.Aggregate(_rootDirectory, (current, segment) => Path.Combine(current, segment));
        var fullPath = Path.GetFullPath(candidate);
        if (!string.Equals(fullPath, _rootDirectory, PathComparison) &&
            !fullPath.StartsWith(_rootPrefix, PathComparison))
        {
            throw new InvalidDataException("The remote path escapes the shared directory.");
        }

        EnsureNoReparsePoints(fullPath, requireExisting);
        if (requireExisting && !File.Exists(fullPath) && !Directory.Exists(fullPath))
        {
            throw new FileNotFoundException("The requested remote path does not exist.", escapedPath);
        }
        return fullPath;
    }

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(cancellationToken);
                _ = HandleClientSafeAsync(client, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (SocketException) when (cancellationToken.IsCancellationRequested)
        {
            // TcpListener.Stop may surface as a socket error on some platforms.
        }
    }

    private async Task HandleClientSafeAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            client.NoDelay = true;
            await using var stream = client.GetStream();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            var operationToken = timeout.Token;
            try
            {
                var request = await PortConnectionProtocol.ReadMessageAsync<PortConnectionRequest>(stream, operationToken);
                if (!string.Equals(request.Protocol, PortConnectionProtocol.Version, StringComparison.Ordinal))
                {
                    await PortConnectionProtocol.WriteMessageAsync(stream,
                        PortConnectionResponse.Fail("The peer uses an incompatible PORT protocol version."), operationToken);
                    return;
                }
                if (!AccessCodesEqual(request.AccessCode, _accessCode))
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(200), operationToken);
                    await PortConnectionProtocol.WriteMessageAsync(stream,
                        PortConnectionResponse.Fail("Authentication failed."), operationToken);
                    return;
                }

                switch (request.Command?.ToLowerInvariant())
                {
                    case "list":
                        await ListAsync(stream, request.Path, operationToken);
                        break;
                    case "download":
                        await DownloadAsync(stream, request.Path, operationToken);
                        break;
                    case "upload":
                        await UploadAsync(stream, request.Path, request.Length, operationToken);
                        break;
                    case "mkdir":
                        CreateDirectory(request.Path);
                        await PortConnectionProtocol.WriteMessageAsync(stream, PortConnectionResponse.Ok(), operationToken);
                        break;
                    case "rename":
                        Rename(request.Path, request.TargetPath);
                        await PortConnectionProtocol.WriteMessageAsync(stream, PortConnectionResponse.Ok(), operationToken);
                        break;
                    case "delete":
                        Delete(request.Path);
                        await PortConnectionProtocol.WriteMessageAsync(stream, PortConnectionResponse.Ok(), operationToken);
                        break;
                    default:
                        await PortConnectionProtocol.WriteMessageAsync(stream,
                            PortConnectionResponse.Fail("The requested PORT operation is not supported."), operationToken);
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                // Server shutdown or the bounded per-connection timeout.
            }
            catch (Exception exception)
            {
                try
                {
                    await PortConnectionProtocol.WriteMessageAsync(stream,
                        PortConnectionResponse.Fail(exception.Message), CancellationToken.None);
                }
                catch
                {
                    // The peer may already have disconnected; never terminate the accept loop.
                }
            }
        }
    }

    private async Task ListAsync(Stream stream, string escapedPath, CancellationToken cancellationToken)
    {
        var path = ResolvePath(escapedPath);
        if (!Directory.Exists(path))
        {
            throw new InvalidDataException("The requested remote path is not a directory.");
        }

        var entries = new List<PortConnectionEntry>();
        foreach (var entryPath in Directory.EnumerateFileSystemEntries(path))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entries.Count >= PortConnectionProtocol.MaximumDirectoryEntries)
            {
                throw new InvalidDataException($"The directory contains more than {PortConnectionProtocol.MaximumDirectoryEntries:N0} entries.");
            }

            var attributes = File.GetAttributes(entryPath);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                continue;
            }
            var isDirectory = (attributes & FileAttributes.Directory) != 0;
            var info = isDirectory ? (FileSystemInfo) new DirectoryInfo(entryPath) : new FileInfo(entryPath);
            entries.Add(new PortConnectionEntry(
                info.Name,
                isDirectory,
                isDirectory ? null : ((FileInfo) info).Length,
                new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero)));
        }

        var ordered = entries.OrderByDescending(entry => entry.IsDirectory)
            .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        await PortConnectionProtocol.WriteMessageAsync(stream, PortConnectionResponse.Ok(ordered), cancellationToken);
    }

    private async Task DownloadAsync(Stream stream, string escapedPath, CancellationToken cancellationToken)
    {
        var path = ResolvePath(escapedPath);
        if (!File.Exists(path))
        {
            throw new InvalidDataException("The requested remote path is not a file.");
        }

        await using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await PortConnectionProtocol.WriteMessageAsync(stream, PortConnectionResponse.Ok(length: input.Length), cancellationToken);
        await input.CopyToAsync(stream, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private async Task UploadAsync(Stream stream, string escapedPath, long length, CancellationToken cancellationToken)
    {
        if (length < 0)
        {
            throw new InvalidDataException("The upload length is invalid.");
        }
        var path = ResolvePath(escapedPath, false);
        if (File.Exists(path) || Directory.Exists(path))
        {
            throw new IOException("A remote item with this name already exists.");
        }
        var parent = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent))
        {
            throw new DirectoryNotFoundException("The remote destination directory does not exist.");
        }
        EnsureNoReparsePoints(parent, true);

        var temporary = path + $".riker-port-{Guid.NewGuid():N}.tmp";
        await PortConnectionProtocol.WriteMessageAsync(stream, PortConnectionResponse.Ok(), cancellationToken);
        try
        {
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                             81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await PortConnectionProtocol.CopyExactlyAsync(stream, output, length, cancellationToken);
                await output.FlushAsync(cancellationToken);
            }
            File.Move(temporary, path);
            await PortConnectionProtocol.WriteMessageAsync(stream, PortConnectionResponse.Ok(), cancellationToken);
        }
        finally
        {
            try
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            catch
            {
                // Best-effort cleanup of an uncommitted upload.
            }
        }
    }

    private void CreateDirectory(string escapedPath)
    {
        var path = ResolvePath(escapedPath, false);
        var parent = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent))
        {
            throw new DirectoryNotFoundException("The remote parent directory does not exist.");
        }
        EnsureNoReparsePoints(parent, true);
        Directory.CreateDirectory(path);
    }

    private void Rename(string sourcePath, string targetPath)
    {
        var source = ResolvePath(sourcePath);
        var target = ResolvePath(targetPath, false);
        if (File.Exists(target) || Directory.Exists(target))
        {
            throw new IOException("A remote item with the destination name already exists.");
        }
        var targetParent = Path.GetDirectoryName(target);
        if (string.IsNullOrWhiteSpace(targetParent) || !Directory.Exists(targetParent))
        {
            throw new DirectoryNotFoundException("The remote destination directory does not exist.");
        }
        EnsureNoReparsePoints(targetParent, true);
        if (File.Exists(source))
        {
            File.Move(source, target);
        }
        else
        {
            Directory.Move(source, target);
        }
    }

    private void Delete(string escapedPath)
    {
        var path = ResolvePath(escapedPath);
        if (string.Equals(path, _rootDirectory, PathComparison))
        {
            throw new InvalidDataException("The shared root cannot be deleted.");
        }
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        else
        {
            Directory.Delete(path, false);
        }
    }

    private void EnsureNoReparsePoints(string fullPath, bool requireExisting)
    {
        var relative = Path.GetRelativePath(_rootDirectory, fullPath);
        if (relative == ".")
        {
            EnsureNotReparsePoint(_rootDirectory);
            return;
        }

        var current = _rootDirectory;
        foreach (var segment in relative.Split(new[] {Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar},
                     StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            if (!File.Exists(current) && !Directory.Exists(current))
            {
                if (requireExisting)
                {
                    throw new FileNotFoundException("The requested remote path does not exist.", fullPath);
                }
                break;
            }
            EnsureNotReparsePoint(current);
        }
    }

    private static void EnsureNotReparsePoint(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidDataException("Symbolic links and reparse points are not exposed by PORT connections.");
        }
    }

    private static bool AccessCodesEqual(string first, string second)
    {
        var firstBytes = Encoding.UTF8.GetBytes(first ?? string.Empty);
        var secondBytes = Encoding.UTF8.GetBytes(second ?? string.Empty);
        return firstBytes.Length == secondBytes.Length &&
               CryptographicOperations.FixedTimeEquals(firstBytes, secondBytes);
    }

    public async ValueTask DisposeAsync()
    {
        _cancellation.Cancel();
        _listener.Stop();
        if (_acceptLoop is not null)
        {
            try
            {
                await _acceptLoop;
            }
            catch (OperationCanceledException)
            {
                // Normal shutdown.
            }
        }
        _cancellation.Dispose();
    }
}

/// <summary>
/// Process-wide host for the one active server exposed by Net - PORT Connection.
/// Opening the dialog again can inspect or stop it; access codes are never persisted.
/// </summary>
public static class PortConnectionHost
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static PortConnectionServer _server;
    private static string _accessCode = string.Empty;

    public static bool IsRunning => _server is not null;
    public static int Port => _server?.Port ?? 0;
    public static string RootDirectory => _server?.RootDirectory ?? string.Empty;
    public static string AccessCode => _accessCode;

    public static async Task<PortConnectionServer> StartAsync(string rootDirectory, int port, string accessCode,
        CancellationToken cancellationToken = default)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            if (_server is not null)
            {
                await _server.DisposeAsync();
                _server = null;
                _accessCode = string.Empty;
            }
            var server = new PortConnectionServer(rootDirectory, port, accessCode);
            try
            {
                await server.StartAsync(cancellationToken);
            }
            catch
            {
                await server.DisposeAsync();
                throw;
            }
            _server = server;
            _accessCode = accessCode;
            return server;
        }
        finally
        {
            Gate.Release();
        }
    }

    public static async Task StopAsync()
    {
        await Gate.WaitAsync();
        try
        {
            if (_server is not null)
            {
                await _server.DisposeAsync();
                _server = null;
                _accessCode = string.Empty;
            }
        }
        finally
        {
            Gate.Release();
        }
    }
}

/// <summary>
/// One-request-per-connection client. The access code is carried only in memory and
/// every operation has a bounded timeout. The API includes the full file-operation
/// primitives needed by a Total Commander-style remote provider.
/// </summary>
public static class PortRemoteClient
{
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromMinutes(2);

    public static async Task TestConnectionAsync(Uri uri, string accessCode,
        CancellationToken cancellationToken = default) =>
        _ = await ListDirectoryAsync(uri, accessCode, cancellationToken);

    public static async Task<IReadOnlyList<FtpRemoteEntry>> ListDirectoryAsync(Uri uri, string accessCode,
        CancellationToken cancellationToken = default)
    {
        var response = await SendRequestAsync(uri, accessCode, "list", 0, null, null, cancellationToken);
        return response.Entries.Select(entry => new FtpRemoteEntry(
                entry.Name, entry.IsDirectory, entry.Size, entry.Modified))
            .ToArray();
    }

    public static async Task DownloadFileAsync(Uri uri, string destination, string accessCode,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(uri, cancellationToken);
        await PortConnectionProtocol.WriteMessageAsync(connection.Stream,
            CreateRequest(uri, accessCode, "download"), connection.Cancellation.Token);
        var response = await ReadSuccessfulResponseAsync(connection.Stream, connection.Cancellation.Token);
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await PortConnectionProtocol.CopyExactlyAsync(connection.Stream, output, response.Length,
            connection.Cancellation.Token);
    }

    public static async Task UploadFileAsync(Uri destinationUri, string source, string accessCode,
        CancellationToken cancellationToken = default)
    {
        await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using var connection = await OpenAsync(destinationUri, cancellationToken);
        await PortConnectionProtocol.WriteMessageAsync(connection.Stream,
            CreateRequest(destinationUri, accessCode, "upload", input.Length), connection.Cancellation.Token);
        _ = await ReadSuccessfulResponseAsync(connection.Stream, connection.Cancellation.Token);
        await input.CopyToAsync(connection.Stream, connection.Cancellation.Token);
        await connection.Stream.FlushAsync(connection.Cancellation.Token);
        _ = await ReadSuccessfulResponseAsync(connection.Stream, connection.Cancellation.Token);
    }

    public static Task CreateDirectoryAsync(Uri uri, string accessCode, CancellationToken cancellationToken = default) =>
        SendCommandAsync(uri, accessCode, "mkdir", null, cancellationToken);

    public static Task DeleteAsync(Uri uri, string accessCode, CancellationToken cancellationToken = default) =>
        SendCommandAsync(uri, accessCode, "delete", null, cancellationToken);

    public static Task RenameAsync(Uri sourceUri, Uri targetUri, string accessCode,
        CancellationToken cancellationToken = default)
    {
        PortConnectionProtocol.ValidateUri(sourceUri);
        PortConnectionProtocol.ValidateUri(targetUri);
        if (!FtpDownloadSecurity.IsSameAuthority(sourceUri, targetUri))
        {
            throw new InvalidDataException("PORT rename paths must belong to the same peer.");
        }
        return SendCommandAsync(sourceUri, accessCode, "rename", GetEscapedPath(targetUri), cancellationToken);
    }

    private static async Task SendCommandAsync(Uri uri, string accessCode, string command, string targetPath,
        CancellationToken cancellationToken)
    {
        _ = await SendRequestAsync(uri, accessCode, command, 0, targetPath, null, cancellationToken);
    }

    private static async Task<PortConnectionResponse> SendRequestAsync(Uri uri, string accessCode,
        string command, long length, string targetPath, Stream payload, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(uri, cancellationToken);
        var request = CreateRequest(uri, accessCode, command, length, targetPath);
        await PortConnectionProtocol.WriteMessageAsync(connection.Stream, request, connection.Cancellation.Token);
        if (payload is not null)
        {
            await payload.CopyToAsync(connection.Stream, connection.Cancellation.Token);
            await connection.Stream.FlushAsync(connection.Cancellation.Token);
        }
        return await ReadSuccessfulResponseAsync(connection.Stream, connection.Cancellation.Token);
    }

    private static PortConnectionRequest CreateRequest(Uri uri, string accessCode, string command,
        long length = 0, string targetPath = null)
    {
        PortConnectionProtocol.ValidateUri(uri);
        if (!PortConnectionProtocol.IsValidAccessCode(accessCode))
        {
            throw new InvalidDataException("A valid in-memory PORT access code is required.");
        }
        return new PortConnectionRequest(PortConnectionProtocol.Version, command, accessCode,
            GetEscapedPath(uri), targetPath ?? string.Empty, length);
    }

    private static string GetEscapedPath(Uri uri) =>
        "/" + uri.GetComponents(UriComponents.Path, UriFormat.UriEscaped).TrimStart('/');

    private static async Task<PortConnectionResponse> ReadSuccessfulResponseAsync(Stream stream,
        CancellationToken cancellationToken)
    {
        var response = await PortConnectionProtocol.ReadMessageAsync<PortConnectionResponse>(stream, cancellationToken);
        if (!response.Success)
        {
            throw new IOException(response.Error);
        }
        return response;
    }

    private static async Task<PortClientConnection> OpenAsync(Uri uri, CancellationToken cancellationToken)
    {
        PortConnectionProtocol.ValidateUri(uri);
        var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(OperationTimeout);
        var client = new TcpClient {NoDelay = true};
        try
        {
            await client.ConnectAsync(uri.IdnHost, uri.Port, linked.Token);
            return new PortClientConnection(client, linked);
        }
        catch
        {
            client.Dispose();
            linked.Dispose();
            throw;
        }
    }

    private sealed class PortClientConnection : IAsyncDisposable
    {
        private readonly TcpClient _client;
        public NetworkStream Stream { get; }
        public CancellationTokenSource Cancellation { get; }

        public PortClientConnection(TcpClient client, CancellationTokenSource cancellation)
        {
            _client = client;
            Cancellation = cancellation;
            Stream = client.GetStream();
        }

        public ValueTask DisposeAsync()
        {
            Stream.Dispose();
            _client.Dispose();
            Cancellation.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
