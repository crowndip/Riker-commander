using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Implementations.Menu;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

public sealed partial class FtpProfileRowViewModel : ViewModelBase
{
    [Reactive] private string _name;
    [Reactive] private string _uriText;
    [Reactive] private string _userName;
    [Reactive] private string _hostKeyFingerprint;

    public FtpProfileRowViewModel(string name, string uriText, string userName, string hostKeyFingerprint = "")
    {
        Name = name;
        UriText = uriText;
        UserName = userName;
        HostKeyFingerprint = hostKeyFingerprint;
    }
}

/// <summary>
/// Total Commander-style visual connection manager. The file format remains the
/// backward-compatible name|URI|user format and never contains a password.
/// </summary>
public sealed partial class FtpConnectionsDialogViewModel :
    ParameterizedDialogViewModelBase<FtpConnectionsDialogResult, FtpConnectionsNavigationParameter>
{
    private const string Header =
        "# Riker Commander FTP profiles. One name|URI|user[|SFTP SHA256 host key] entry per line. Passwords are never stored here.";
    private string _configurationPath;

    public ObservableCollection<FtpProfileRowViewModel> Profiles { get; } = new();

    [Reactive] private FtpProfileRowViewModel _selectedProfile;
    [Reactive] private string _statusMessage;
    [Reactive] private bool _connectMode;

    public string ConfigurationHint => string.IsNullOrWhiteSpace(_configurationPath)
        ? string.Empty
        : $"Profiles: {_configurationPath}";

    public ICommand AddCommand { get; }
    public ICommand DuplicateCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand ConnectCommand { get; }

    public FtpConnectionsDialogViewModel()
    {
        AddCommand = ReactiveCommand.Create(AddProfile);
        DuplicateCommand = ReactiveCommand.Create(DuplicateProfile);
        RemoveCommand = ReactiveCommand.Create(RemoveProfile);
        SaveCommand = ReactiveCommand.CreateFromTask(SaveAsync);
        ConnectCommand = ReactiveCommand.CreateFromTask(ConnectAsync);
    }

    public override void Activate(FtpConnectionsNavigationParameter parameter)
    {
        _configurationPath = parameter.ConfigurationPath;
        ConnectMode = parameter.ConnectMode;
        Profiles.Clear();
        try
        {
            if (File.Exists(_configurationPath))
            {
                foreach (var line in File.ReadAllLines(_configurationPath))
                {
                    if (FtpConnectionProfile.TryParse(line, out var profile))
                    {
                        Profiles.Add(new FtpProfileRowViewModel(
                            profile.Name, profile.Uri.AbsoluteUri, profile.UserName, profile.HostKeyFingerprint));
                    }
                }
            }
            SelectedProfile = Profiles.FirstOrDefault();
            StatusMessage = Profiles.Count == 0
                ? "No saved connections. Choose New connection to create one."
                : $"Loaded {Profiles.Count} saved connection(s).";
            if (!ConnectMode)
            {
                AddProfile();
            }
        }
        catch (Exception exception)
        {
            StatusMessage = $"Unable to load FTP profiles: {exception.Message}";
        }
        this.RaisePropertyChanged(nameof(ConfigurationHint));
    }

    private void AddProfile()
    {
        var name = AllocateName("New connection");
        var profile = new FtpProfileRowViewModel(name, "ftps://example.org/", string.Empty);
        Profiles.Add(profile);
        SelectedProfile = profile;
        StatusMessage = "Edit the new row, then choose Save or Connect.";
    }

    private void DuplicateProfile()
    {
        if (SelectedProfile is null)
        {
            StatusMessage = "Select a connection to duplicate.";
            return;
        }
        var copy = new FtpProfileRowViewModel(
            AllocateName(SelectedProfile.Name + " copy"), SelectedProfile.UriText, SelectedProfile.UserName,
            SelectedProfile.HostKeyFingerprint);
        Profiles.Add(copy);
        SelectedProfile = copy;
    }

    private void RemoveProfile()
    {
        if (SelectedProfile is null)
        {
            StatusMessage = "Select a connection to delete.";
            return;
        }
        var index = Profiles.IndexOf(SelectedProfile);
        Profiles.Remove(SelectedProfile);
        SelectedProfile = Profiles.Count == 0 ? null : Profiles[Math.Min(index, Profiles.Count - 1)];
        StatusMessage = "The connection was removed from the editor. Choose Save to persist the change.";
    }

    private async Task SaveAsync()
    {
        if (TryGetValidatedProfiles(out var profiles))
        {
            await PersistAsync(profiles);
        }
    }

    private async Task ConnectAsync()
    {
        if (SelectedProfile is null)
        {
            StatusMessage = "Select a connection to connect.";
            return;
        }
        if (!TryGetValidatedProfiles(out var profiles))
        {
            return;
        }
        if (!await PersistAsync(profiles))
        {
            return;
        }
        var selected = profiles.First(profile =>
            string.Equals(profile.Name, SelectedProfile.Name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (selected.Uri.Scheme == "sftp" &&
            !FtpConnectionProfile.IsValidHostKeyFingerprint(selected.HostKeyFingerprint))
        {
            StatusMessage = "SFTP connections require a pinned SHA256 host-key fingerprint.";
            return;
        }
        Close(new FtpConnectionsDialogResult(
            selected.Name, selected.Uri, selected.UserName, selected.HostKeyFingerprint));
    }

    private bool TryGetValidatedProfiles(out IReadOnlyList<FtpConnectionProfile> profiles)
    {
        var validated = new List<FtpConnectionProfile>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in Profiles)
        {
            if (!FtpConnectionProfile.TryCreate(
                    row.Name, row.UriText, row.UserName, row.HostKeyFingerprint, out var profile))
            {
                SelectedProfile = row;
                StatusMessage = "Every row needs a unique name, a credential-free ftp://, ftps://, or sftp:// URL, and a valid optional SHA256 host-key fingerprint.";
                profiles = Array.Empty<FtpConnectionProfile>();
                return false;
            }
            if (!names.Add(profile.Name))
            {
                SelectedProfile = row;
                StatusMessage = $"Connection names must be unique: {profile.Name}";
                profiles = Array.Empty<FtpConnectionProfile>();
                return false;
            }
            validated.Add(profile);
        }
        profiles = validated;
        return true;
    }

    private async Task<bool> PersistAsync(IReadOnlyList<FtpConnectionProfile> profiles)
    {
        string temporary = null;
        try
        {
            var directory = Path.GetDirectoryName(_configurationPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }
            temporary = _configurationPath + $".{Guid.NewGuid():N}.tmp";
            var lines = new[] {Header}.Concat(profiles.Select(profile => profile.Serialize()));
            await File.WriteAllLinesAsync(temporary, lines);
            File.Move(temporary, _configurationPath, true);
            StatusMessage = $"Saved {profiles.Count} connection(s). Passwords were not stored.";
            return true;
        }
        catch (Exception exception)
        {
            StatusMessage = $"Unable to save FTP profiles: {exception.Message}";
            return false;
        }
        finally
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(temporary) && File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
            catch
            {
                // Best-effort cleanup; preserve the original save result.
            }
        }
    }

    private string AllocateName(string baseName)
    {
        var name = baseName;
        for (var index = 2; Profiles.Any(profile =>
                 string.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase)); index++)
        {
            name = $"{baseName} {index}";
        }
        return name;
    }
}
