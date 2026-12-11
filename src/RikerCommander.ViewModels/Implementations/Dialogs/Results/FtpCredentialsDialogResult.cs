using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Results;

public sealed class FtpCredentialsDialogResult : DialogResultBase
{
    public string UserName { get; }
    public string Password { get; }

    public FtpCredentialsDialogResult(string userName, string password)
    {
        UserName = userName;
        Password = password;
    }
}