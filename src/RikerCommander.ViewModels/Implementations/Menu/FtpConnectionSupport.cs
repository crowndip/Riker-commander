using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet;

namespace RikerCommander.ViewModels.Implementations.Menu;

/// <summary>
/// Credential-free persistent FTP profile. The optional user name is not secret;
/// the password is requested for each application session.
/// </summary>
public sealed class FtpConnectionProfile
{
    public string Name { get; }
    public Uri Uri { get; }
    public string UserName { get; }
    public string HostKeyFingerprint { get; }

    private FtpConnectionProfile(string name, Uri uri, string userName, string hostKeyFingerprint)
    {
        Name = name;
        Uri = uri;
        UserName = userName;
        HostKeyFingerprint = hostKeyFingerprint;
    }

    public string Serialize() => string.IsNullOrWhiteSpace(HostKeyFingerprint)
        ? $"{Name}|{Uri.AbsoluteUri}|{UserName}"
        : $"{Name}|{Uri.AbsoluteUri}|{UserName}|{HostKeyFingerprint}";

    public static bool TryCreate(string name, string uri, string userName, out FtpConnectionProfile profile) =>
        TryCreate(name, uri, userName, string.Empty, out profile);

    public static bool TryCreate(string name, string uri, string userName, string hostKeyFingerprint,
        out FtpConnectionProfile profile)
    {
        name = name?.Trim() ?? string.Empty;
        userName = userName?.Trim() ?? string.Empty;
        hostKeyFingerprint = NormalizeHostKeyFingerprint(hostKeyFingerprint);
        if (string.IsNullOrWhiteSpace(name) || name.Contains('|') || name.Contains('\r') || name.Contains('\n') ||
            userName.Contains('|') || userName.Contains('\r') || userName.Contains('\n') ||
            !TryValidateUri(uri?.Trim(), out var parsedUri) ||
            (!string.IsNullOrEmpty(hostKeyFingerprint) && !IsValidHostKeyFingerprint(hostKeyFingerprint)))
        {
            profile = null;
            return false;
        }

        profile = new FtpConnectionProfile(name, parsedUri, userName, hostKeyFingerprint);
        return true;
    }

    public static bool TryParse(string value, out FtpConnectionProfile profile)
    {
        profile = null;
        if (string.IsNullOrWhiteSpace(value) || value.TrimStart().StartsWith('#'))
        {
            return false;
        }

        var parts = value.Split('|', 4, StringSplitOptions.TrimEntries);
        if (parts.Length is < 2 or > 4 || string.IsNullOrWhiteSpace(parts[0]) ||
            parts[0].Contains('\r') || parts[0].Contains('\n') ||
            !TryValidateUri(parts[1], out var uri))
        {
            return false;
        }

        var userName = parts.Length == 3 ? parts[2] : string.Empty;
        if (parts.Length == 4)
        {
            userName = parts[2];
        }
        if (userName.Contains('|') || userName.Contains('\r') || userName.Contains('\n'))
        {
            return false;
        }

        var fingerprint = parts.Length == 4 ? NormalizeHostKeyFingerprint(parts[3]) : string.Empty;
        if (!string.IsNullOrEmpty(fingerprint) && !IsValidHostKeyFingerprint(fingerprint))
        {
            return false;
        }

        profile = new FtpConnectionProfile(parts[0], uri, userName, fingerprint);
        return true;
    }

    public static bool TryValidateUri(string value, out Uri uri) =>
        Uri.TryCreate(value, UriKind.Absolute, out uri) &&
        uri.Scheme is "ftp" or "ftps" or "sftp" &&
        !string.IsNullOrWhiteSpace(uri.Host) && string.IsNullOrEmpty(uri.UserInfo);

    public static string NormalizeHostKeyFingerprint(string value)
    {
        value = value?.Trim() ?? string.Empty;
        if (value.Length == 0)
        {
            return string.Empty;
        }
        var encoded = value.StartsWith("SHA256:", StringComparison.OrdinalIgnoreCase) ? value[7..] : value;
        return "SHA256:" + encoded.TrimEnd('=');
    }

