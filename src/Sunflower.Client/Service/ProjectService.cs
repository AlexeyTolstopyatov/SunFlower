//
// CoffeeLake (C) 2026-*
// 
// ProjectService manages Sunflower project files.
// Projects are ZIP archives with a 40-byte binary header
// (matching Sunflower.Kernel.Database.FlowerObjectHeader),
// followed by a variable-length UTF-8 encoded original file name,
// followed by the ZIP archive body.
//
// .flowerproj format:
//   [0..7]   Magic "FLOWERED"        (8 bytes)
//   [8..11]  Format major version    (4 bytes)
//   [12..15] Format minor version    (4 bytes)
//   [16..23] Created timestamp       (8 bytes)
//   [24..31] Modified timestamp      (8 bytes)
//   [32..39] Container size (ZIP)    (8 bytes)
//   [40..41] FileName length         (2 bytes)
//   [42..]   Original file name      (UTF-8)
//   [..]     ZIP archive body
//

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Sunflower.Kernel.Services;

namespace Sunflower.Client.Service;

/// <summary>
///     Represents an opened project state.
/// </summary>
public class ProjectInfo
{
    /// <summary>
    ///     Raw binary path if opened from a binary file, or project file path.
    /// </summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>
    ///     True if this is a .flowerproj project file (not raw binary).
    /// </summary>
    public bool IsProject { get; set; }

    /// <summary>
    ///     Path to the temp working directory for this project.
    /// </summary>
    public string WorkingDirectory { get; set; } = string.Empty;

    /// <summary>
    ///     Whether the project has unsaved changes.
    /// </summary>
    public bool IsDirty { get; set; }

    /// <summary>
    ///     Original binary file path (for projects only).
    /// </summary>
    public string? OriginalBinaryPath { get; set; }

    /// <summary>
    ///     Original binary file name (without directory).
    ///     Stored inside .flowerproj to avoid a punch-method discovery.
    /// </summary>
    public string? OriginalFileName { get; set; }

    /// <summary>
    ///     Attached context sources: role -> file name inside the working directory.
    ///     E.g. { "debug" -> "__src_debug.pdb" }. Persisted inside the .flowerproj.
    /// </summary>
    public Dictionary<string, string> Sources { get; set; } = new();
}

public class ProjectService
{
    /// <summary>
    ///     Matches FlowerObjectHeader layout
    /// </summary>
    private const int HeaderSize = 40;

    private const string SourcesManifestFileName = "__sources.json";

    private static readonly byte[] MagicBytes = "FLOWERED"u8.ToArray();

    private bool _disposed;

    /// <summary>
    ///     Current project info, or null if no project is open.
    /// </summary>
    public ProjectInfo? CurrentProject { get; private set; }

    /// <summary>
    ///     Checks if a file is a Sunflower project.
    ///     Reads first 8 bytes and checks magic.
    /// </summary>
    public bool IsProjectFile(string path)
    {
        if (!File.Exists(path))
            return false;

        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length < HeaderSize)
                return false;

            var header = new byte[8];
            stream.ReadExactly(header, 0, 8);

            return !MagicBytes.Where((t, i) => header[i] != t).Any();
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    ///     Checks if a file is a raw binary (not a project file).
    /// </summary>
    public bool IsRawBinary(string path)
    {
        return File.Exists(path) && !IsProjectFile(path);
    }

