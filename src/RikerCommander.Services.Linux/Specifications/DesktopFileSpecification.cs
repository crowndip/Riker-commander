using RikerCommander.Services.Abstractions.Models;
using RikerCommander.Services.Abstractions.Specifications;

namespace RikerCommander.Services.Linux.Specifications;

public class DesktopFileSpecification : ISpecification<FileModel>
{
    private const string DesktopFileExtension = "desktop";

    public bool IsSatisfiedBy(FileModel fileModel) => fileModel.Extension == DesktopFileExtension;
}