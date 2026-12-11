using RikerCommander.Services.Linux.Interfaces;

namespace RikerCommander.Services.Linux.Implementations;

public class ShellCommandWrappingService : IShellCommandWrappingService
{
    public (string, string) WrapWithNohup(string command, string arguments) =>
        ("bash", $"-c \"nohup {command} {arguments} >/dev/null 2>&1\"");
}