using System.Collections.Generic;
using System.Threading.Tasks;

namespace RikerCommander.Services.Abstractions;

public interface IEmailComposerService
{
    Task<bool> ComposeWithAttachmentsAsync(IReadOnlyCollection<string> attachmentPaths);
}
