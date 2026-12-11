using System;
using System.Linq;
using RikerCommander.Services.Windows.Interfaces;

namespace RikerCommander.Services.Windows;

public class WindowsTrashCanNodeNameGenerator : IWindowsTrashCanNodeNameGenerator
{
    private const string FileNameChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    private const int FileNameLength = 6;

    private readonly Random _random;

    public WindowsTrashCanNodeNameGenerator()
    {
        _random = new Random();
    }

    public string Generate() =>
        new(
            Enumerable
                .Repeat(FileNameChars, FileNameLength)
                .Select(s => s[_random.Next(s.Length)])
                .ToArray()
        );
}