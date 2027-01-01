namespace TerrainEditor.App;

/// <summary>
/// Writing a file the app keeps (settings, servers): to a temporary file next to it, then moved over
/// it, so a crash or a power cut halfway leaves the old file whole, never a cut one. With a Unix mode,
/// the file has it from the start (no moment where others can read what it holds).
/// </summary>
public static class SafeFile
{
    /// <summary>
    /// The names Windows keeps for devices, which no file may have, with any extension (the superscript digits
    /// count as digits there too, and the console's input and output have their own).
    /// </summary>
    private static readonly string[] DeviceNames =
    [
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
    ];

    /// <summary>
    /// Whether a file name (with or without an extension) is one of Windows' device names (CON, NUL, CONIN$, COM1…,
    /// COM¹…), which no file may have there.
    /// </summary>
    public static bool IsDeviceName(string name) => DeviceNames.Contains(name.Split('.')[0], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Writes the text (UTF-8) through a temporary file of its own next to it (path.&lt;random&gt;.tmp, so two writers of
    /// the same file never take each other's), flushed to disk before the move; makes the folder if needed. The
    /// temporary file is deleted when anything fails.
    /// </summary>
    /// <param name="path">The file to write.</param>
    /// <param name="text">Its new contents.</param>
    /// <param name="mode">The Unix permissions it is created with; ignored on Windows.</param>
    /// <param name="overwrite">Whether a file there already is replaced. When not, it is left as it is and the write
    /// fails (IOException): the move is what tells, so a file put there meanwhile is never replaced.</param>
    public static void WriteAllText(string path, string text, UnixFileMode? mode = null, bool overwrite = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (mode is { } m && !OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = m;
        }
        try
        {
            using (var stream = new FileStream(temp, options))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(text);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }
            Move(temp, path, overwrite);
        }
        catch
        {
            // Not written, or refused (a file put there meanwhile, locked, or read-only on Windows): the temporary
            // copy, which may hold a saved password, is not left behind; the failure goes on to the caller.
            File.Delete(temp);
            throw;
        }
    }

    /// <summary>
    /// Writes a file and its companion as one pair: both written to temporary files first, then moved over the old
    /// pair. When either move fails, the old pair is put back, so the two never come from different saves. A null
    /// companion removes the old one.
    /// </summary>
    /// <param name="path">The file to write.</param>
    /// <param name="bytes">Its new contents.</param>
    /// <param name="companionPath">The file kept beside it.</param>
    /// <param name="companionBytes">The companion's new contents, or null for none.</param>
    public static void WritePair(string path, byte[] bytes, string companionPath, byte[]? companionBytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string id = Guid.NewGuid().ToString("N");
        string temp = $"{path}.{id}.tmp";
        string companionTemp = $"{companionPath}.{id}.tmp";
        string backup = $"{path}.{id}.bak";
        string companionBackup = $"{companionPath}.{id}.bak";
        bool keepBackups = false;
        try
        {
            WriteFlushed(temp, bytes);
            if (companionBytes != null)
            {
                WriteFlushed(companionTemp, companionBytes);
            }
            if (File.Exists(path))
            {
                File.Copy(path, backup);
            }
            if (File.Exists(companionPath))
            {
                File.Copy(companionPath, companionBackup);
            }
            try
            {
                Move(temp, path, overwrite: true);
                if (companionBytes != null)
                {
                    Move(companionTemp, companionPath, overwrite: true);
                }
                else
                {
                    File.Delete(companionPath);
                }
            }
            catch
            {
                // Both put back, whichever fails: a backup is kept while either could not be.
                bool main = PutBack(path, backup);
                bool companion = PutBack(companionPath, companionBackup);
                keepBackups = !main || !companion;
                throw;
            }
        }
        finally
        {
            File.Delete(temp);
            File.Delete(companionTemp);
            if (!keepBackups)
            {
                File.Delete(backup);
                File.Delete(companionBackup);
            }
        }
    }

    /// <summary>
    /// Writes a large file as it is made, through a temporary one next to it, moved over the old one once it is whole; the
    /// temporary one is deleted when anything fails.
    /// </summary>
    /// <param name="path">The file to write.</param>
    /// <param name="write">Writes its contents.</param>
    public static void Write(string path, Action<Stream> write)
    {
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 16))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private static void WriteFlushed(string path, byte[] bytes)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
    }

    /// <summary>
    /// Puts a file back as it was before a failed pair write: its copy over it, or removed when it was not there.
    /// False, and said in the log, when that fails too; the copy is then left beside it.
    /// </summary>
    private static bool PutBack(string path, string backup)
    {
        try
        {
            if (File.Exists(backup))
            {
                File.Copy(backup, path, overwrite: true);
            }
            else if (File.Exists(path))
            {
                File.Delete(path);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Caught(ex, $"putting {Path.GetFileName(path)} back after a failed save");
            return false;
        }
    }

    /// <summary>Windows' "the process cannot access the file because it is being used by another process".</summary>
    private const int SharingViolation = unchecked((int)0x80070020);

    /// <summary>Windows' "the process cannot access the file because another process has locked a portion of the file".</summary>
    private const int LockViolation = unchecked((int)0x80070021);

    /// <summary>
    /// Moves the written file over the old one. On Windows the move can be refused for a moment while another program
    /// holds the old file (an antivirus scanning it, another writer replacing it at the same time): it is tried again,
    /// up to ten times over half a second. The refusals are said in one line once the move goes through; when it never
    /// does, the last refusal goes on to the caller (who says it). Not when the file must not be replaced (a file there
    /// is the answer), and not on the other systems, where the move takes the file over at once.
    /// </summary>
    private static void Move(string temp, string path, bool overwrite)
    {
        Exception? refused = null;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temp, path, overwrite);
                if (refused != null)
                {
                    Log.CaughtBrief(refused, $"moving a written file over the old one (held by another program; went through at try {attempt})");
                }
                return;
            }
            catch (Exception ex) when (overwrite && attempt < 10 && OperatingSystem.IsWindows() && RefusedForNow(ex))
            {
                refused = ex;
                Thread.Sleep(10 * attempt);
            }
        }
    }

    /// <summary>Whether Windows refused the move because another program holds the old file right now.</summary>
    private static bool RefusedForNow(Exception ex) => ex is UnauthorizedAccessException || (ex is IOException && ex.HResult is SharingViolation or LockViolation);
}
