using System.IO;

namespace RikerCommander.Services.Archives.Interfaces;

public interface IStreamFactory
{
    Stream Create(Stream inputStream);
}