    /// <summary>
    ///     Checks if path has .flowerproj extension.
    /// </summary>
    public static bool HasProjectExtension(string path)
    {
        return Path.GetExtension(path).Equals(".flowerproj", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Opens a raw binary file: create a temp project for it.
    ///     The original file name is preserved so it can be stored
    ///     later in the .flowerproj header.
    /// </summary>
    public void OpenRawBinary(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("File not found.", path);

        // Create a unique temp directory for this project
        var tempDir = Path.Combine(AppContext.BaseDirectory, "CacheV1",
            $"{Path.GetFileNameWithoutExtension(path)}_{Guid.NewGuid():N}");

        Directory.CreateDirectory(tempDir);

        // Copy the original binary into the working directory,
        // preserving its original file name
        var originalName = Path.GetFileName(path);
        var binaryInWorkingDir = Path.Combine(tempDir, originalName);
        File.Copy(path, binaryInWorkingDir, true);

        CurrentProject = new ProjectInfo
        {
            FilePath = path,
            IsProject = false,
            WorkingDirectory = tempDir,
            IsDirty = false,
            OriginalBinaryPath = binaryInWorkingDir,
            OriginalFileName = originalName
        };
    }

    /// <summary>
    ///     Opens a [.flowerproj] project file: extract to temp directory.
    ///     Reads the original file name from the header, then finds it
    ///     in the extracted files by exact name match.
    ///     Falls back to heuristic (largest file > 1 KB) for legacy projects.
    /// </summary>
    public ProjectInfo OpenProject(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Project file not found.", path);

        if (!IsProjectFile(path))
            throw new InvalidDataException("File is not a valid project.");

        // Directory names must be unique
        var tempDirectory = Path.Combine(AppContext.BaseDirectory, "CacheV2",
            $"{Path.GetFileNameWithoutExtension(path)}_{Guid.NewGuid():N}");

        Directory.CreateDirectory(tempDirectory);

        using var fileStream = File.OpenRead(path);

        // Read the 40-byte FlowerObjectHeader
        var headerBytes = new byte[HeaderSize];
        fileStream.ReadExactly(headerBytes, 0, HeaderSize);

        // Read the original file name: ushort(length) + UTF-8 string
        var nameLenBytes = new byte[2];
        fileStream.ReadExactly(nameLenBytes, 0, 2);
        var nameLen = BitConverter.ToUInt16(nameLenBytes, 0);

        var originalFileName = nameLen > 0
            ? Encoding.UTF8.GetString(fileStream.ReadExactBytes(nameLen))
            : null;

        // The rest is the ZIP archive
        // Save ZIP to a temp file and extract
        var zipPath = Path.Combine(tempDirectory, "__body.zip");
        using (var zipStream = File.Create(zipPath))
        {
            fileStream.CopyTo(zipStream);
        }

        ZipFile.ExtractToDirectory(zipPath, tempDirectory, true);
        File.Delete(zipPath);

        // Restore attached context sources from the manifest, then drop the
        // transient manifest file so it never shows up in the project explorer.
        var sources = new Dictionary<string, string>();
        var manifestPath = Path.Combine(tempDirectory, SourcesManifestFileName);
        if (File.Exists(manifestPath))
        {
            try
            {
                var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(manifestPath));
                if (dict is not null)
                    foreach (var kv in dict)
                        if (File.Exists(Path.Combine(tempDirectory, kv.Value)))
                            sources[kv.Key] = kv.Value;
            }
            catch
            {
                // Best-effort: a malformed manifest must not block project open.
            }

            try { File.Delete(manifestPath); } catch { /* best-effort */ }
        }

        // Locate the original binary by exact file name from header
        string? originalBinary = null;

        if (originalFileName != null)
        {
            var exactPath = Path.Combine(tempDirectory, originalFileName);
            if (File.Exists(exactPath)) originalBinary = exactPath;
        }

        // Fallback for legacy projects (no file name stored):
        // pick the largest file > 1 KB
        if (originalBinary == null)
        {
            var binaryFiles = Directory.GetFiles(tempDirectory);
            foreach (var f in binaryFiles)
            {
                if (Path.GetExtension(f).Equals(".zip", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (new FileInfo(f).Length > 1024)
                {
                    originalBinary = f;
                    break;
                }
            }

            // Last resort: just use the first file
            originalBinary ??= Directory.GetFiles(tempDirectory).FirstOrDefault();
        }

        CurrentProject = new ProjectInfo
        {
            FilePath = path,
            IsProject = true,
            WorkingDirectory = tempDirectory,
            IsDirty = false,
            OriginalBinaryPath = originalBinary,
            OriginalFileName = originalFileName ?? Path.GetFileName(originalBinary),
            Sources = sources
        };

        return CurrentProject;
    }

    /// <summary>Marks the current project as having unsaved changes.</summary>
    public void MarkDirty()
    {
        if (CurrentProject is not null)
            CurrentProject.IsDirty = true;
    }

    /// <summary>
    ///     Writes a text file into the project working directory.
    /// </summary>
    public async Task WriteTextAsync(string fileName, string content)
    {
        if (CurrentProject == null)
            throw new InvalidOperationException("No project is open.");

        var fullPath = Path.Combine(CurrentProject.WorkingDirectory, fileName);
        await File.WriteAllTextAsync(fullPath, content);
        CurrentProject.IsDirty = true;
    }
    // public async Task WriteBinaryAsAsync(Window windowHost)

    /// <summary>
    ///     Writes binary data into the project working directory.
    /// </summary>
    public async Task WriteBinaryAsync(string fileName, byte[] content)
    {
        if (CurrentProject == null)
            throw new InvalidOperationException("No project is open.");

        var fullPath = Path.Combine(CurrentProject.WorkingDirectory, fileName);
        await File.WriteAllBytesAsync(fullPath, content);
        CurrentProject.IsDirty = true;
    }

    /// <summary>
    ///     Copies an external file into the project working directory.
    ///     Returns the full path of the copied file.
    /// </summary>
    public void AddProjectFile(string sourcePath, string destFileName)
    {
        if (CurrentProject == null)
            throw new InvalidOperationException("No project is open.");

        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Source file not found.", sourcePath);

        if (string.IsNullOrWhiteSpace(destFileName))
            throw new ArgumentException("Destination file name cannot be empty.", nameof(destFileName));

        if (destFileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Destination file name contains invalid characters.", nameof(destFileName));

        var destPath = Path.Combine(CurrentProject.WorkingDirectory, destFileName);
        if (File.Exists(destPath))
            throw new InvalidOperationException($"A file named '{destFileName}' already exists in the project.");

        File.Copy(sourcePath, destPath, false);
        CurrentProject.IsDirty = true;
    }

    /// <summary>
    ///     Copies an external file into the project as a named context source.
    ///     Overwrites any previous source registered under the same role.
    /// </summary>
    public string AttachSource(string role, string externalPath)
    {
        if (CurrentProject == null)
            throw new InvalidOperationException("No project is open.");

        if (string.IsNullOrWhiteSpace(role))
            throw new ArgumentException("Role cannot be empty.", nameof(role));

        if (!File.Exists(externalPath))
            throw new FileNotFoundException("Source file not found.", externalPath);

        var extension = Path.GetExtension(externalPath);
        var fileName = $"__src_{role}{extension}";
        var destPath = Path.Combine(CurrentProject.WorkingDirectory, fileName);

        File.Copy(externalPath, destPath, true); // overwrite a previous source with the same role

        CurrentProject.Sources[role] = fileName;
        CurrentProject.IsDirty = true;
        return destPath;
    }

    /// <summary>
    ///     Copies a project file to an external destination path.
    /// </summary>
    public async Task ExportProjectFileAsync(string fileName, string destinationPath)
    {
        if (CurrentProject == null)
            throw new InvalidOperationException("No project is open.");

        var sourcePath = Path.Combine(CurrentProject.WorkingDirectory, fileName);
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException($"File '{fileName}' not found in the project.", sourcePath);

        await Task.Run(() => File.Copy(sourcePath, destinationPath, true));
    }

    /// <summary>
    ///     Returns true if the given file name (relative to working directory)
    ///     is the original binary.
    /// </summary>
    public bool IsOriginalBinaryFile(string fileName)
    {
        if (CurrentProject == null)
            return false;

        var currentName = Path.GetFileName(CurrentProject.OriginalBinaryPath);
        return string.Equals(currentName, fileName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Deletes a file from the project working directory.
    ///     Throws if attempting to delete the original binary.
    /// </summary>
    public void DeleteProjectFile(string fileName)
    {
        if (CurrentProject == null)
            throw new InvalidOperationException("No project is open.");

        if (IsOriginalBinaryFile(fileName))
            throw new InvalidOperationException(
                $"Cannot delete the original binary file '{fileName}'. " +
                "This file is the primary analysis target.");

        var fullPath = Path.Combine(CurrentProject.WorkingDirectory, fileName);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"File '{fileName}' not found in the project.");

        File.Delete(fullPath);
        CurrentProject.IsDirty = true;
    }

    /// <summary>
    ///     Renames a file in the project working directory.
    ///     If the file is the original binary, updates OriginalFileName
    ///     and OriginalBinaryPath accordingly.
    ///     Returns the new full path of the renamed file.
    /// </summary>
    public string RenameProjectFile(string oldFileName, string newFileName)
    {
        if (CurrentProject == null)
            throw new InvalidOperationException("No project is open.");

        if (string.IsNullOrWhiteSpace(newFileName))
            throw new ArgumentException("New file name cannot be empty.");

        if (newFileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("New file name contains invalid characters.");

        var oldPath = Path.Combine(CurrentProject.WorkingDirectory, oldFileName);
        var newPath = Path.Combine(CurrentProject.WorkingDirectory, newFileName);

        if (!File.Exists(oldPath))
            throw new FileNotFoundException($"File '{oldFileName}' not found in the project.");

        if (File.Exists(newPath))
            throw new InvalidOperationException($"A file named '{newFileName}' already exists.");

        File.Move(oldPath, newPath);

        // If the renamed file is the original binary, update the reference
        if (IsOriginalBinaryFile(oldFileName))
        {
            CurrentProject.OriginalBinaryPath = newPath;
            CurrentProject.OriginalFileName = newFileName;
        }

        CurrentProject.IsDirty = true;
        return newPath;
    }

    /// <summary>
    ///     Resolves a project-relative path into an absolute path inside the working
    ///     directory, rejecting empty, rooted, or directory-escaping paths.
    /// </summary>
    private string ResolveWorkingPath(string relativePath)
    {
        if (CurrentProject == null)
            throw new InvalidOperationException("No project is open.");

        if (string.IsNullOrWhiteSpace(relativePath))
            throw new ArgumentException("Path cannot be empty.", nameof(relativePath));

        if (Path.IsPathRooted(relativePath))
            throw new ArgumentException("Absolute paths are not allowed.", nameof(relativePath));

        var root = Path.GetFullPath(CurrentProject.WorkingDirectory);
        var full = Path.GetFullPath(Path.Combine(root, relativePath));

        if (full != root && !full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Path escapes the project directory.", nameof(relativePath));

        return full;
    }

    /// <summary>Creates a directory (and any missing parents) inside the project.</summary>
    public string CreateProjectDirectory(string relativePath)
    {
        var full = ResolveWorkingPath(relativePath);
        Directory.CreateDirectory(full);
        CurrentProject!.IsDirty = true;
        return full;
    }

    /// <summary>Creates an empty file (and any missing parent directories) inside the project.</summary>
    public string CreateProjectFile(string relativePath)
    {
        var full = ResolveWorkingPath(relativePath);
        if (File.Exists(full) || Directory.Exists(full))
            throw new InvalidOperationException($"'{relativePath}' already exists.");

        var parent = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);

        File.Create(full).Dispose();
        CurrentProject!.IsDirty = true;
        return full;
    }

    /// <summary>
    ///     Deletes a file or directory (recursively) inside the project.
    ///     Refuses to delete the original binary.
    /// </summary>
    public void DeleteProjectEntry(string relativePath)
    {
        var full = ResolveWorkingPath(relativePath);

        if (CurrentProject!.OriginalBinaryPath is not null
            && string.Equals(full, CurrentProject.OriginalBinaryPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Cannot delete the original binary file.");

        if (Directory.Exists(full))
            Directory.Delete(full, true);
        else if (File.Exists(full))
            File.Delete(full);
        else
            throw new FileNotFoundException($"'{relativePath}' not found in the project.", full);

        CurrentProject!.IsDirty = true;
    }

    /// <summary>
    ///     Moves or renames a file or directory inside the project. Returns the new
    ///     absolute path. Updates the original binary reference when it is moved.
    /// </summary>
    public string MoveProjectEntry(string sourceRelativePath, string destinationRelativePath)
    {
        var src = ResolveWorkingPath(sourceRelativePath);
        var dst = ResolveWorkingPath(destinationRelativePath);

        if (string.Equals(src, dst, StringComparison.OrdinalIgnoreCase))
            return dst;

        if (!File.Exists(src) && !Directory.Exists(src))
            throw new FileNotFoundException($"'{sourceRelativePath}' not found in the project.", src);

        if (File.Exists(dst) || Directory.Exists(dst))
            throw new InvalidOperationException($"'{destinationRelativePath}' already exists.");

        var parent = Path.GetDirectoryName(dst);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);

        if (Directory.Exists(src))
            Directory.Move(src, dst);
        else
            File.Move(src, dst);

        if (CurrentProject!.OriginalBinaryPath is not null
            && string.Equals(src, CurrentProject.OriginalBinaryPath, StringComparison.OrdinalIgnoreCase))
        {
            CurrentProject.OriginalBinaryPath = dst;
            CurrentProject.OriginalFileName = Path.GetFileName(dst);
        }

        CurrentProject!.IsDirty = true;
        return dst;
    }

    /// <summary>
    ///     Closes the current project and clean up cache.
    /// </summary>
    public void CloseProject()
    {
        if (CurrentProject?.WorkingDirectory != null && Directory.Exists(CurrentProject.WorkingDirectory))
            try
            {
                Directory.Delete(CurrentProject.WorkingDirectory, true);
            }
            catch
            {
                // Temp files cleanup is best-effort
            }

        CurrentProject = null;
    }

    /// <summary>
    ///     Saves the project to a .flowerproj file. If path is null,
    ///     overwrite the original project file.
    ///     The temporary ZIP file is created in the system temp folder
    ///     (outside the working directory) to avoid file-locking conflicts
    ///     between ZipFile.CreateFromDirectory iterating over working directory
    ///     files and simultaneously writing the ZIP archive into the same folder.
    /// </summary>
    public async Task SaveProjectAsync(string? savePath = null)
    {
        // TODO: File format might be simplified to zip or completely secured (AES/RSA?)

        if (CurrentProject == null)
            throw new InvalidOperationException("No project is open.");

        var outputPath = savePath ?? CurrentProject.FilePath;

        // Create ZIP in the system temp folder, NOT inside WorkingDirectory.
        var tempZipDir = Path.Combine(Path.GetTempPath(), "Sunflower", "SaveTemp");
        Directory.CreateDirectory(tempZipDir);
        var zipPath = Path.Combine(tempZipDir, $"__body_{Guid.NewGuid():N}.zip");

        try
        {
            // Persist the attached sources manifest inside the ZIP body. It is
            // written transiently and removed right after zipping so it never
            // lingers in the live working directory.
            var manifestPath = Path.Combine(CurrentProject.WorkingDirectory, SourcesManifestFileName);
            await File.WriteAllTextAsync(manifestPath, JsonSerializer.Serialize(CurrentProject.Sources));

            ZipFile.CreateFromDirectory(CurrentProject.WorkingDirectory, zipPath);

            if (File.Exists(manifestPath))
                File.Delete(manifestPath);

            var zipBytes = await File.ReadAllBytesAsync(zipPath);

            await using var stream = File.Create(outputPath);
            await using var writer = new BinaryWriter(stream);

            writer.Write(MagicBytes); // 8 bytes

            var now = DateTime.UtcNow;
            var epoch = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var timestamp = (ulong)(now - epoch).TotalSeconds;
            var fmtVer = FlowerCompatibility.GetForAllList()[0].Version;

            writer.Write(fmtVer.Major); // 4 bytes -> version
            writer.Write(fmtVer.Minor); // 4 bytes -> revision
            writer.Write(timestamp); // 8 bytes -> created
            writer.Write(timestamp); // 8 bytes -> modified
            writer.Write((ulong)zipBytes.Length); // 8 bytes -> containerSize

            var fileName = CurrentProject.OriginalFileName ?? string.Empty;
            var fileNameBytes = Encoding.UTF8.GetBytes(fileName);
            writer.Write((ushort)fileNameBytes.Length); // 2 bytes
            writer.Write(fileNameBytes); // bytes...

            writer.Write(zipBytes);

            CurrentProject.IsDirty = false;
            CurrentProject.FilePath = outputPath;
            CurrentProject.IsProject = true;

            if (string.IsNullOrEmpty(Path.GetExtension(outputPath)) ||
                !Path.GetExtension(outputPath).Equals(".flowerproj", StringComparison.OrdinalIgnoreCase))
                CurrentProject.FilePath = outputPath;
        }
        finally
        {
            // Always clean up the temporary ZIP file and the transient manifest.
            if (File.Exists(zipPath))
                try
                {
                    File.Delete(zipPath);
                }
                catch
                {
                    // Best-effort cleanup
                }

            var manifestPath = Path.Combine(CurrentProject.WorkingDirectory, SourcesManifestFileName);
            if (File.Exists(manifestPath))
                try
                {
                    File.Delete(manifestPath);
                }
                catch
                {
                    // Best-effort cleanup
                }
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        CloseProject();
        _disposed = true;
    }
}

internal static class StreamExtensions
{
    /// <summary>
    ///     Reads exactly count bytes from the stream and returns them as a byte array.
    ///     Throws if the stream ends prematurely.
    /// </summary>
    public static byte[] ReadExactBytes(this Stream stream, int count)
    {
        var buffer = new byte[count];
        var offset = 0;
        while (offset < count)
        {
            var read = stream.Read(buffer, offset, count - offset);
            if (read == 0)
                throw new EndOfStreamException(
                    $"Unexpected end of stream @0x{stream.Position} (read {count - offset}/{count})");
            offset += read;
        }

        return buffer;
    }
}