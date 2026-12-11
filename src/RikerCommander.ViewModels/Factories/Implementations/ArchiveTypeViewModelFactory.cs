using System.Collections.Generic;
using System.Linq;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.ViewModels.Configuration;
using RikerCommander.ViewModels.Factories.Interfaces;
using RikerCommander.ViewModels.Implementations.Dialogs.Archives;

namespace RikerCommander.ViewModels.Factories.Implementations;

public class ArchiveTypeViewModelFactory : IArchiveTypeViewModelFactory
{
    private readonly ArchiveTypeViewModelFactoryConfiguration _configuration;

    public ArchiveTypeViewModelFactory(
        ArchiveTypeViewModelFactoryConfiguration configuration)
    {
        _configuration = configuration;
    }

    public IReadOnlyList<ArchiveTypeViewModel> CreateForSingleFile() =>
        _configuration
            .SingleFileArchiveTypes
            .Select(CreateFrom)
            .ToArray();

    public IReadOnlyList<ArchiveTypeViewModel> CreateForMultipleFiles() =>
        _configuration
            .MultipleFilesArchiveTypes
            .Select(CreateFrom)
            .ToArray();

    private static ArchiveTypeViewModel CreateFrom(KeyValuePair<ArchiveType, string> kvp) =>
        new(kvp.Key, kvp.Value);
}