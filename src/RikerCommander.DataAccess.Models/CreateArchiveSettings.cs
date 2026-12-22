namespace RikerCommander.DataAccess.Models;

public class CreateArchiveSettings
{
    public static CreateArchiveSettings Empty => new();

    public int ArchiveType { get; set; }

    public int CompressionLevel { get; set; } = 5;
}