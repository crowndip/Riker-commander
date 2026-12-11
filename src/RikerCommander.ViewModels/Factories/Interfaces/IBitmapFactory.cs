using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace RikerCommander.ViewModels.Factories.Interfaces;

public interface IBitmapFactory
{
    IImage Create(string filePath);
}