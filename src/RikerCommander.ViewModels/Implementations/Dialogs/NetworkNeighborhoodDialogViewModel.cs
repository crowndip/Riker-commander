using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed record NetworkServerInfo(string Name, string Comment);

public sealed record NetworkNeighborhoodShareInfo(string Name, string Type, string Comment, string NetworkPath);

public sealed class NetworkNeighborhoodDialogViewModel : DialogViewModelBase
{
    private static readonly Regex ServerLinePattern = new(
        @"^\\\\(?<name>[^\s]+)(?:\s+(?<comment>.*))?$", RegexOptions.CultureInvariant);
    private static readonly Regex ShareLinePattern = new(
        @"^(?<name>[^\s]+)\s+(?<type>Disk|IPC)\b\s*(?<comment>.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly char[] InvalidShareNameCharacters =
        {'\\', '/', '[', ']', ':', '|', '<', '>', '+', '=', ';', ',', '*', '?', '"'};
    private readonly IResourceOpeningService _resourceOpeningService;
    private readonly IFilesOperationsMediator _filesOperationsMediator;

    private NetworkServerInfo _selectedServer;
    private NetworkNeighborhoodShareInfo _selectedShare;
    private string _serverName;
    private string _shareName;
    private string _statusMessage;
    private bool _isBusy;

    public ObservableCollection<NetworkServerInfo> Servers { get; } = new();
    public ObservableCollection<NetworkNeighborhoodShareInfo> Shares { get; } = new();
    public NetworkServerInfo SelectedServer
    {
        get => _selectedServer;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedServer, value);
            if (value is not null)
            {
                ServerName = value.Name;
                Shares.Clear();
                SelectedShare = null;
            }
        }
    }
    public NetworkNeighborhoodShareInfo SelectedShare
    {
        get => _selectedShare;
        set => this.RaiseAndSetIfChanged(ref _selectedShare, value);
    }
    public string ServerName { get => _serverName; set => this.RaiseAndSetIfChanged(ref _serverName, value); }
    public string ShareName { get => _shareName; set => this.RaiseAndSetIfChanged(ref _shareName, value); }
    public string StatusMessage { get => _statusMessage; set => this.RaiseAndSetIfChanged(ref _statusMessage, value); }
    public bool IsBusy { get => _isBusy; set => this.RaiseAndSetIfChanged(ref _isBusy, value); }

    public ICommand RefreshServersCommand { get; }
    public ICommand ListSharesCommand { get; }
    public ICommand BrowseShareCommand { get; }
    public ICommand OpenShareExternallyCommand { get; }
    public ICommand BrowseManualShareCommand { get; }
    public ICommand OpenManualShareInActivePanelCommand { get; }

    public NetworkNeighborhoodDialogViewModel(
        IResourceOpeningService resourceOpeningService, IFilesOperationsMediator filesOperationsMediator = null)
    {
        _resourceOpeningService = resourceOpeningService;
        _filesOperationsMediator = filesOperationsMediator;
        ServerName = string.Empty;
        ShareName = string.Empty;
        StatusMessage = OperatingSystem.IsWindows()
            ? "Discover Windows computers on the local network or enter a server name."
            : "Windows network neighborhood discovery is available only on Windows.";
        RefreshServersCommand = ReactiveCommand.CreateFromTask(RefreshServersAsync);
        ListSharesCommand = ReactiveCommand.CreateFromTask(ListSharesAsync);
        BrowseShareCommand = ReactiveCommand.Create(BrowseSelectedShare);
        OpenShareExternallyCommand = ReactiveCommand.Create(OpenSelectedShareExternally);
        BrowseManualShareCommand = ReactiveCommand.Create(BrowseManualShare);
        OpenManualShareInActivePanelCommand = ReactiveCommand.Create(OpenManualShareInActivePanel);
        BrowseManualShareCommand = ReactiveCommand.Create(BrowseManualShare);
    }

    public static IReadOnlyCollection<NetworkServerInfo> ParseServers(string output)
    {
        return (output ?? string.Empty).Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => ServerLinePattern.Match(line.Trim()))
            .Where(match => match.Success && AdministrativeSharesDialogViewModel.TryParseServerName(
                match.Groups["name"].Value, out _))
            .Select(match => new NetworkServerInfo(
                match.Groups["name"].Value,
                match.Groups["comment"].Value.Trim()))
            .GroupBy(server => server.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(server => server.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static bool TryParseShareName(string value, out string shareName)
    {
        shareName = value?.Trim() ?? string.Empty;
        return shareName.Length > 0 && shareName != "." && shareName != ".." &&
               !shareName.Any(char.IsControl) && shareName.IndexOfAny(InvalidShareNameCharacters) < 0;
    }

    public static IReadOnlyCollection<NetworkNeighborhoodShareInfo> ParseShares(string serverName, string output)
    {
        if (!AdministrativeSharesDialogViewModel.TryParseServerName(serverName, out var validatedServer))
        {
            throw new InvalidOperationException("Enter a valid Windows computer name or IPv4 address.");
        }

        return (output ?? string.Empty).Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => ShareLinePattern.Match(line.Trim()))
            .Where(match => match.Success)
            .Select(match =>
            {
                var name = match.Groups["name"].Value;
                return new NetworkNeighborhoodShareInfo(
                    name,
                    match.Groups["type"].Value,
                    match.Groups["comment"].Value.Trim(),
                    $"\\\\{validatedServer}\\{name}");
            })
            .Where(share => string.Equals(share.Type, "Disk", StringComparison.OrdinalIgnoreCase))
            .GroupBy(share => share.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(share => share.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private async Task RefreshServersAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            StatusMessage = "Windows network neighborhood discovery is available only on Windows.";
            return;
        }

        IsBusy = true;
        StatusMessage = "Discovering computers visible to this Windows account…";
        try
        {
            var result = await RunNetAsync("view");
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(FormatResult(result));
            }

            var servers = ParseServers(result.Output);
            Servers.Clear();
            foreach (var server in servers)
            {
                Servers.Add(server);
            }
            SelectedServer = Servers.FirstOrDefault();
            StatusMessage = Servers.Count == 0
                ? "No computers were returned. Network discovery, server policy, or permissions may prevent enumeration; you can enter a server name manually."
                : $"Found {Servers.Count} computer(s) visible to this Windows account.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Unable to discover network computers: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ListSharesAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            StatusMessage = "Windows network shares can be listed only on Windows.";
            return;
        }
        if (!AdministrativeSharesDialogViewModel.TryParseServerName(ServerName, out var server))
        {
            StatusMessage = "Enter a valid Windows computer name or IPv4 address.";
            return;
        }

        IsBusy = true;
        StatusMessage = $"Listing shares on {server}…";
        try
        {
            var result = await RunNetAsync("view", $"\\\\{server}");
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(FormatResult(result));
            }

            var shares = ParseShares(server, result.Output);
            Shares.Clear();
            foreach (var share in shares)
            {
                Shares.Add(share);
            }
            SelectedShare = Shares.FirstOrDefault();
            StatusMessage = Shares.Count == 0
                ? $"No browsable disk shares were returned by {server}; server policy or permissions may limit discovery."
                : $"Found {Shares.Count} browsable share(s) on {server}. Windows handles authentication and access permissions.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Unable to list shares on {server}: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void BrowseSelectedShare()
    {
        if (SelectedShare is null)
        {
            StatusMessage = "Select a network share to browse.";
            return;
        }

        NavigateInActivePanel(SelectedShare.NetworkPath);
    }

    private void OpenSelectedShareExternally()
    {
        if (SelectedShare is null)
        {
            StatusMessage = "Select a network share to open.";
            return;
        }

        _resourceOpeningService.Open(SelectedShare.NetworkPath);
    }

    private void BrowseManualShare()
    {
        if (!TryGetManualSharePath(out var networkPath))
        {
            return;
        }

        _resourceOpeningService.Open(networkPath);
        StatusMessage = $"Opening {networkPath} externally. Windows handles authentication and access permissions.";
    }

    private void OpenManualShareInActivePanel()
    {
        if (TryGetManualSharePath(out var networkPath))
        {
            NavigateInActivePanel(networkPath);
        }
    }

    private bool TryGetManualSharePath(out string networkPath)
    {
        networkPath = null;
        if (!AdministrativeSharesDialogViewModel.TryParseServerName(ServerName, out var server))
        {
            StatusMessage = "Enter a valid Windows computer name or IPv4 address.";
            return false;
        }
        if (!TryParseShareName(ShareName, out var share))
        {
            StatusMessage = "Enter a valid share name without path separators or reserved characters.";
            return false;
        }

        networkPath = $"\\\\{server}\\{share}";
        return true;
    }

    private void NavigateInActivePanel(string networkPath)
    {
        var activePanel = _filesOperationsMediator?.ActiveFilesPanelViewModel;
        if (activePanel is null)
        {
            StatusMessage = "The active file panel is unavailable.";
            return;
        }

        activePanel.CurrentDirectory = networkPath;
        StatusMessage = $"Opening {networkPath} in the active pane. Windows handles authentication and access permissions.";
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunNetAsync(params string[] arguments)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "net.exe",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.Default,
                StandardErrorEncoding = Encoding.Default,
                CreateNoWindow = true
            }
        };
        foreach (var argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }
        if (!process.Start())
        {
            throw new InvalidOperationException("Unable to start the Windows network browser.");
        }

        var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("The Windows network query exceeded 30 seconds.");
        }

        return (process.ExitCode, await outputTask, await errorTask);
    }

    private static string FormatResult((int ExitCode, string Output, string Error) result)
    {
        var detail = string.IsNullOrWhiteSpace(result.Error) ? result.Output : result.Error;
        return string.IsNullOrWhiteSpace(detail)
            ? $"The Windows network query exited with code {result.ExitCode}."
            : detail.Trim();
    }
}
