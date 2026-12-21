using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.Services.Abstractions;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed record AdministrativeShareInfo(string Name, string Type, string Comment, string NetworkPath);

public sealed partial class AdministrativeSharesDialogViewModel : DialogViewModelBase
{
    private static readonly Regex ShareLinePattern = new(
        @"^(?<name>[^\s]+)\s+(?<type>Disk|IPC)\b\s*(?<comment>.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex HostNamePattern = new(
        @"^[A-Za-z0-9](?:[A-Za-z0-9._-]{0,251}[A-Za-z0-9])?$",
        RegexOptions.CultureInvariant);

    private readonly IResourceOpeningService _resourceOpeningService;
    private readonly IFilesOperationsMediator _filesOperationsMediator;

    public ObservableCollection<AdministrativeShareInfo> Shares { get; } = new();

    private string _serverName;
    private AdministrativeShareInfo _selectedShare;
    private string _statusMessage;
    private bool _isBusy;

    public string ServerName
    {
        get => _serverName;
        set => this.RaiseAndSetIfChanged(ref _serverName, value);
    }

    public AdministrativeShareInfo SelectedShare
    {
        get => _selectedShare;
        set => this.RaiseAndSetIfChanged(ref _selectedShare, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => this.RaiseAndSetIfChanged(ref _statusMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => this.RaiseAndSetIfChanged(ref _isBusy, value);
    }

    public ICommand RefreshCommand { get; }
    public ICommand BrowseCommand { get; }
    public ICommand OpenExternallyCommand { get; }

    public AdministrativeSharesDialogViewModel(
        IResourceOpeningService resourceOpeningService, IFilesOperationsMediator filesOperationsMediator = null)
    {
        _resourceOpeningService = resourceOpeningService;
        _filesOperationsMediator = filesOperationsMediator;
        ServerName = string.Empty;
        StatusMessage = "Enter a Windows computer name to list its administrative shares.";
        RefreshCommand = ReactiveCommand.CreateFromTask(RefreshAsync);
        BrowseCommand = ReactiveCommand.Create(BrowseSelected);
        OpenExternallyCommand = ReactiveCommand.Create(OpenSelectedExternally);
    }

    public static bool TryParseServerName(string value, out string serverName)
    {
        serverName = value?.Trim() ?? string.Empty;
        if (serverName.StartsWith("\\\\", StringComparison.Ordinal))
        {
            serverName = serverName[2..];
        }

        return serverName.Length > 0 && HostNamePattern.IsMatch(serverName) &&
               (Uri.CheckHostName(serverName) is UriHostNameType.Dns or UriHostNameType.IPv4 ||
                IPAddress.TryParse(serverName, out _));
    }

    public static IReadOnlyCollection<AdministrativeShareInfo> ParseShares(string serverName, string output)
    {
        if (!TryParseServerName(serverName, out var validatedServer))
        {
            throw new InvalidDataException("Enter a valid Windows computer name.");
        }

        return (output ?? string.Empty).Split(new[] {"\r\n", "\n", "\r"}, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => ShareLinePattern.Match(line.Trim()))
            .Where(match => match.Success)
            .Select(match =>
            {
                var name = match.Groups["name"].Value;
                return new AdministrativeShareInfo(
                    name,
                    match.Groups["type"].Value,
                    match.Groups["comment"].Value.Trim(),
                    $"\\\\{validatedServer}\\{name}");
            })
            .Where(share => share.Name.EndsWith('$'))
            .GroupBy(share => share.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(share => share.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private async Task RefreshAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            StatusMessage = "Administrative SMB shares can be discovered only from Windows.";
            return;
        }
        if (!TryParseServerName(ServerName, out var server))
        {
            StatusMessage = "Enter a valid server name or IPv4 address.";
            return;
        }

        IsBusy = true;
        StatusMessage = $"Querying administrative shares on {server}…";
        try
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
            process.StartInfo.ArgumentList.Add("view");
            process.StartInfo.ArgumentList.Add($"\\\\{server}");
            process.StartInfo.ArgumentList.Add("/all");

            if (!process.Start())
            {
                throw new InvalidOperationException("Unable to start the Windows network share query.");
            }

            var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!timeout.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw new TimeoutException($"The share query for '{server}' exceeded 30 seconds.");
            }

            var output = await outputTask;
            var error = await errorTask;
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(error)
                    ? output.Trim()
                    : error.Trim());
            }

            var shares = ParseShares(server, output);
            Shares.Clear();
            foreach (var share in shares)
            {
                Shares.Add(share);
            }

            SelectedShare = Shares.FirstOrDefault();
            StatusMessage = Shares.Count == 0
                ? $"No administrative shares were returned by {server}. The server may hide them or deny access."
                : $"Found {Shares.Count} administrative share(s) on {server}. Windows handles authentication and access permissions.";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            StatusMessage = $"Unable to list shares on {server}: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void BrowseSelected()
    {
        if (SelectedShare is null)
        {
            StatusMessage = "Select an administrative share to browse.";
            return;
        }

        var activePanel = _filesOperationsMediator?.ActiveFilesPanelViewModel;
        if (activePanel is null)
        {
            StatusMessage = "The active file panel is unavailable.";
            return;
        }

        activePanel.CurrentDirectory = SelectedShare.NetworkPath;
        StatusMessage = $"Opening {SelectedShare.NetworkPath} in the active pane. Windows handles authentication and access permissions.";
    }

    private void OpenSelectedExternally()
    {
        if (SelectedShare is null)
        {
            StatusMessage = "Select an administrative share to open.";
            return;
        }

        _resourceOpeningService.Open(SelectedShare.NetworkPath);
    }
}
