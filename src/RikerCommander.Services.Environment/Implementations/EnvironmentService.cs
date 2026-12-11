using RikerCommander.Services.Environment.Interfaces;
using SysEnv = System.Environment;

namespace RikerCommander.Services.Environment.Implementations;

public class EnvironmentService : IEnvironmentService
{
    public string NewLine => SysEnv.NewLine;

    public bool Is64BitProcess => SysEnv.Is64BitProcess;

    public string GetEnvironmentVariable(string variableName) =>
        SysEnv.GetEnvironmentVariable(variableName);
}