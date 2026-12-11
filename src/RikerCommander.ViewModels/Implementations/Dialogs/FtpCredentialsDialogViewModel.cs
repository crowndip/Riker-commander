using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using ReactiveUI.Binding.Reactive;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Session-only credential prompt used by managed FTP, explicit-FTPS, and SFTP transfers.
/// </summary>
public sealed partial class FtpCredentialsDialogViewModel :
    ParameterizedDialogViewModelBase<FtpCredentialsDialogResult, FtpCredentialsNavigationParameter>
{
    [Reactive] private string _server;

    [Reactive] private string _userName;

    [Reactive] private string _password;

    public ICommand ConnectCommand { get; }

    public FtpCredentialsDialogViewModel()
    {
        var canConnect = this.WhenAnyValue(x => x.UserName, value => !string.IsNullOrWhiteSpace(value));
        ConnectCommand = ReactiveCommand.Create(
            () => Close(new FtpCredentialsDialogResult(UserName.Trim(), Password ?? string.Empty)),
            canConnect);
    }

    public override void Activate(FtpCredentialsNavigationParameter parameter)
    {
        Server = parameter.Server;
        UserName = parameter.InitialUserName;
        Password = string.Empty;
    }
}