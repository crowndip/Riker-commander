using System.Collections.Generic;
using RikerCommander.Services.Abstractions.AdvancedSearch;
using RikerCommander.ViewModels.Services;

namespace RikerCommander.ViewModels.Implementations.Dialogs.NavigationParameters;

public sealed class FindFilesNavigationParameter : NavigationParameterBase
{
    public FindFilesNavigationParameter(string startDirectory, FindFilesState state = null)
    {
        StartDirectory = startDirectory;
        State = state ?? new FindFilesState();
    }

    /// <summary>Directory of the source pane captured when the dialog was requested.</summary>
    public string StartDirectory { get; }

    /// <summary>Shared snapshot so the dialog can be reopened with its results after viewing a file.</summary>
    public FindFilesState State { get; }
}

public sealed class FindFilesState
{
    public bool HasValue { get; set; }

    public string RootDirectory { get; set; }

    public string NameMasks { get; set; }

    public bool NameCaseSensitive { get; set; }

    public bool IncludeSubdirectories { get; set; }

    public bool IncludeDirectories { get; set; }

    public bool SearchArchives { get; set; }

    public bool SearchSqliteDatabases { get; set; }

    public string ContentText { get; set; }

    public bool ContentCaseSensitive { get; set; }

    public AdvancedSearchTextEncoding ContentEncoding { get; set; } = AdvancedSearchTextEncoding.AutoDetect;

    public string MinSize { get; set; }

    public string MaxSize { get; set; }

    public SizeUnit MinSizeUnit { get; set; }

    public SizeUnit MaxSizeUnit { get; set; }

    public string DateFrom { get; set; }

    public string DateTo { get; set; }

    public int DateFieldIndex { get; set; }

    public AttributeChoice ReadOnly { get; set; }

    public AttributeChoice Hidden { get; set; }

    public AttributeChoice System { get; set; }

    public AttributeChoice Archive { get; set; }

    public List<FindFilesResultItem> Results { get; } = new();

    public List<string> Issues { get; } = new();

    public string StatusMessage { get; set; }
}
