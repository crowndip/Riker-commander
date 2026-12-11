using System.IO;
using RikerCommander.Services.Archives.Interfaces;
using SharpCompress.Compressors;
using SharpCompress.Compressors.LZMA;

namespace RikerCommander.Services.Archives.Implementations;

public class LzipStreamFactory : IStreamFactory
{
    public Stream Create(Stream inputStream) =>
        LZipStream.Create(inputStream, CompressionMode.Decompress, false);
}