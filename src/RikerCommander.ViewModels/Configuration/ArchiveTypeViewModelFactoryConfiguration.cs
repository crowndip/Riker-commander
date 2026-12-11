using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.Enums;

namespace RikerCommander.ViewModels.Configuration;

public class ArchiveTypeViewModelFactoryConfiguration
{
    public Dictionary<ArchiveType, string> SingleFileArchiveTypes { get; set; }

    public Dictionary<ArchiveType, string> MultipleFilesArchiveTypes { get; set; }
}