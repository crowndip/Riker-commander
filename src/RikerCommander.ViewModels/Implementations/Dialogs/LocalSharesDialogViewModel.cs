using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Services.Interfaces;
using ReactiveUI.Reactive;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed record LocalShareInfo(string Name, string Path, string Comment)
{
    public bool CanRemove => !Name.EndsWith('$');
}

public sealed class LocalSharesDialogViewModel : ParameterizedDialogViewModelBase<LocalSharesNavigationParameter>
{
    private static readonly Regex ShareRowPattern = new(
        @"^\s*(?<name>[^\s]+)\s{2,}(?<resource>.*?)(?:\s{2,}(?<comment>.*))?\s*$",
        RegexOptions.CultureInvariant);
    private readonly ISystemDialogService _systemDialogService;

    private string _shareName;
    private string _directoryPath;
    private string _principal;
    private string _permission;
    private string _statusMessage;
    private bool _isBusy;
    private bool _isRemovalConfirmed;
    private LocalShareInfo _selectedShare;

    public ObservableCollection<LocalShareInfo> Shares { get; } = new();
    public IReadOnlyList<string> Permissions { get; } = new[] { "READ", "CHANGE", "FULL" };
    public string ShareName { get => _shareName; set => this.RaiseAndSetIfChanged(ref _shareName, value); }
    public string DirectoryPath { get => _directoryPath; set => this.RaiseAndSetIfChanged(ref _directoryPath, value); }
    public string Principal { get => _principal; set => this.RaiseAndSetIfChanged(ref _principal, value); }
    public string Permission { get => _permission; set => this.RaiseAndSetIfChanged(ref _permission, value); }
    public string StatusMessage { get => _statusMessage; set => this.RaiseAndSetIfChanged(ref _statusMessage, value); }
    public bool IsBusy { get => _isBusy; set => this.RaiseAndSetIfChanged(ref _isBusy, value); }
    public bool IsRemovalConfirmed { get => _isRemovalConfirmed; set => this.RaiseAndSetIfChanged(ref _isRemovalConfirmed, value); }
    public LocalShareInfo SelectedShare
    {
        get => _selectedShare;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedShare, value);
            IsRemovalConfirmed = false;
        }
    }

    public ICommand RefreshCommand { get; }
    public ICommand BrowseDirectoryCommand { get; }
    public ICommand CreateShareCommand { get; }
    public ICommand UpdateSharePermissionCommand { get; }
    public ICommand RemoveShareCommand { get; }

    public LocalSharesDialogViewModel(ISystemDialogService systemDialogService)
    {
        _systemDialogService = systemDialogService;
        ShareName = string.Empty;
        DirectoryPath = string.Empty;
        Principal = "Everyone";
        Permission = "READ";
        StatusMessage = OperatingSystem.IsWindows()
            ? "Review local shares or create a share for a directory."
            : "Local Windows shares can be managed only on Windows.";
        RefreshCommand = ReactiveCommand.CreateFromTask(RefreshAsync);
        BrowseDirectoryCommand = ReactiveCommand.CreateFromTask(BrowseDirectoryAsync);
        CreateShareCommand = ReactiveCommand.CreateFromTask(CreateShareAsync);
        UpdateSharePermissionCommand = ReactiveCommand.CreateFromTask(UpdateSharePermissionAsync);
        RemoveShareCommand = ReactiveCommand.CreateFromTask(RemoveShareAsync);
    }

    public override void Activate(LocalSharesNavigationParameter parameter)
    {
        if (Directory.Exists(parameter.CurrentDirectory))
        {
            DirectoryPath = parameter.CurrentDirectory;
            ShareName = Path.GetFileName(parameter.CurrentDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }
        RefreshCommand.Execute(null);
    }

    public static IReadOnlyCollection<LocalShareInfo> ParseShares(string output)
    {
        return (output ?? string.Empty).Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => ShareRowPattern.Match(line))
            .Where(match => match.Success && !match.Groups["resource"].Value.Trim().StartsWith("---", StringComparison.Ordinal))
            .Select(match => new LocalShareInfo(
                match.Groups["name"].Value,
                match.Groups["resource"].Value.Trim(),
                match.Groups["comment"].Value.Trim()))
            .Where(share => !string.Equals(share.Name, "Share", StringComparison.OrdinalIgnoreCase))
            .GroupBy(share => share.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(share => share.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static string[] CreateShareArguments(string name, string path, string principal, string permission)
    {
        name = ValidateShareName(name);
        path = path?.Trim() ?? string.Empty;
        var grant = ValidateGrant(principal, permission);
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !Directory.Exists(path))
        {
            throw new InvalidDataException("Choose an existing directory to share.");
        }

        return new[] { "share", $"{name}={path}" }
            .Concat(grant.Principals.Select(name => $"/grant:{name},{grant.Permission}"))
            .ToArray();
    }

    public static string[] UpdateSharePermissionArguments(
        LocalShareInfo share, string principal, string permission)
    {
        ArgumentNullException.ThrowIfNull(share);
        if (!share.CanRemove)
        {
            throw new InvalidOperationException("Built-in administrative shares ending in '$' cannot be changed here.");
        }

        var name = ValidateShareName(share.Name);
        var grant = ValidateGrant(principal, permission);
        return new[] { "share", name }
            .Concat(grant.Principals.Select(principalName => $"/grant:{principalName},{grant.Permission}"))
            .ToArray();
    }

    public static string[] RemoveShareArguments(LocalShareInfo share)
    {
        ArgumentNullException.ThrowIfNull(share);
        if (!share.CanRemove)
        {
            throw new InvalidOperationException("Built-in administrative shares ending in '$' cannot be removed here.");
        }

        return new[] { "share", share.Name, "/delete", "/y" };
    }

    private static string ValidateShareName(string name)
    {
        name = name?.Trim() ?? string.Empty;
        const string forbiddenCharacters = "\\/:*?\"<>|[]+=;,";
        if (name.Length is < 1 or > 80 || name is "." or ".." || name.EndsWith('$') ||
            name.Any(character => char.IsControl(character) || forbiddenCharacters.Contains(character)) ||
            name.EndsWith('.') || name.EndsWith(' '))
        {
            throw new InvalidDataException("Enter a share name of 1 to 80 characters without Windows-reserved characters or a trailing dot, space, or dollar sign.");
        }

        return name;
    }

    private static (string[] Principals, string Permission) ValidateGrant(string principal, string permission)
    {
        var principals = (principal ?? string.Empty).Split(';', StringSplitOptions.TrimEntries);
        permission = permission?.Trim().ToUpperInvariant() ?? string.Empty;
        if (principals.Length == 0 || principals.Any(name =>
                string.IsNullOrWhiteSpace(name) || name.Length > 256 || name.Contains(',') || name.Any(char.IsControl)))
        {
            throw new InvalidDataException("Enter one or more Windows user or group names separated by semicolons, without commas or control characters.");
        }
        if (permission is not ("READ" or "CHANGE" or "FULL"))
        {
            throw new InvalidDataException("Choose READ, CHANGE, or FULL access.");
        }

        return (principals.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), permission);
    }

    private async Task RefreshAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            StatusMessage = "Local Windows shares can be listed only on Windows.";
            return;
        }

        IsBusy = true;
        try
        {
            var result = await RunNetAsync(new[] { "share" });
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(FormatResult(result));
            }

            var shares = ParseShares(result.Output);
            Shares.Clear();
            foreach (var share in shares)
            {
                Shares.Add(share);
            }
            SelectedShare = Shares.FirstOrDefault();
            StatusMessage = $"Found {Shares.Count} local share(s). Built-in shares ending in '$' are protected from removal.";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            StatusMessage = $"Unable to list local shares: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task BrowseDirectoryAsync()
    {
        var selected = await _systemDialogService.GetDirectoryAsync(DirectoryPath);
        if (!string.IsNullOrWhiteSpace(selected))
        {
            DirectoryPath = selected;
            if (string.IsNullOrWhiteSpace(ShareName))
            {
                ShareName = Path.GetFileName(selected.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
        }
    }

    private async Task CreateShareAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            StatusMessage = "Local Windows shares can be created only on Windows.";
            return;
        }

        IsBusy = true;
        try
        {
            var arguments = CreateShareArguments(ShareName, DirectoryPath, Principal, Permission);
            var result = await RunNetAsync(arguments);
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(FormatResult(result));
            }

            StatusMessage = FormatResult(result);
            await RefreshAsync();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            StatusMessage = $"Unable to create the share: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task UpdateSharePermissionAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            StatusMessage = "Local Windows share permissions can be changed only on Windows.";
            return;
        }
        if (SelectedShare is null)
        {
            StatusMessage = "Select a local share to update.";
            return;
        }

        IsBusy = true;
        try
        {
            var arguments = UpdateSharePermissionArguments(SelectedShare, Principal, Permission);
            var result = await RunNetAsync(arguments);
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(FormatResult(result));
            }

            StatusMessage = FormatResult(result);
            await RefreshAsync();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            StatusMessage = $"Unable to update share access: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RemoveShareAsync()
    {
        if (!IsRemovalConfirmed)
        {
            StatusMessage = "Confirm that you want to stop sharing the selected directory before removing it.";
            return;
        }
        if (!OperatingSystem.IsWindows())
        {
            StatusMessage = "Local Windows shares can be removed only on Windows.";
            return;
        }
        if (SelectedShare is null)
        {
            StatusMessage = "Select a local share to remove.";
            return;
        }

        IsBusy = true;
        try
        {
            var result = await RunNetAsync(RemoveShareArguments(SelectedShare));
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(FormatResult(result));
            }

            StatusMessage = FormatResult(result);
            await RefreshAsync();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            StatusMessage = $"Unable to remove the share: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunNetAsync(string[] arguments)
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
            throw new InvalidOperationException("Unable to start the Windows network-share manager.");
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
            throw new TimeoutException("The Windows share operation exceeded 30 seconds.");
        }

        return (process.ExitCode, await outputTask, await errorTask);
    }

    private static string FormatResult((int ExitCode, string Output, string Error) result)
    {
        var detail = string.IsNullOrWhiteSpace(result.Error) ? result.Output : result.Error;
        return string.IsNullOrWhiteSpace(detail)
            ? $"The Windows share command exited with code {result.ExitCode}."
            : detail.Trim();
    }
}
