using System;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using RikerCommander.ViewModels.Implementations;

namespace RikerCommander.Views;

public class ViewLocator : IDataTemplate
{
    public Control Build(object data)
    {
        if (data is null)
        {
            throw new ArgumentNullException(nameof(data));
        }

        var fullName = data.GetType().FullName;
        if (fullName is null)
        {
            throw new InvalidOperationException("Full name for type was not found");
        }

        var name = fullName
            .Replace("ViewModel", "View")
            .Replace("RikerCommander", "RikerCommander.ViewModels");

        var type = Type.GetType(name);
        if (type is null)
        {
            throw new InvalidOperationException($"Type {name} was not found");
        }

        return (Control) Activator.CreateInstance(type);
    }

    public bool Match(object data) => data is ViewModelBase;
}