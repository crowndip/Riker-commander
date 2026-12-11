using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace RikerCommander.ViewModels.Services.Interfaces.Models;

public class ImageModel
{
    public IImage Bitmap { get; }

    public ImageModel(IImage bitmap)
    {
        Bitmap = bitmap;
    }
}