    public static bool IsValidHostKeyFingerprint(string value)
    {
        value = NormalizeHostKeyFingerprint(value);
        if (!value.StartsWith("SHA256:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var encoded = value[7..];
        if (encoded.Length != 43 || encoded.Any(character =>
                !char.IsLetterOrDigit(character) && character is not '+' and not '/'))
        {
            return false;
        }

        try
        {
            return Convert.FromBase64String(encoded.PadRight(44, '=')).Length == 32;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed record FtpRemoteEntry(string Name, bool IsDirectory, long? Size, DateTimeOffset? Modified)
{
    public string Kind => IsDirectory ? "Directory" : "File";
    public string DisplaySize => IsDirectory || Size is null ? string.Empty : Size.Value.ToString("N0", CultureInfo.CurrentCulture);
    public string DisplayModified => Modified?.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) ?? string.Empty;
}

/// <summary>
/// Parses the two directory formats most commonly returned by FTP servers.
/// Unknown and malformed rows are ignored instead of being exposed as unsafe paths.
/// </summary>
public static class FtpDirectoryListingParser
{
    private static readonly Regex UnixPattern = new(
        @"^(?<type>[d-])[rwxstST-]{9}\s+\d+\s+\S+\s+\S+\s+(?<size>\d+)\s+(?<month>[A-Za-z]{3})\s+(?<day>\d{1,2})\s+(?<timeyear>\d{2}:\d{2}|\d{4})\s+(?<name>.+)$",
        RegexOptions.CultureInvariant);
    private static readonly Regex WindowsPattern = new(
        @"^(?<date>\d{2}-\d{2}-\d{2,4})\s+(?<time>\d{1,2}:\d{2}[AP]M)\s+(?<size><DIR>|\d+)\s+(?<name>.+)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static IReadOnlyList<FtpRemoteEntry> Parse(string listing)
    {
        var entries = new List<FtpRemoteEntry>();
        foreach (var rawLine in (listing ?? string.Empty).Split(new[] {"\r\n", "\n", "\r"}, StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.TrimEnd();
            if (TryParseUnix(line, out var entry) || TryParseWindows(line, out entry))
            {
                if (entry.Name is not ("." or "..") && !entry.Name.Contains('/') && !entry.Name.Contains('\\'))
                {
                    entries.Add(entry);
                }
            }
        }

        return entries
            .GroupBy(entry => entry.Name, StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderByDescending(entry => entry.IsDirectory)
            .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static bool TryParseUnix(string line, out FtpRemoteEntry entry)
    {
        var match = UnixPattern.Match(line);
        if (!match.Success)
        {
            entry = null;
            return false;
        }

        var isDirectory = match.Groups["type"].Value == "d";
        _ = long.TryParse(match.Groups["size"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var size);
        var modified = ParseUnixDate(match.Groups["month"].Value, match.Groups["day"].Value,
            match.Groups["timeyear"].Value);
        entry = new FtpRemoteEntry(match.Groups["name"].Value, isDirectory, isDirectory ? null : size, modified);
        return true;
    }

    private static bool TryParseWindows(string line, out FtpRemoteEntry entry)
    {
        var match = WindowsPattern.Match(line);
        if (!match.Success)
        {
            entry = null;
            return false;
        }

        var isDirectory = string.Equals(match.Groups["size"].Value, "<DIR>", StringComparison.OrdinalIgnoreCase);
        long? size = null;
        if (!isDirectory && long.TryParse(match.Groups["size"].Value, NumberStyles.None,
                CultureInfo.InvariantCulture, out var parsedSize))
        {
            size = parsedSize;
        }
        DateTimeOffset? modified = null;
        var timestamp = $"{match.Groups["date"].Value} {match.Groups["time"].Value}";
        if (DateTime.TryParse(timestamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var parsedDate))
        {
            modified = new DateTimeOffset(parsedDate);
        }
        entry = new FtpRemoteEntry(match.Groups["name"].Value, isDirectory, size, modified);
        return true;
    }

    private static DateTimeOffset? ParseUnixDate(string month, string day, string timeOrYear)
    {
        var now = DateTime.Now;
        var hasTime = timeOrYear.Contains(':');
        var value = hasTime
            ? $"{month} {day} {now.Year} {timeOrYear}"
            : $"{month} {day} {timeOrYear} 00:00";
        if (!DateTime.TryParseExact(value, "MMM d yyyy HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal, out var parsed))
        {
            return null;
        }
        if (hasTime && parsed > now.AddDays(1))
        {
            parsed = parsed.AddYears(-1);
        }
        return new DateTimeOffset(parsed);
    }
}

/// <summary>
/// Managed FTP/explicit-FTPS/SFTP transport used by the connection dialog and list downloader.
/// It never persists credentials and never accepts credentials embedded in a URI.
/// </summary>
public static class FtpRemoteClient
{
    public static async Task TestConnectionAsync(Uri uri, NetworkCredential credential,
        string hostKeyFingerprint = null, CancellationToken cancellationToken = default)
    {
        _ = await ListDirectoryAsync(uri, credential, hostKeyFingerprint, cancellationToken);
    }

    public static async Task<IReadOnlyList<FtpRemoteEntry>> ListDirectoryAsync(
        Uri uri, NetworkCredential credential, string hostKeyFingerprint = null,
        CancellationToken cancellationToken = default)
    {
        ValidateManagedUri(uri);
        if (uri.Scheme == PortConnectionProtocol.Scheme)
        {
            return await PortRemoteClient.ListDirectoryAsync(
                uri, credential?.Password, cancellationToken);
        }
        if (uri.Scheme == "sftp")
        {
            return await ListSftpDirectoryAsync(uri, credential, hostKeyFingerprint, cancellationToken);
        }

        var request = CreateRequest(uri, WebRequestMethods.Ftp.ListDirectoryDetails, credential);
        using var registration = cancellationToken.Register(request.Abort);
        using var response = (FtpWebResponse) await request.GetResponseAsync();
        await using var stream = response.GetResponseStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 4096, false);
        var listing = await reader.ReadToEndAsync(cancellationToken);
        return FtpDirectoryListingParser.Parse(listing);
    }

    public static async Task DownloadFileAsync(Uri uri, string destination, NetworkCredential credential,
        string hostKeyFingerprint = null, CancellationToken cancellationToken = default)
    {
        ValidateManagedUri(uri);
        if (uri.Scheme == PortConnectionProtocol.Scheme)
        {
            await PortRemoteClient.DownloadFileAsync(
                uri, destination, credential?.Password, cancellationToken);
            return;
        }
        if (uri.Scheme == "sftp")
        {
            await DownloadSftpFileAsync(uri, destination, credential, hostKeyFingerprint, cancellationToken);
            return;
        }

        var request = CreateRequest(uri, WebRequestMethods.Ftp.DownloadFile, credential);
        using var registration = cancellationToken.Register(request.Abort);
        using var response = (FtpWebResponse) await request.GetResponseAsync();
        await using var input = response.GetResponseStream();
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, 81920, true);
        await input.CopyToAsync(output, cancellationToken);
    }

    public static async Task UploadFileAsync(Uri destinationUri, string source, NetworkCredential credential,
        string hostKeyFingerprint = null, CancellationToken cancellationToken = default)
    {
        ValidateManagedUri(destinationUri);
        if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
        {
            throw new FileNotFoundException("The local upload source is unavailable.", source);
        }
        if (destinationUri.Scheme == PortConnectionProtocol.Scheme)
        {
            await PortRemoteClient.UploadFileAsync(destinationUri, source, credential?.Password, cancellationToken);
            return;
        }
        if (destinationUri.Scheme == "sftp")
        {
            await UploadSftpFileAsync(destinationUri, source, credential, hostKeyFingerprint, cancellationToken);
            return;
        }

        var request = CreateRequest(destinationUri, WebRequestMethods.Ftp.UploadFile, credential);
        using var registration = cancellationToken.Register(request.Abort);
        await using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read,
                         81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
        await using (var output = await request.GetRequestStreamAsync())
        {
            await input.CopyToAsync(output, cancellationToken);
        }
        using var response = (FtpWebResponse) await request.GetResponseAsync();
    }

    public static async Task CreateDirectoryAsync(Uri uri, NetworkCredential credential,
        string hostKeyFingerprint = null, CancellationToken cancellationToken = default)
    {
        ValidateManagedUri(uri);
        if (uri.Scheme == PortConnectionProtocol.Scheme)
        {
            await PortRemoteClient.CreateDirectoryAsync(uri, credential?.Password, cancellationToken);
            return;
        }
        if (uri.Scheme == "sftp")
        {
            await RunSftpMutationAsync(uri, credential, hostKeyFingerprint,
                client => client.CreateDirectory(GetSftpPath(uri)), cancellationToken);
            return;
        }
        await ExecuteFtpCommandAsync(uri, WebRequestMethods.Ftp.MakeDirectory, credential, null, cancellationToken);
    }

    public static async Task DeleteAsync(Uri uri, bool isDirectory, NetworkCredential credential,
        string hostKeyFingerprint = null, CancellationToken cancellationToken = default)
    {
        ValidateManagedUri(uri);
        if (uri.Scheme == PortConnectionProtocol.Scheme)
        {
            await PortRemoteClient.DeleteAsync(uri, credential?.Password, cancellationToken);
            return;
        }
        if (uri.Scheme == "sftp")
        {
            await RunSftpMutationAsync(uri, credential, hostKeyFingerprint, client =>
            {
                var path = GetSftpPath(uri);
                if (isDirectory)
                {
                    client.DeleteDirectory(path);
                }
                else
                {
                    client.DeleteFile(path);
                }
            }, cancellationToken);
            return;
        }
        await ExecuteFtpCommandAsync(uri,
            isDirectory ? WebRequestMethods.Ftp.RemoveDirectory : WebRequestMethods.Ftp.DeleteFile,
            credential, null, cancellationToken);
    }

    public static async Task RenameAsync(Uri sourceUri, Uri targetUri, NetworkCredential credential,
        string hostKeyFingerprint = null, CancellationToken cancellationToken = default)
    {
        ValidateManagedUri(sourceUri);
        ValidateManagedUri(targetUri);
        if (!FtpDownloadSecurity.IsSameAuthority(sourceUri, targetUri))
        {
            throw new InvalidDataException("Remote rename paths must belong to the same connected server.");
        }
        if (sourceUri.Scheme == PortConnectionProtocol.Scheme)
        {
            await PortRemoteClient.RenameAsync(sourceUri, targetUri, credential?.Password, cancellationToken);
            return;
        }
        if (sourceUri.Scheme == "sftp")
        {
            await RunSftpMutationAsync(sourceUri, credential, hostKeyFingerprint,
                client => client.RenameFile(GetSftpPath(sourceUri), GetSftpPath(targetUri)), cancellationToken);
            return;
        }

        var targetPath = Uri.UnescapeDataString(targetUri.AbsolutePath);
        await ExecuteFtpCommandAsync(sourceUri, WebRequestMethods.Ftp.Rename, credential, targetPath,
            cancellationToken);
    }

    public static Uri GetChildUri(Uri directory, string name, bool isDirectory)
    {
        ValidateManagedUri(directory);
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || name.Contains('/') || name.Contains('\\'))
        {
            throw new InvalidDataException("The remote entry name is unsafe.");
        }
        var baseUri = EnsureDirectoryUri(directory);
        return new Uri(baseUri, Uri.EscapeDataString(name) + (isDirectory ? "/" : string.Empty));
    }

    public static Uri GetParentUri(Uri directory, Uri sessionRoot)
    {
        ValidateManagedUri(directory);
        ValidateManagedUri(sessionRoot);
        if (!FtpDownloadSecurity.IsSameAuthority(directory, sessionRoot))
        {
            throw new InvalidDataException("The current directory is outside the connected server.");
        }
        var root = EnsureDirectoryUri(sessionRoot);
        var current = EnsureDirectoryUri(directory);
        if (current.AbsolutePath.Length <= root.AbsolutePath.Length)
        {
            return root;
        }
        var path = current.AbsolutePath.TrimEnd('/');
        path = path[..(path.LastIndexOf('/') + 1)];
        var parent = new UriBuilder(current) {Path = path}.Uri;
        return parent.AbsolutePath.Length < root.AbsolutePath.Length ? root : parent;
    }

    public static string GetUniqueDestinationPath(string directory, string fileName)
    {
        var safeName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeName) || safeName is "." or "..")
        {
            throw new InvalidDataException("The remote file name is unsafe.");
        }
        var candidate = Path.Combine(directory, safeName);
        if (!File.Exists(candidate) && !Directory.Exists(candidate))
        {
            return candidate;
        }
        var stem = Path.GetFileNameWithoutExtension(safeName);
        var extension = Path.GetExtension(safeName);
        for (var index = 1; index < 10_000; index++)
        {
            candidate = Path.Combine(directory, $"{stem} ({index}){extension}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }
        throw new IOException($"Unable to allocate a destination name for '{safeName}'.");
    }

    private static Uri EnsureDirectoryUri(Uri uri) => uri.AbsoluteUri.EndsWith('/')
        ? uri
        : new Uri(uri.AbsoluteUri + "/");

    private static void ValidateManagedUri(Uri uri)
    {
        var supportedScheme = uri is not null &&
                              (uri.Scheme == "ftp" || uri.Scheme == "ftps" || uri.Scheme == "sftp" ||
                               uri.Scheme == PortConnectionProtocol.Scheme);
        if (!supportedScheme || string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new InvalidDataException("A credential-free FTP, explicit-FTPS, SFTP, or PORT URI is required.");
        }
        if (uri.Scheme == PortConnectionProtocol.Scheme)
        {
            PortConnectionProtocol.ValidateUri(uri);
        }
    }

    private static async Task<IReadOnlyList<FtpRemoteEntry>> ListSftpDirectoryAsync(
        Uri uri, NetworkCredential credential, string hostKeyFingerprint, CancellationToken cancellationToken)
    {
        ValidateSftpAuthentication(credential, hostKeyFingerprint);
        return await Task.Run(() =>
        {
            using var client = CreateSftpClient(uri, credential, hostKeyFingerprint);
            using var registration = cancellationToken.Register(client.Dispose);
            client.Connect();
            cancellationToken.ThrowIfCancellationRequested();
            return (IReadOnlyList<FtpRemoteEntry>) client.ListDirectory(GetSftpPath(uri))
                .Where(entry => entry.Name is not ("." or ".."))
                .Where(entry => !entry.Name.Contains('/') && !entry.Name.Contains('\\'))
                .Where(entry => !entry.IsSymbolicLink && (entry.IsDirectory || entry.IsRegularFile))
                .Select(entry => new FtpRemoteEntry(entry.Name, entry.IsDirectory,
                    entry.IsDirectory ? null : entry.Length,
                    new DateTimeOffset(entry.LastWriteTimeUtc, TimeSpan.Zero)))
                .OrderByDescending(entry => entry.IsDirectory)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }, cancellationToken);
    }

    private static async Task DownloadSftpFileAsync(Uri uri, string destination, NetworkCredential credential,
        string hostKeyFingerprint, CancellationToken cancellationToken)
    {
        ValidateSftpAuthentication(credential, hostKeyFingerprint);
        await Task.Run(() =>
        {
            using var client = CreateSftpClient(uri, credential, hostKeyFingerprint);
            using var registration = cancellationToken.Register(client.Dispose);
            client.Connect();
            cancellationToken.ThrowIfCancellationRequested();
            using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            client.DownloadFile(GetSftpPath(uri), output);
            cancellationToken.ThrowIfCancellationRequested();
        }, cancellationToken);
    }

    private static async Task UploadSftpFileAsync(Uri uri, string source, NetworkCredential credential,
        string hostKeyFingerprint, CancellationToken cancellationToken)
    {
        ValidateSftpAuthentication(credential, hostKeyFingerprint);
        await Task.Run(() =>
        {
            using var client = CreateSftpClient(uri, credential, hostKeyFingerprint);
            using var registration = cancellationToken.Register(client.Dispose);
            client.Connect();
            cancellationToken.ThrowIfCancellationRequested();
            var path = GetSftpPath(uri);
            if (client.Exists(path))
            {
                throw new IOException($"A remote item already exists at '{path}'.");
            }
            using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
            client.UploadFile(input, path, false);
            cancellationToken.ThrowIfCancellationRequested();
        }, cancellationToken);
    }

    private static async Task RunSftpMutationAsync(Uri uri, NetworkCredential credential,
        string hostKeyFingerprint, Action<SftpClient> mutation, CancellationToken cancellationToken)
    {
        ValidateSftpAuthentication(credential, hostKeyFingerprint);
        await Task.Run(() =>
        {
            using var client = CreateSftpClient(uri, credential, hostKeyFingerprint);
            using var registration = cancellationToken.Register(client.Dispose);
            client.Connect();
            cancellationToken.ThrowIfCancellationRequested();
            mutation(client);
            cancellationToken.ThrowIfCancellationRequested();
        }, cancellationToken);
    }

    private static SftpClient CreateSftpClient(Uri uri, NetworkCredential credential, string hostKeyFingerprint)
    {
        var port = uri.IsDefaultPort || uri.Port <= 0 ? 22 : uri.Port;
        var expected = FtpConnectionProfile.NormalizeHostKeyFingerprint(hostKeyFingerprint);
        var client = new SftpClient(uri.IdnHost, port, credential.UserName, credential.Password)
        {
            OperationTimeout = TimeSpan.FromMinutes(2)
        };
        client.HostKeyReceived += (_, eventArgs) =>
        {
            var actual = FtpConnectionProfile.NormalizeHostKeyFingerprint(eventArgs.FingerPrintSHA256);
            eventArgs.CanTrust = string.Equals(actual, expected, StringComparison.Ordinal);
        };
        return client;
    }

    private static void ValidateSftpAuthentication(NetworkCredential credential, string hostKeyFingerprint)
    {
        if (credential is null || string.IsNullOrWhiteSpace(credential.UserName))
        {
            throw new InvalidDataException("An SFTP user name and session credential are required.");
        }
        if (!FtpConnectionProfile.IsValidHostKeyFingerprint(hostKeyFingerprint))
        {
            throw new InvalidDataException(
                "A pinned SFTP host key in SHA256:base64 format is required. Add it to the connection profile.");
        }
    }

    public static string GetSftpPath(Uri uri)
    {
        ValidateManagedUri(uri);
        if (uri.Scheme != "sftp")
        {
            throw new InvalidDataException("An SFTP URI is required.");
        }

        var segments = uri.GetComponents(UriComponents.Path, UriFormat.UriEscaped)
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(Uri.UnescapeDataString)
            .ToArray();
        if (segments.Any(segment => string.IsNullOrWhiteSpace(segment) || segment is "." or ".." ||
                                    segment.Contains('/') || segment.Contains('\\') || segment.Contains('\0')))
        {
            throw new InvalidDataException("The SFTP path contains an unsafe segment.");
        }
        return "/" + string.Join('/', segments);
    }

    private static FtpWebRequest CreateRequest(Uri uri, string method, NetworkCredential credential)
    {
        var requestUri = uri.Scheme == "ftps"
            ? new UriBuilder(uri) {Scheme = "ftp", Port = uri.IsDefaultPort ? -1 : uri.Port}.Uri
            : uri;
#pragma warning disable SYSLIB0014
        var request = (FtpWebRequest) WebRequest.Create(requestUri);
#pragma warning restore SYSLIB0014
        request.Method = method;
        request.Credentials = credential;
        request.EnableSsl = uri.Scheme == "ftps";
        request.UsePassive = true;
        request.UseBinary = true;
        request.KeepAlive = false;
        request.Timeout = (int) TimeSpan.FromSeconds(30).TotalMilliseconds;
        request.ReadWriteTimeout = (int) TimeSpan.FromMinutes(2).TotalMilliseconds;
        return request;
    }

    private static async Task ExecuteFtpCommandAsync(Uri uri, string method, NetworkCredential credential,
        string renameTo, CancellationToken cancellationToken)
    {
        var request = CreateRequest(uri, method, credential);
        if (!string.IsNullOrWhiteSpace(renameTo))
        {
            request.RenameTo = renameTo;
        }
        using var registration = cancellationToken.Register(request.Abort);
        using var response = (FtpWebResponse) await request.GetResponseAsync();
    }
}

public static class FtpDownloadSecurity
{
    /// <summary>
    /// Prevents credentials for the active profile from being forwarded to an
    /// absolute download-list item hosted by another server.
    /// </summary>
    public static bool IsSameAuthority(Uri candidate, Uri active) =>
        candidate is not null && active is not null &&
        string.Equals(candidate.Scheme, active.Scheme, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(candidate.IdnHost, active.IdnHost, StringComparison.OrdinalIgnoreCase) &&
        candidate.Port == active.Port;
}