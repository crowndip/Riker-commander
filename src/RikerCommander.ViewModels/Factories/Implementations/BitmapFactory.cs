using Avalonia.Media;
using Avalonia.Media.Imaging;
using RikerCommander.ViewModels.Factories.Interfaces;

namespace RikerCommander.ViewModels.Factories.Implementations;

public class BitmapFactory : IBitmapFactory
{
    public IImage Create(string filePath) => new Bitmap(filePath);
}