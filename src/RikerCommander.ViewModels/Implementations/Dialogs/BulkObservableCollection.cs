using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Observable collection that can append many items with a single notification, so bound grids do not
/// process thousands of individual Add events on the UI thread.
/// </summary>
public sealed class BulkObservableCollection<T> : ObservableCollection<T>
{
    private const int ResetThreshold = 32;

    public void AddRange(IReadOnlyList<T> items)
    {
        if (items is null || items.Count == 0)
        {
            return;
        }

        if (items.Count < ResetThreshold)
        {
            foreach (var item in items)
            {
                Add(item);
            }

            return;
        }

        CheckReentrancy();
        foreach (var item in items)
        {
            Items.Add(item);
        }

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
