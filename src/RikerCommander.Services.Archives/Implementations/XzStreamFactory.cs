using System.IO;
using RikerCommander.Services.Archives.Interfaces;
using SharpCompress.Compressors.Xz;

namespace RikerCommander.Services.Archives.Implementations;

public class XzStreamFactory : IStreamFactory
{
    public Stream Create(Stream inputStream) => new XZStream(inputStream);
}