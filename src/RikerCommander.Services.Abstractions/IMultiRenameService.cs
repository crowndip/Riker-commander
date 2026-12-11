using System.Collections.Generic;
using RikerCommander.Services.Abstractions.Models.MultiRename;

namespace RikerCommander.Services.Abstractions;

public interface IMultiRenameService
{
    bool CanUndo { get; }

    IReadOnlyList<MultiRenamePreview> BuildPreview(
        IReadOnlyList<MultiRenameItem> items,
        MultiRenameRule rule);

    void Revalidate(IReadOnlyList<MultiRenamePreview> previews);

    MultiRenameResult Apply(IReadOnlyList<MultiRenamePreview> previews);

    MultiRenameResult UndoLast();
}
