using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.AdvancedSearch;
using RikerCommander.Services.Abstractions.Archive;
using RikerCommander.Services.Abstractions.Databases;
using SharpCompress.Archives.SevenZip;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace RikerCommander.Services.Archives.AdvancedSearch;

public sealed class AdvancedSearchService : IAdvancedSearchService
{
    private const string PreviewRootName = "RikerCommanderSearchPreview";
    private readonly ISqliteDatabaseService _databaseService;
    private readonly IArchiveTypeMapper _archiveTypeMapper;

    public AdvancedSearchService(ISqliteDatabaseService databaseService, IArchiveTypeMapper archiveTypeMapper = null)
    {
        ArgumentNullException.ThrowIfNull(databaseService);
        _databaseService = databaseService;
        _archiveTypeMapper = archiveTypeMapper;
    }

    private static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".rar", ".jar", ".nupkg", ".cbz"
    };

    public Task<AdvancedSearchSummary> SearchAsync(
        AdvancedSearchCriteria criteria,
        Action<AdvancedSearchResult> onResult,
        IProgress<AdvancedSearchProgress> progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        ArgumentNullException.ThrowIfNull(onResult);
        var problem = criteria.Validate();
        if (problem != null)
        {
            throw new ArgumentException(problem, nameof(criteria));
        }

        return Task.Run(() => new SearchRun(criteria, onResult, progress, cancellationToken,
                _databaseService, _archiveTypeMapper).ExecuteAsync(),
            CancellationToken.None);
    }

    public async Task<string> CreateArchiveEntryPreviewAsync(
        string archivePath,
        string entryPath,
        long maxBytes,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(archivePath))
        {
            throw new FileNotFoundException("The archive no longer exists.", archivePath);
        }

        if (!IsSupportedArchive(archivePath))
        {
            throw new InvalidOperationException("The file is not a supported archive.");
        }

        return await Task.Run(() => CreatePreview(archivePath, entryPath, maxBytes, cancellationToken), cancellationToken);
    }

    public void DeletePreview(string previewFilePath)
    {
        if (string.IsNullOrWhiteSpace(previewFilePath))
        {
            return;
        }

        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(previewFilePath));
            var root = Path.Combine(Path.GetTempPath(), PreviewRootName);
            if (directory == null ||
                !string.Equals(Path.GetDirectoryName(directory), root.TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(directory))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(directory, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A locked preview is left for the OS temp cleanup.
        }
    }

    internal static bool IsArchive(string path) => ArchiveExtensions.Contains(Path.GetExtension(path));

    private bool IsSupportedArchive(string path) =>
        _archiveTypeMapper?.GetArchiveTypeFrom(path) is not null || IsArchive(path);

    private static string CreatePreview(string archivePath, string entryPath, long maxBytes, CancellationToken token)
    {
        var directory = Path.Combine(Path.GetTempPath(), PreviewRootName, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            using var stream = new FileStream(archivePath, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan);
            using var owner = OpenReader(archivePath, stream, out var reader);
            while (reader.MoveToNextEntry())
            {
                token.ThrowIfCancellationRequested();
                var entry = reader.Entry;
                if (entry.IsDirectory || !string.Equals(entry.Key, entryPath, StringComparison.Ordinal))
                {
                    continue;
                }

                if (entry.Size > maxBytes)
                {
                    throw new InvalidDataException(
                        $"The entry is {entry.Size} bytes; previews are limited to {maxBytes} bytes.");
                }

                var destination = Path.Combine(directory, SafeFileName(entry.Key));
                using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var source = reader.OpenEntryStream())
                {
                    var buffer = new byte[81920];
                    long written = 0;
                    int count;
                    while ((count = source.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        token.ThrowIfCancellationRequested();
                        written += count;
                        if (written > maxBytes)
                        {
                            throw new InvalidDataException($"The entry exceeds the {maxBytes} byte preview limit.");
                        }

                        output.Write(buffer, 0, count);
                    }
                }

                File.SetAttributes(destination, FileAttributes.ReadOnly);
                return destination;
            }

            throw new FileNotFoundException($"Entry '{entryPath}' was not found in the archive.");
        }
        catch
        {
            try
            {
                Directory.Delete(directory, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }

            throw;
        }
    }

    private static string SafeFileName(string key)
    {
        var name = (key ?? string.Empty).Replace('\\', '/').Split('/').LastOrDefault(s => s.Length > 0) ?? "entry";
        var invalid = Path.GetInvalidFileNameChars();
        name = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).TrimEnd('.', ' ');
        return name.Length == 0 ? "entry" : name;
    }

    private static IDisposable OpenReader(string archivePath, Stream stream, out IReader reader)
    {
        if (Path.GetExtension(archivePath).Equals(".7z", StringComparison.OrdinalIgnoreCase))
        {
            var archive = SevenZipArchive.OpenArchive(stream);
            reader = archive.ExtractAllEntries();
            return new Composite(reader, archive);
        }

        reader = ReaderFactory.OpenReader(stream);
        return reader;
    }

    private sealed class Composite : IDisposable
    {
        private readonly IDisposable[] _items;

        public Composite(params IDisposable[] items) => _items = items;

        public void Dispose()
        {
            foreach (var item in _items)
            {
                item.Dispose();
            }
        }
    }

    private sealed class SearchRun
    {
        private readonly AdvancedSearchCriteria _criteria;
        private readonly Action<AdvancedSearchResult> _onResult;
        private readonly IProgress<AdvancedSearchProgress> _progress;
        private readonly CancellationToken _token;
        private readonly SearchNameMatcher _matcher;
        private readonly ISqliteDatabaseService _databaseService;
        private readonly IArchiveTypeMapper _archiveTypeMapper;
        private readonly AdvancedSearchSummary _summary = new();
        private DateTime _lastProgress = DateTime.MinValue;
        private bool _stop;

        public SearchRun(
            AdvancedSearchCriteria criteria,
            Action<AdvancedSearchResult> onResult,
            IProgress<AdvancedSearchProgress> progress,
            CancellationToken token,
            ISqliteDatabaseService databaseService,
            IArchiveTypeMapper archiveTypeMapper)
        {
            _databaseService = databaseService;
            _archiveTypeMapper = archiveTypeMapper;
            _criteria = criteria;
            _onResult = onResult;
            _progress = progress;
            _token = token;
            _matcher = new SearchNameMatcher(criteria.NameMasks, criteria.NameCaseSensitive);
        }

        public async Task<AdvancedSearchSummary> ExecuteAsync()
        {
            try
            {
                var root = Path.GetFullPath(_criteria.RootDirectory);
                if (!Directory.Exists(root))
                {
                    Issue(AdvancedSearchIssueSeverity.Error, root, "The search directory does not exist.");
                    return _summary;
                }

                if (_criteria.SearchArchives && _criteria.HasAttributeFilter)
                {
                    Issue(AdvancedSearchIssueSeverity.Warning, null,
                        "Attribute filters do not apply to archive entries, so archives were not searched.");
                }

                await WalkAsync(root).ConfigureAwait(false);
                if (_summary.ResultLimitReached)
                {
                    Issue(AdvancedSearchIssueSeverity.Warning, null,
                        $"Stopped after {_criteria.MaxResults} results; refine the filters to see the rest.");
                }
            }
            catch (OperationCanceledException)
            {
                _summary.WasCancelled = true;
            }

            Report(null, true);
            return _summary;
        }

        private async Task WalkAsync(string root)
        {
            var pending = new Stack<(string Path, int Depth)>();
            pending.Push((root, 0));
            var options = new EnumerationOptions
            {
                IgnoreInaccessible = false,
                AttributesToSkip = 0,
                RecurseSubdirectories = false,
                ReturnSpecialDirectories = false
            };

            while (pending.Count > 0 && !_stop)
            {
                _token.ThrowIfCancellationRequested();
                var (directory, depth) = pending.Pop();
                IEnumerator<FileSystemInfo> entries;
                try
                {
                    entries = new DirectoryInfo(directory).EnumerateFileSystemInfos("*", options).GetEnumerator();
                }
                catch (Exception ex) when (IsIo(ex))
                {
                    Issue(AdvancedSearchIssueSeverity.Error, directory, ex.Message);
                    continue;
                }

                using (entries)
                {
                    while (!_stop)
                    {
                        _token.ThrowIfCancellationRequested();
                        FileSystemInfo info;
                        try
                        {
                            if (!entries.MoveNext())
                            {
                                break;
                            }

                            info = entries.Current;
                        }
                        catch (Exception ex) when (IsIo(ex))
                        {
                            Issue(AdvancedSearchIssueSeverity.Error, directory,
                                "Enumeration stopped early: " + ex.Message);
                            break;
                        }

                        await ProcessAsync(info, depth, pending).ConfigureAwait(false);
                    }
                }
            }
        }

        private async Task ProcessAsync(FileSystemInfo info, int depth, Stack<(string Path, int Depth)> pending)
        {
            try
            {
                _summary.ItemsExamined++;
                Report(info.FullName, false);
                var attributes = info.Attributes;
                var isDirectory = (attributes & FileAttributes.Directory) != 0;
                var isReparse = (attributes & FileAttributes.ReparsePoint) != 0;

                if (isDirectory)
                {
                    if (isReparse)
                    {
                        _summary.ReparsePointsSkipped++;
                        Issue(AdvancedSearchIssueSeverity.Info, info.FullName,
                            "Link or reparse-point directory was not entered.");
                    }
                    else if (_criteria.IncludeSubdirectories)
                    {
                        if (depth + 1 > _criteria.MaxDepth)
                        {
                            Issue(AdvancedSearchIssueSeverity.Warning, info.FullName,
                                $"Not searched: deeper than the {_criteria.MaxDepth} level limit.");
                        }
                        else
                        {
                            pending.Push((info.FullName, depth + 1));
                        }
                    }

                    if (_criteria.IncludeDirectories)
                    {
                        MatchDirectory((DirectoryInfo) info);
                    }

                    return;
                }

                await MatchFileAsync((FileInfo) info, isReparse).ConfigureAwait(false);
            }
            catch (Exception ex) when (IsIo(ex) || ex is InvalidDataException)
            {
                Issue(AdvancedSearchIssueSeverity.Error, info.FullName, ex.Message);
            }
        }

        private void MatchDirectory(DirectoryInfo directory)
        {
            if (_criteria.HasContentFilter || _criteria.HasSizeFilter || !_matcher.IsMatch(directory.Name) ||
                !AttributesMatch(directory.Attributes) || !DateMatches(GetDate(directory)))
            {
                return;
            }

            Add(new AdvancedSearchResult(directory.FullName, directory.Parent?.FullName ?? string.Empty,
                directory.Name, null, true, 0, directory.LastWriteTime, directory.Attributes, string.Empty));
        }

        private async Task MatchFileAsync(FileInfo file, bool isReparse)
        {
            var isLink = isReparse && file.LinkTarget != null;
            var matches = _matcher.IsMatch(file.Name) && AttributesMatch(file.Attributes) &&
                          DateMatches(GetDate(file)) && SizeMatches(file.Length);
            var summary = string.Empty;
            if (matches && _criteria.HasContentFilter)
            {
                if (isLink)
                {
                    Issue(AdvancedSearchIssueSeverity.Warning, file.FullName,
                        "Symbolic link content was not searched.");
                    matches = false;
                }
                else if (_criteria.SearchSqliteDatabases && _databaseService.IsSqliteDatabase(file.FullName))
                {
                    await SearchDatabaseAsync(file).ConfigureAwait(false);
                    return;
                }
                else
                {
                    matches = ScanFile(file, out summary);
                }
            }

            if (matches)
            {
                Add(new AdvancedSearchResult(file.FullName, file.DirectoryName ?? string.Empty, file.Name, null,
                    false, file.Length, file.LastWriteTime, file.Attributes, summary));
            }

            if (_criteria.SearchArchives && !_criteria.HasAttributeFilter && !_stop && !isLink &&
                IsSupportedArchive(file.FullName))
            {
                SearchArchive(file);
            }
        }

        private async Task SearchDatabaseAsync(FileInfo file)
        {
            if (file.Length > _criteria.MaxContentBytesPerFile)
            {
                Issue(AdvancedSearchIssueSeverity.Warning, file.FullName,
                    $"SQLite content not searched: database exceeds the {_criteria.MaxContentBytesPerFile} byte limit.");
                return;
            }

            var remaining = _criteria.MaxResults - _summary.Matches;
            var result = await _databaseService.SearchContentAsync(file.FullName, _criteria.ContentText,
                _criteria.ContentCaseSensitive, remaining < int.MaxValue ? remaining + 1 : int.MaxValue, _token)
                .ConfigureAwait(false);
            foreach (var issue in result.Issues)
            {
                Issue(AdvancedSearchIssueSeverity.Error, file.FullName,
                    $"SQLite table '{issue.TableName}' not searched: {issue.Message}");
            }
            foreach (var match in result.Matches)
            {
                _token.ThrowIfCancellationRequested();
                Add(new AdvancedSearchResult(file.FullName, file.DirectoryName ?? string.Empty, file.Name, null,
                    false, file.Length, file.LastWriteTime, file.Attributes,
                    $"{match.ColumnName}: {match.Preview}", match.Table));
                if (_stop)
                {
                    break;
                }
            }
        }

        private bool ScanFile(FileInfo file, out string summary)
        {
            summary = string.Empty;
            try
            {
                using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan);
                var result = ContentScanner.Scan(stream, _criteria.ContentText, _criteria.ContentCaseSensitive,
                    _criteria.MaxContentBytesPerFile, _token, textEncoding: _criteria.ContentEncoding);
                if (result.Truncated && !result.Found)
                {
                    Issue(AdvancedSearchIssueSeverity.Warning, file.FullName,
                        $"Only the first {_criteria.MaxContentBytesPerFile} bytes were searched.");
                }

                summary = result.Summary;
                return result.Found;
            }
            catch (Exception ex) when (IsIo(ex))
            {
                Issue(AdvancedSearchIssueSeverity.Error, file.FullName, "Content not searched: " + ex.Message);
                return false;
            }
        }

        private void SearchArchive(FileInfo file)
        {
            _summary.ArchivesSearched++;
            var totalBytes = 0L;
            var entries = 0;
            var undatedReported = false;
            try
            {
                using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan);
                using var owner = OpenReader(file.FullName, stream, out var reader);
                while (!_stop && reader.MoveToNextEntry())
                {
                    _token.ThrowIfCancellationRequested();
                    if (++entries > _criteria.MaxArchiveEntries)
                    {
                        Issue(AdvancedSearchIssueSeverity.Warning, file.FullName,
                            $"Archive search stopped after {_criteria.MaxArchiveEntries} entries.");
                        break;
                    }

                    _summary.ArchiveEntriesExamined++;
                    _summary.ItemsExamined++;
                    var entry = reader.Entry;
                    var key = entry.Key ?? Path.GetFileNameWithoutExtension(file.Name);
                    var name = key.Replace('\\', '/').TrimEnd('/').Split('/').Last();
                    if (entry.IsDirectory && !_criteria.IncludeDirectories)
                    {
                        continue;
                    }

                    if (!entry.IsDirectory && IsSupportedArchive(key))
                    {
                        _summary.NestedArchivesNotSearched++;
                    }

                    if (!_matcher.IsMatch(name))
                    {
                        continue;
                    }

                    var date = _criteria.DateField switch
                    {
                        AdvancedSearchDateField.Created => entry.CreatedTime,
                        AdvancedSearchDateField.Accessed => entry.LastAccessedTime,
                        _ => entry.LastModifiedTime
                    };
                    if (_criteria.HasDateFilter && date == null && !undatedReported)
                    {
                        undatedReported = true;
                        Issue(AdvancedSearchIssueSeverity.Warning, file.FullName,
                            "Entries without a timestamp cannot match the date filter.");
                    }

                    var size = Math.Max(0, entry.Size);
                    if (!DateMatches(date) || (!entry.IsDirectory && !SizeMatches(size)) ||
                        (entry.IsDirectory && (_criteria.HasContentFilter || _criteria.HasSizeFilter)))
                    {
                        continue;
                    }

                    var summary = string.Empty;
                    if (_criteria.HasContentFilter)
                    {
                        if (entry.Size > _criteria.MaxArchiveEntryBytes)
                        {
                            Issue(AdvancedSearchIssueSeverity.Warning, ArchivePath(file, key),
                                $"Content not searched: entry exceeds the {_criteria.MaxArchiveEntryBytes} byte limit.");
                            continue;
                        }

                        if (totalBytes >= _criteria.MaxArchiveTotalBytes)
                        {
                            Issue(AdvancedSearchIssueSeverity.Warning, file.FullName,
                                $"Archive search stopped after reading {_criteria.MaxArchiveTotalBytes} decompressed bytes.");
                            break;
                        }

                        if (!ScanEntry(reader, file, key, ref totalBytes, out summary))
                        {
                            continue;
                        }
                    }

                    Add(new AdvancedSearchResult(ArchivePath(file, key), file.FullName, name, key,
                        entry.IsDirectory, size, date?.ToLocalTime(), null, summary));
                }
            }
            catch (Exception ex) when (IsEncrypted(ex))
            {
                Issue(AdvancedSearchIssueSeverity.Warning, file.FullName,
                    "Archive not fully searched: it is password-protected (" + ex.Message + ")");
            }
            catch (Exception ex) when (IsArchiveFailure(ex))
            {
                Issue(AdvancedSearchIssueSeverity.Error, file.FullName, "Archive not fully searched: " + ex.Message);
            }
        }

        private bool ScanEntry(IReader reader, FileInfo archive, string key, ref long totalBytes, out string summary)
        {
            summary = string.Empty;
            try
            {
                var budget = Math.Min(_criteria.MaxArchiveEntryBytes, _criteria.MaxArchiveTotalBytes - totalBytes);
                using var stream = reader.OpenEntryStream();
                var result = ContentScanner.Scan(stream, _criteria.ContentText, _criteria.ContentCaseSensitive,
                    budget, _token, textEncoding: _criteria.ContentEncoding);
                totalBytes += result.BytesRead;
                if (result.Truncated && !result.Found)
                {
                    Issue(AdvancedSearchIssueSeverity.Warning, ArchivePath(archive, key),
                        $"Only the first {budget} decompressed bytes were searched.");
                }

                summary = result.Summary;
                return result.Found;
            }
            catch (Exception ex) when (IsArchiveFailure(ex))
            {
                Issue(AdvancedSearchIssueSeverity.Error, ArchivePath(archive, key),
                    "Content not searched (encrypted or unreadable entry): " + ex.Message);
                return false;
            }
        }

        private static string ArchivePath(FileInfo archive, string key) =>
            archive.FullName + "!/" + key.Replace('\\', '/').TrimStart('/');

        private static DateTime GetDate(FileSystemInfo info, AdvancedSearchDateField field) => field switch
        {
            AdvancedSearchDateField.Created => info.CreationTime,
            AdvancedSearchDateField.Accessed => info.LastAccessTime,
            _ => info.LastWriteTime
        };

        private DateTime GetDate(FileSystemInfo info) => GetDate(info, _criteria.DateField);

        private bool AttributesMatch(FileAttributes attributes) =>
            (attributes & _criteria.RequiredAttributes) == _criteria.RequiredAttributes &&
            (attributes & _criteria.ExcludedAttributes) == 0;

        private bool IsSupportedArchive(string path) =>
            _archiveTypeMapper?.GetArchiveTypeFrom(path) is not null || IsArchive(path);

        private bool SizeMatches(long size) =>
            size >= (_criteria.MinSizeBytes ?? 0) && size <= (_criteria.MaxSizeBytes ?? long.MaxValue);

        private bool DateMatches(DateTime? value)
        {
            if (!_criteria.HasDateFilter)
            {
                return true;
            }

            if (value == null)
            {
                return false;
            }

            var local = value.Value.Kind == DateTimeKind.Utc ? value.Value.ToLocalTime() : value.Value;
            return local >= (_criteria.DateFrom ?? DateTime.MinValue) &&
                   local <= (_criteria.DateTo ?? DateTime.MaxValue);
        }

        private void Add(AdvancedSearchResult result)
        {
            if (_summary.Matches >= _criteria.MaxResults)
            {
                _summary.ResultLimitReached = true;
                _stop = true;
                return;
            }

            _summary.Matches++;
            _onResult(result);
        }

        private void Issue(AdvancedSearchIssueSeverity severity, string path, string message)
        {
            if (_summary.Issues.Count < AdvancedSearchSummary.MaxRecordedIssues)
            {
                _summary.Issues.Add(new AdvancedSearchIssue(severity, path, message));
            }
            else
            {
                _summary.IssuesNotRecorded++;
            }
        }

        private void Report(string path, bool force)
        {
            if (_progress == null)
            {
                return;
            }

            var now = DateTime.UtcNow;
            if (!force && (now - _lastProgress).TotalMilliseconds < 100)
            {
                return;
            }

            _lastProgress = now;
            _progress.Report(new AdvancedSearchProgress(path, _summary.ItemsExamined, _summary.Matches));
        }

        private static bool IsIo(Exception ex) =>
            ex is IOException or UnauthorizedAccessException or System.Security.SecurityException
                or PathTooLongException;

        private static bool IsEncrypted(Exception ex) =>
            ex is SharpCompress.Common.CryptographicException or System.Security.Cryptography.CryptographicException;

        // Any failure of the archive library or a malformed archive affects only that archive, never the whole search.
        private static bool IsArchiveFailure(Exception ex) =>
            IsIo(ex) || IsEncrypted(ex) || ex is SharpCompressException or InvalidDataException
                or InvalidOperationException or NotSupportedException or ArgumentException or IndexOutOfRangeException
                or OverflowException or NullReferenceException;
    }
}
