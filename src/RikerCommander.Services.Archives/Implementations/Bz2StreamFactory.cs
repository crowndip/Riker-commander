using System.IO;
using RikerCommander.Services.Archives.Interfaces;
using SharpCompress.Compressors;
using SharpCompress.Compressors.BZip2;

namespace RikerCommander.Services.Archives.Implementations;

public class Bz2StreamFactory : IStreamFactory
{
    public Stream Create(Stream inputStream) =>
        BZip2Stream.Create(inputStream, CompressionMode.Decompress, false);
}