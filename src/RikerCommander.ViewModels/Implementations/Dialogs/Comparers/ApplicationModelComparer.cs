using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models;

namespace RikerCommander.ViewModels.Implementations.Dialogs.Comparers;

public class ApplicationModelComparer : IEqualityComparer<ApplicationModel>
{
    public bool Equals(ApplicationModel x, ApplicationModel y) =>
        x?.DisplayName == y?.DisplayName;

    public int GetHashCode(ApplicationModel model) => model.DisplayName.GetHashCode();
}