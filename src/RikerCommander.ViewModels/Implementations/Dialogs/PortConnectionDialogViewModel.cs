using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Input;
using RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;
using RikerCommander.ViewModels.Implementations.Dialogs.Results;
using RikerCommander.ViewModels.Implementations.Menu;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Server/client workflow corresponding to Total Commander's PORT connection dialog.
/// It preserves the two-PC interaction model but replaces unsupported parallel-port
/// hardware access with a sandboxed authenticated TCP transport.
/// </summary>
public sealed partial class PortConnectionDialogViewModel :
    ParameterizedDialogViewModelBase<PortConnectionDialogResult, PortConnectionNavigationParameter>
{
    [Reactive] private string _shareDirectory;
    [Reactive] private string _listenPort = PortConnectionProtocol.DefaultPort.ToString();
    [Reactive] private string _serverAccessCode = PortConnectionProtocol.GenerateAccessCode();
    [Reactive] private string _remoteHost = Environment.MachineName;
    [Reactive] private string _remotePort = PortConnectionProtocol.DefaultPort.ToString();
    [Reactive] private string _clientAccessCode;
    [Reactive] private string _serverStatus;
    [Reactive] private string _clientStatus;
    [Reactive] private bool _isBusy;
    [Reactive] private bool _isServerRunning;

    public ICommand GenerateAccessCodeCommand { get; }
    public ICommand StartServerCommand { get; }
    public ICommand StopServerCommand { get; }
    public ICommand ConnectCommand { get; }

    public PortConnectionDialogViewModel()
    {
        GenerateAccessCodeCommand = ReactiveCommand.Create(GenerateAccessCode);
        StartServerCommand = ReactiveCommand.CreateFromTask(StartServerAsync);
        StopServerCommand = ReactiveCommand.CreateFromTask(StopServerAsync);
        ConnectCommand = ReactiveCommand.CreateFromTask(ConnectAsync);
    }

    public override void Activate(PortConnectionNavigationParameter parameter)
    {
        ShareDirectory = Directory.Exists(parameter?.InitialDirectory)
            ? Path.GetFullPath(parameter.InitialDirectory)
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        IsServerRunning = PortConnectionHost.IsRunning;
        if (IsServerRunning)
        {
            ShareDirectory = PortConnectionHost.RootDirectory;
            ListenPort = PortConnectionHost.Port.ToString();
            ServerAccessCode = PortConnectionHost.AccessCode;
            ServerStatus = $"A PORT server is running on TCP port {PortConnectionHost.Port}. " +
                           "Its access code is held only in this application session.";
        }
        else
        {
            ServerStatus = "Choose a directory and start the server on one computer. " +
                           "Keep Riker Commander running while the client is connected.";
        }
        ClientStatus = "On the other computer, enter the server name/IP, port and one-time access code.";
    }

    private void GenerateAccessCode()
    {
        ServerAccessCode = PortConnectionProtocol.GenerateAccessCode();
        ServerStatus = "Generated a new session-only access code.";
    }

    private async Task StartServerAsync()
    {
        IsBusy = true;
        try
        {
            if (!Directory.Exists(ShareDirectory))
            {
                throw new DirectoryNotFoundException("Choose an existing directory to share.");
            }
            if (!TryParsePort(ListenPort, out var port))
            {
                throw new InvalidDataException("Enter a TCP port from 1 through 65535.");
            }
            if (!PortConnectionProtocol.IsValidAccessCode(ServerAccessCode))
            {
                throw new InvalidDataException("Generate or enter an access code with 12-128 letters, digits, '-' or '_'.");
            }

            var server = await PortConnectionHost.StartAsync(ShareDirectory, port, ServerAccessCode);
            ListenPort = server.Port.ToString();
            IsServerRunning = true;
            ServerStatus = $"Server ready: {Environment.MachineName}:{server.Port}. " +
                           "Give the displayed access code to the client through a separate trusted channel. " +
                           "Closing this dialog leaves the server running; reopen it to stop the server.";
        }
        catch (SocketException exception)
        {
            ServerStatus = $"Unable to listen on this port: {exception.Message}";
            IsServerRunning = PortConnectionHost.IsRunning;
        }
        catch (Exception exception)
        {
            ServerStatus = exception.Message;
            IsServerRunning = PortConnectionHost.IsRunning;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task StopServerAsync()
    {
        IsBusy = true;
        try
        {
            await PortConnectionHost.StopAsync();
            IsServerRunning = false;
            ServerStatus = "The PORT server was stopped and the shared directory is no longer exposed.";
        }
        catch (Exception exception)
        {
            ServerStatus = $"Unable to stop the PORT server: {exception.Message}";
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
            if (!TryParsePort(RemotePort, out var port))
            {
                throw new InvalidDataException("Enter a TCP port from 1 through 65535.");
            }
            if (!PortConnectionProtocol.IsValidAccessCode(ClientAccessCode))
            {
                throw new InvalidDataException("Enter the session access code shown on the server computer.");
            }

            var uri = PortConnectionProtocol.CreateUri(RemoteHost, port);
            ClientStatus = $"Connecting to {uri.Host}:{uri.Port}…";
            await PortRemoteClient.TestConnectionAsync(uri, ClientAccessCode);
            Close(new PortConnectionDialogResult(uri, ClientAccessCode));
        }
        catch (Exception exception)
        {
            ClientStatus = $"Unable to connect: {exception.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static bool TryParsePort(string value, out int port) =>
        int.TryParse(value, out port) && port is >= 1 and <= 65535;
}
