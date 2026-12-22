using System;
using RikerCommander.Services.Abstractions;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Archives.Implementations;
using RikerCommander.Services.Archives.Interfaces;
using SharpCompress.Common;
using SharpCompress.Writers;
using ArchiveType = RikerCommander.Services.Abstractions.Models.Enums.ArchiveType;
using InternalArchiveType = SharpCompress.Common.ArchiveType;

namespace RikerCommander.Services.Archives;

public class ArchiveProcessorFactory : IArchiveProcessorFactory
{
    private readonly IFileService _fileService;
    private readonly IDirectoryService _directoryService;
    private readonly IFileNameGenerationService _fileNameGenerationService;
    private readonly IPathService _pathService;

    public ArchiveProcessorFactory(
        IFileService fileService,
        IDirectoryService directoryService,
        IFileNameGenerationService fileNameGenerationService,
        IPathService pathService)
    {
        _fileService = fileService;
        _directoryService = directoryService;
        _fileNameGenerationService = fileNameGenerationService;
        _pathService = pathService;
    }

    public IArchiveReader CreateReader(ArchiveType archiveType, string password = null)
    {
        switch (archiveType)
        {
            case ArchiveType.Zip:
            case ArchiveType.Tar:
            case ArchiveType.TarGz:
            case ArchiveType.TarBz2:
            case ArchiveType.TarXz:
            case ArchiveType.TarLz:
            case ArchiveType.Gz:
            case ArchiveType.SevenZip:
            case ArchiveType.Rar:
                return CreateDefaultArchiveReader(password);
            case ArchiveType.Xz:
                return SingleFileZipArchiveReader(new XzStreamFactory());
            case ArchiveType.Lz:
                return SingleFileZipArchiveReader(new LzipStreamFactory());
            case ArchiveType.Bz2:
                return SingleFileZipArchiveReader(new Bz2StreamFactory());
            default:
                throw new ArgumentOutOfRangeException(nameof(archiveType), archiveType, null);
        }
    }

    public IArchiveWriter CreateWriter(ArchiveType archiveType, int compressionLevel = 5)
    {
        if (compressionLevel is < 0 or > 9)
        {
            throw new ArgumentOutOfRangeException(nameof(compressionLevel));
        }

        return archiveType switch
        {
            ArchiveType.Tar => CreateArchiveWriter(InternalArchiveType.Tar, CompressionType.None, compressionLevel),
            ArchiveType.Zip => CreateArchiveWriter(InternalArchiveType.Zip, CompressionType.Deflate, compressionLevel),
            ArchiveType.TarGz => CreateArchiveWriter(InternalArchiveType.Tar, CompressionType.GZip, compressionLevel),
            ArchiveType.Gz => CreateArchiveWriter(InternalArchiveType.GZip, CompressionType.GZip, compressionLevel),
            ArchiveType.TarBz2 => CreateArchiveWriter(InternalArchiveType.Tar, CompressionType.BZip2, compressionLevel),
            ArchiveType.TarXz => CreateArchiveWriter(InternalArchiveType.Tar, CompressionType.Xz, compressionLevel),
            ArchiveType.TarLz => CreateArchiveWriter(InternalArchiveType.Tar, CompressionType.LZip, compressionLevel),
            _ => throw new ArgumentOutOfRangeException(nameof(archiveType), archiveType, null)
        };
    }

    private IArchiveReader CreateDefaultArchiveReader(string password = null) =>
        new ArchiveReader(_fileService, password: password);

    private IArchiveReader SingleFileZipArchiveReader(IStreamFactory streamFactory) =>
        new SingleFileZipArchiveReader(_fileService, _fileNameGenerationService, _pathService, streamFactory);

    private IArchiveWriter CreateArchiveWriter(
        InternalArchiveType archiveType, CompressionType compressionType, int compressionLevel)
    {
        var options = new WriterOptions(compressionType);
        if (compressionType is CompressionType.Deflate or CompressionType.GZip)
        {
            options.CompressionLevel = compressionLevel;
        }

        return new ArchiveWriter(_fileService, _pathService, _directoryService, archiveType, options);
    }
}