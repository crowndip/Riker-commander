using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Specifications;

namespace RikerCommander.Services.Abstractions;

public interface IFileService
{
    IReadOnlyList<FileModel> GetFiles(string directory, ISpecification<FileModel> specification = null);

    IReadOnlyList<FileModel> GetFiles(IEnumerable<string> files);

    FileModel GetFile(string file);

    bool CheckIfExists(string file);

    Task<bool> CopyAsync(
        string source,
        string destination,
        CancellationToken cancellationToken,
        bool overwrite = false,
        IProgress<double> progress = null);

    bool Remove(string file);

    bool Rename(string filePath, string newName);

    Task WriteTextAsync(string filePath, string text);

    Task WriteBytesAsync(string filePath, byte[] bytes);

    void CreateFile(string filePath);

    Stream OpenRead(string filePath);

    Stream OpenWrite(string filePath);
}