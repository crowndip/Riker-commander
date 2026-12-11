using System;
using System.Text;

namespace RikerCommander.ViewModels.Implementations.Dialogs;

/// <summary>
/// Deterministic Total Commander style destination masks. The mask and the source name are split
/// at their last dot into a name part and an extension part and each pair is combined separately:
/// <c>*</c> inserts the whole source part, <c>?</c> inserts the source character at the same
/// position (or nothing when the source part is shorter) and other characters are literal.
/// A mask without wildcards is a literal name. A wildcard mask without a dot keeps the source
/// extension (<c>x*</c> equals <c>x*.*</c>). Directories have no extension part.
/// </summary>
public static class TransferRenameMask
{
    public static bool HasWildcards(string mask) => mask.AsSpan().IndexOfAny('*', '?') >= 0;

    public static string Apply(string mask, string sourceName, bool isDirectory)
    {
        if (!HasWildcards(mask))
        {
            return mask;
        }

        var (sourceBase, sourceExtension) = Split(sourceName, isDirectory);
        var dot = mask.LastIndexOf('.');
        var maskBase = dot < 0 ? mask : mask[..dot];
        var maskExtension = dot < 0 ? "*" : mask[(dot + 1)..];
        var name = ApplyPart(maskBase, sourceBase);
        var extension = ApplyPart(maskExtension, sourceExtension);
        return extension.Length == 0 ? name : name + "." + extension;
    }

    private static (string Name, string Extension) Split(string name, bool isDirectory)
    {
        var dot = isDirectory ? -1 : name.LastIndexOf('.');
        return dot < 0 ? (name, string.Empty) : (name[..dot], name[(dot + 1)..]);
    }

    private static string ApplyPart(string pattern, string source)
    {
        var result = new StringBuilder();
        for (var index = 0; index < pattern.Length; index++)
        {
            switch (pattern[index])
            {
                case '*':
                    result.Append(source);
                    break;
                case '?':
                    if (index < source.Length)
                    {
                        result.Append(source[index]);
                    }
                    break;
                default:
                    result.Append(pattern[index]);
                    break;
            }
        }

        return result.ToString();
    }
}
