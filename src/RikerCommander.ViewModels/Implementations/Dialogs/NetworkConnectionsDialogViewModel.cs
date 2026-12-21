using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Avalonia.Interfaces;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Services;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public enum NetworkConnectionPlatform
{
    Windows,
    Linux,
    MacOS
}

public sealed record NetworkConnectionInfo(
    string Status,
    string LocalName,
    string RemotePath,
    string Provider,
    string DisconnectTarget)
{
    public string DisplayLocalName => string.IsNullOrWhiteSpace(LocalName) ? "—" : LocalName;
}

public sealed record NetworkConnectionCommand(string FileName, IReadOnlyList<string> Arguments);

public sealed record NetworkConnectionCommandResult(bool Started, int ExitCode, string Output, string Error)
{
    public bool Succeeded => Started && ExitCode == 0;

    public string Message
    {
        get
        {
            if (!Started)
            {
                return Error;
            }

            var detail = string.IsNullOrWhiteSpace(Error) ? Output : Error;
            return string.IsNullOrWhiteSpace(detail)
                ? (Succeeded ? "The network operation completed." : $"The network operation failed with exit code {ExitCode}.")
                : detail.Trim();
        }
    }
}

/// <summary>
/// Cross-platform planning, discovery and execution for the integrated network-connection manager.
/// Arguments are always submitted through ProcessStartInfo.ArgumentList; no command shell is used.
/// Credentials are deliberately delegated to the operating system and are never stored by Riker Commander.
/// </summary>
public static class NetworkConnectionService
{
    private static readonly Regex WindowsDrivePattern = new("^[A-Za-z]:$", RegexOptions.CultureInvariant);
    private static readonly HashSet<string> NetworkFileSystems = new(StringComparer.OrdinalIgnoreCase)
    {
        "cifs", "smbfs", "smb3", "nfs", "nfs4", "sshfs", "fuse.sshfs", "davfs", "davfs2", "afpfs"
    };

    public static NetworkConnectionPlatform CurrentPlatform =>
        OperatingSystem.IsWindows() ? NetworkConnectionPlatform.Windows :
        OperatingSystem.IsMacOS() ? NetworkConnectionPlatform.MacOS :
        NetworkConnectionPlatform.Linux;

