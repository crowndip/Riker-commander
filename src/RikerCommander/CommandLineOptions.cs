using CommandLine;

namespace RikerCommander;

public class CommandLineOptions
{
    [Option('i', "incognito", Required = false, HelpText = "Private mode")]
    public bool IsIncognitoModeEnabled { get; set; }

    [Option("new-instance", Required = false, HelpText = "Allow this process to run beside the primary RikerCommander instance")]
    public bool AllowMultipleInstances { get; set; }

    [Option('p', "path", Required = false, HelpText = "Initial directory")]
    public string InitialDirectory { get; set; }

    [Option("search", Required = false, HelpText = "Open the search panel on startup")]
    public bool OpenSearchOnStartup { get; set; }
}