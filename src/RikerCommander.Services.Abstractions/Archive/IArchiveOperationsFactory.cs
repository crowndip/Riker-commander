using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.Enums;
using RikerCommander.Services.Abstractions.Operations;

namespace RikerCommander.Services.Abstractions.Archive;

public interface IArchiveOperationsFactory
{
    IOperation CreatePackOperation(IReadOnlyList<string> nodes, string outputFilePath, ArchiveType archiveType);

    IOperation CreateExtractOperation(string archivePath, string outputDirectory, ArchiveType archiveType);
}