    public static async Task<IReadOnlyList<NetworkConnectionInfo>> DiscoverAsync(
        NetworkConnectionPlatform platform, CancellationToken cancellationToken = default)
    {
        if (platform == NetworkConnectionPlatform.Linux && File.Exists("/proc/self/mounts"))
        {
            var text = await File.ReadAllTextAsync("/proc/self/mounts", cancellationToken);
            var connections = ParseLinuxMounts(text).ToList();
            var gio = await RunAsync(
                new NetworkConnectionCommand("gio", new[] {"mount", "-l"}), cancellationToken);
            if (gio.Succeeded)
            {
                connections.AddRange(ParseGioMounts(gio.Output));
            }
            return connections
                .GroupBy(item => item.DisconnectTarget, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(item => item.LocalName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.RemotePath, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        var command = platform switch
        {
            NetworkConnectionPlatform.Windows => new NetworkConnectionCommand("net.exe", new[] {"use"}),
            _ => new NetworkConnectionCommand("mount", Array.Empty<string>())
        };
        var result = await RunAsync(command, cancellationToken);
        if (!result.Started)
        {
            throw new InvalidOperationException(result.Message);
        }

        return platform switch
        {
            NetworkConnectionPlatform.Windows => ParseWindowsNetUse(result.Output),
            NetworkConnectionPlatform.MacOS => ParseMacMounts(result.Output),
            _ => ParseLinuxMounts(result.Output)
        };
    }

    public static NetworkConnectionCommand CreateConnectCommand(
        NetworkConnectionPlatform platform, string localName, string remotePath, bool persistent)
    {
        if (string.IsNullOrWhiteSpace(remotePath))
        {
            throw new InvalidDataException("Enter a remote network path or URI.");
        }

        remotePath = remotePath.Trim();
        localName = localName?.Trim() ?? string.Empty;
        return platform switch
        {
            NetworkConnectionPlatform.Windows => CreateWindowsConnectCommand(localName, remotePath, persistent),
            NetworkConnectionPlatform.Linux => CreateLinuxConnectCommand(remotePath),
            NetworkConnectionPlatform.MacOS => CreateMacConnectCommand(remotePath),
            _ => throw new ArgumentOutOfRangeException(nameof(platform))
        };
    }

    public static NetworkConnectionCommand CreateDisconnectCommand(
        NetworkConnectionPlatform platform, NetworkConnectionInfo connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var target = string.IsNullOrWhiteSpace(connection.DisconnectTarget)
            ? connection.RemotePath
            : connection.DisconnectTarget;
        if (string.IsNullOrWhiteSpace(target))
        {
            throw new InvalidDataException("The selected connection has no disconnect target.");
        }

        return platform switch
        {
            NetworkConnectionPlatform.Windows => new NetworkConnectionCommand(
                "net.exe", new[] {"use", target, "/delete", "/y"}),
            NetworkConnectionPlatform.Linux => IsNetworkUri(target)
                ? new NetworkConnectionCommand("gio", new[] {"mount", "-u", target})
                : new NetworkConnectionCommand("umount", new[] {target}),
            NetworkConnectionPlatform.MacOS => new NetworkConnectionCommand(
                "diskutil", new[] {"unmount", target}),
            _ => throw new ArgumentOutOfRangeException(nameof(platform))
        };
    }

    public static Task<NetworkConnectionCommandResult> ExecuteAsync(
        NetworkConnectionCommand command, CancellationToken cancellationToken = default) =>
        RunAsync(command, cancellationToken);

    public static IReadOnlyList<NetworkConnectionInfo> ParseWindowsNetUse(string output)
    {
        var results = new List<NetworkConnectionInfo>();
        foreach (var rawLine in SplitLines(output))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("---", StringComparison.Ordinal) ||
                !line.Contains("\\\\", StringComparison.Ordinal))
            {
                continue;
            }

            var tokens = Regex.Split(line, "\\s+").Where(token => token.Length > 0).ToArray();
            var remoteIndex = Array.FindIndex(tokens, token => token.StartsWith("\\\\", StringComparison.Ordinal));
            if (remoteIndex < 0)
            {
                continue;
            }

            var local = tokens.Take(remoteIndex).FirstOrDefault(token => WindowsDrivePattern.IsMatch(token)) ?? string.Empty;
            var statusTokens = tokens.Take(remoteIndex)
                .Where(token => !WindowsDrivePattern.IsMatch(token) && token is not "New")
                .ToArray();
            var status = statusTokens.Length == 0 ? "Connected" : string.Join(" ", statusTokens);
            var remote = tokens[remoteIndex];
            var provider = remoteIndex + 1 < tokens.Length
                ? string.Join(" ", tokens.Skip(remoteIndex + 1))
                : "Windows network";
            results.Add(new NetworkConnectionInfo(
                status, local, remote, provider, string.IsNullOrWhiteSpace(local) ? remote : local));
        }

        return results
            .GroupBy(item => item.DisconnectTarget, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(item => string.IsNullOrWhiteSpace(item.LocalName))
            .ThenBy(item => item.LocalName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.RemotePath, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static IReadOnlyList<NetworkConnectionInfo> ParseLinuxMounts(string output)
    {
        var results = new List<NetworkConnectionInfo>();
        foreach (var rawLine in SplitLines(output))
        {
            var tokens = rawLine.Split((char[]) null, StringSplitOptions.RemoveEmptyEntries);
            string source;
            string target;
            string fileSystem;
            if (tokens.Length >= 3 && !string.Equals(tokens[1], "on", StringComparison.Ordinal))
            {
                source = UnescapeMountValue(tokens[0]);
                target = UnescapeMountValue(tokens[1]);
                fileSystem = tokens[2];
            }
            else
            {
                var onIndex = Array.FindIndex(tokens, token => string.Equals(token, "on", StringComparison.Ordinal));
                var typeIndex = Array.FindIndex(tokens, token => string.Equals(token, "type", StringComparison.Ordinal));
                if (onIndex != 1 || typeIndex < 3 || typeIndex + 1 >= tokens.Length)
                {
                    continue;
                }
                source = UnescapeMountValue(tokens[0]);
                target = UnescapeMountValue(tokens[2]);
                fileSystem = tokens[typeIndex + 1];
            }

            if (!IsNetworkMount(source, fileSystem))
            {
                continue;
            }

            results.Add(new NetworkConnectionInfo(
                "Connected", target, source, fileSystem, target));
        }

        return results
            .GroupBy(item => item.LocalName + "\n" + item.RemotePath, StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(item => item.LocalName, StringComparer.Ordinal)
            .ToArray();
    }

    public static IReadOnlyList<NetworkConnectionInfo> ParseMacMounts(string output)
    {
        var results = new List<NetworkConnectionInfo>();
        foreach (var rawLine in SplitLines(output))
        {
            var match = Regex.Match(rawLine, "^(?<source>.+?) on (?<target>.+?) \\((?<details>[^)]*)\\)$");
            if (!match.Success)
            {
                continue;
            }

            var source = match.Groups["source"].Value;
            var target = match.Groups["target"].Value;
            var fileSystem = match.Groups["details"].Value.Split(',')[0].Trim();
            if (!IsNetworkMount(source, fileSystem))
            {
                continue;
            }
            results.Add(new NetworkConnectionInfo("Connected", target, source, fileSystem, target));
        }
        return results.OrderBy(item => item.LocalName, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static IReadOnlyList<NetworkConnectionInfo> ParseGioMounts(string output)
    {
        var results = new List<NetworkConnectionInfo>();
        foreach (var rawLine in SplitLines(output))
        {
            var match = Regex.Match(rawLine,
                @"^Mount\(\d+\):\s*(?<name>.*?)\s*->\s*(?<uri>[A-Za-z][A-Za-z0-9+.-]*://\S+)\s*$");
            if (!match.Success)
            {
                continue;
            }
            var uri = match.Groups["uri"].Value.Trim();
            if (!IsNetworkUri(uri))
            {
                continue;
            }
            results.Add(new NetworkConnectionInfo(
                "Connected", match.Groups["name"].Value.Trim(), uri, "GIO", uri));
        }
        return results;
    }

    private static NetworkConnectionCommand CreateWindowsConnectCommand(
        string localName, string remotePath, bool persistent)
    {
        if (!remotePath.StartsWith("\\\\", StringComparison.Ordinal))
        {
            throw new InvalidDataException(@"Windows network paths must use the \\server\share form.");
        }
        if (string.IsNullOrWhiteSpace(localName))
        {
            localName = "*";
        }
        if (localName != "*" && !WindowsDrivePattern.IsMatch(localName))
        {
            throw new InvalidDataException("Use a drive letter such as Z:, or leave the local name empty.");
        }
        return new NetworkConnectionCommand(
            "net.exe", new[] {"use", localName, remotePath, persistent ? "/persistent:yes" : "/persistent:no"});
    }

    private static NetworkConnectionCommand CreateLinuxConnectCommand(string remotePath)
    {
        var uri = NormalizeNetworkUri(remotePath);
        return new NetworkConnectionCommand("gio", new[] {"mount", uri});
    }

    private static NetworkConnectionCommand CreateMacConnectCommand(string remotePath)
    {
        var uri = NormalizeNetworkUri(remotePath);
        return new NetworkConnectionCommand("open", new[] {uri});
    }

    private static string NormalizeNetworkUri(string remotePath)
    {
        if (remotePath.StartsWith("\\\\", StringComparison.Ordinal))
        {
            remotePath = "smb://" + remotePath.TrimStart('\\').Replace('\\', '/');
        }
        if (!Uri.TryCreate(remotePath, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("smb" or "sftp" or "ftp" or "ftps" or "dav" or "davs" or "nfs"))
        {
            throw new InvalidDataException("Use a supported smb://, sftp://, ftp(s)://, dav(s):// or nfs:// URI.");
        }
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new InvalidDataException("Do not put credentials in the URI. The operating system will request them securely.");
        }
        return uri.AbsoluteUri;
    }

    private static bool IsNetworkUri(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme is "smb" or "sftp" or "ftp" or "ftps" or "dav" or "davs" or "nfs";

    private static bool IsNetworkMount(string source, string fileSystem) =>
        NetworkFileSystems.Contains(fileSystem) ||
        source.StartsWith("//", StringComparison.Ordinal) ||
        source.StartsWith("smb://", StringComparison.OrdinalIgnoreCase) ||
        source.StartsWith("afp://", StringComparison.OrdinalIgnoreCase) ||
        source.Contains(":/", StringComparison.Ordinal) && fileSystem.StartsWith("nfs", StringComparison.OrdinalIgnoreCase);

    private static string UnescapeMountValue(string value) => value
        .Replace("\\040", " ", StringComparison.Ordinal)
        .Replace("\\011", "\t", StringComparison.Ordinal)
        .Replace("\\134", "\\", StringComparison.Ordinal);

    private static IEnumerable<string> SplitLines(string value) =>
        (value ?? string.Empty).Split(new[] {"\r\n", "\n", "\r"}, StringSplitOptions.RemoveEmptyEntries);

    private static async Task<NetworkConnectionCommandResult> RunAsync(
        NetworkConnectionCommand command, CancellationToken cancellationToken)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = command.FileName,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };
            foreach (var argument in command.Arguments)
            {
                process.StartInfo.ArgumentList.Add(argument);
            }
            if (!process.Start())
            {
                return new NetworkConnectionCommandResult(false, -1, string.Empty,
                    $"Unable to start '{command.FileName}'.");
            }
            var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            return new NetworkConnectionCommandResult(true, process.ExitCode,
                await outputTask, await errorTask);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            return new NetworkConnectionCommandResult(false, -1, string.Empty,
                $"The native network command '{command.FileName}' is unavailable: {exception.Message}");
        }
    }
}

/// <summary>
/// Integrated equivalent of Total Commander's Network Connections dialog.
/// It inventories active mappings/mounts and safely delegates authentication to the OS.
/// </summary>
public sealed partial class NetworkConnectionsDialogViewModel :
    ParameterizedDialogViewModelBase<DialogResultBase, NetworkConnectionsNavigationParameter>
{
    private readonly IResourceOpeningService _resourceOpeningService;
    private readonly IDialogService _dialogService;
    private readonly NetworkConnectionPlatform _platform;

    public ObservableCollection<NetworkConnectionInfo> Connections { get; } = new();

    [Reactive] private NetworkConnectionInfo _selectedConnection;
    [Reactive] private string _localName;
    [Reactive] private string _remotePath;
    [Reactive] private bool _persistent = true;
    [Reactive] private bool _isBusy;
    [Reactive] private bool _isDisconnectOnly;
    [Reactive] private string _statusMessage;

    public string DialogTitle => IsDisconnectOnly ? "Disconnect Network Drives" : "Network Connections";
    public bool ShowConnectionInput => !IsDisconnectOnly;
    public bool ShowConnectButton => !IsDisconnectOnly;
    public bool ShowBrowseButtons => !IsDisconnectOnly;

    public string LocalNameLabel => _platform == NetworkConnectionPlatform.Windows
        ? "Drive letter (optional)"
        : "Local name is assigned by the operating system";

    public string PlatformHelp => IsDisconnectOnly
        ? "Select an active network mapping or mount and choose Disconnect selected."
        : _platform switch
        {
            NetworkConnectionPlatform.Windows => @"Enter a UNC path such as \\server\share. Windows Credential Manager handles authentication.",
            NetworkConnectionPlatform.Linux => "Enter an smb://, sftp://, ftp(s)://, dav(s):// or nfs:// URI. GIO handles authentication and mounting.",
            _ => "Enter an smb://, sftp://, ftp(s)://, dav(s):// or nfs:// URI. macOS handles authentication and mounting."
        };

    public ICommand RefreshCommand { get; }
    public ICommand ConnectCommand { get; }
    public ICommand DisconnectCommand { get; }
    public ICommand BrowseCommand { get; }
    public ICommand BrowseNetworkCommand { get; }

    public NetworkConnectionsDialogViewModel(
        IResourceOpeningService resourceOpeningService, IDialogService dialogService = null)
    {
        _resourceOpeningService = resourceOpeningService;
        _dialogService = dialogService;
        _platform = NetworkConnectionService.CurrentPlatform;
        LocalName = _platform == NetworkConnectionPlatform.Windows ? "Z:" : string.Empty;
        RemotePath = _platform == NetworkConnectionPlatform.Windows ? @"\\server\share" : "smb://server/share";
        RefreshCommand = ReactiveCommand.CreateFromTask(RefreshAsync);
        ConnectCommand = ReactiveCommand.CreateFromTask(ConnectAsync);
        DisconnectCommand = ReactiveCommand.CreateFromTask(DisconnectAsync);
        BrowseCommand = ReactiveCommand.Create(BrowseSelected);
        BrowseNetworkCommand = ReactiveCommand.CreateFromTask(BrowseNetworkAsync);
        _ = RefreshAsync();
    }

    public override void Activate(NetworkConnectionsNavigationParameter parameter)
    {
        IsDisconnectOnly = parameter.DisconnectOnly;
        this.RaisePropertyChanged(nameof(DialogTitle));
        this.RaisePropertyChanged(nameof(ShowConnectionInput));
        this.RaisePropertyChanged(nameof(ShowConnectButton));
        this.RaisePropertyChanged(nameof(ShowBrowseButtons));
        this.RaisePropertyChanged(nameof(PlatformHelp));
        if (IsDisconnectOnly)
        {
            StatusMessage = "Select an active network mapping or mount to disconnect.";
        }
    }

    private Task BrowseNetworkAsync()
    {
        if (_dialogService is null)
        {
            StatusMessage = "The network browser is unavailable in this application configuration.";
            return Task.CompletedTask;
        }

        return _dialogService.ShowDialogAsync(nameof(NetworkNeighborhoodDialogViewModel));
    }

    private async Task RefreshAsync()
    {
        IsBusy = true;
        StatusMessage = "Discovering active network connections…";
        try
        {
            var selectedTarget = SelectedConnection?.DisconnectTarget;
            var discovered = await NetworkConnectionService.DiscoverAsync(_platform);
            Connections.Clear();
            foreach (var connection in discovered)
            {
                Connections.Add(connection);
            }
            SelectedConnection = Connections.FirstOrDefault(item =>
                                     string.Equals(item.DisconnectTarget, selectedTarget, StringComparison.OrdinalIgnoreCase))
                                 ?? Connections.FirstOrDefault();
            StatusMessage = Connections.Count == 0
                ? "No active network connections were discovered."
                : $"Discovered {Connections.Count} active network connection(s).";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Unable to discover network connections: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ConnectAsync()
    {
        IsBusy = true;
        try
        {
            var command = NetworkConnectionService.CreateConnectCommand(_platform, LocalName, RemotePath, Persistent);
            StatusMessage = "Connecting through the operating system…";
            var result = await NetworkConnectionService.ExecuteAsync(command);
            StatusMessage = result.Succeeded
                ? "The network connection was created. Credentials, if required, are managed by the operating system."
                : result.Message;
            await RefreshAsync();
        }
        catch (Exception exception)
        {
            StatusMessage = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task DisconnectAsync()
    {
        if (SelectedConnection is null)
        {
            StatusMessage = "Select a connection to disconnect.";
            return;
        }
        IsBusy = true;
        try
        {
            var command = NetworkConnectionService.CreateDisconnectCommand(_platform, SelectedConnection);
            StatusMessage = "Disconnecting through the operating system…";
            var result = await NetworkConnectionService.ExecuteAsync(command);
            StatusMessage = result.Succeeded ? "The network connection was disconnected." : result.Message;
            await RefreshAsync();
        }
        catch (Exception exception)
        {
            StatusMessage = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void BrowseSelected()
    {
        var target = SelectedConnection?.LocalName;
        if (string.IsNullOrWhiteSpace(target) || target == "—")
        {
            target = SelectedConnection?.RemotePath;
        }
        if (string.IsNullOrWhiteSpace(target))
        {
            StatusMessage = "Select a connection to browse.";
            return;
        }
        _resourceOpeningService?.Open(target);
    }
}
