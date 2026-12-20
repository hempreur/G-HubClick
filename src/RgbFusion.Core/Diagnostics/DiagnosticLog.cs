using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RgbFusion.Core.Diagnostics;

public enum LogLevel
{
    Info,
    Avertissement,
    Erreur,
}

public sealed record LogEntry(DateTime Time, LogLevel Level, string Source, string Message)
{
    public override string ToString() => $"{Time:yyyy-MM-dd HH:mm:ss.fff} [{Level}] {Source} : {Message}";
}

/// <summary>Journal de diagnostic en mémoire (tampon circulaire) avec copie facultative dans un fichier.</summary>
public sealed class DiagnosticLog
{
    private readonly object _lock = new();
    private readonly LinkedList<LogEntry> _entries = new();
    private readonly int _capacity;
    private string? _filePath;

    public DiagnosticLog(int capacity = 2000) => _capacity = capacity;

    public event Action<LogEntry>? EntryAdded;

    /// <summary>Active l'écriture du journal dans un fichier (le fichier est limité à 1 Mo).</summary>
    public void EnableFile(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (File.Exists(path) && new FileInfo(path).Length > 1_000_000)
                File.Move(path, path + ".ancien", overwrite: true);
            _filePath = path;
        }
        catch (Exception)
        {
            _filePath = null;
        }
    }

    public void Info(string source, string message) => Add(LogLevel.Info, source, message);
    public void Warning(string source, string message) => Add(LogLevel.Avertissement, source, message);
    public void Error(string source, string message) => Add(LogLevel.Erreur, source, message);

    public void Add(LogLevel level, string source, string message)
    {
        var e = new LogEntry(DateTime.Now, level, source, message);
        lock (_lock)
        {
            _entries.AddLast(e);
            while (_entries.Count > _capacity) _entries.RemoveFirst();
            if (_filePath != null)
            {
                try { File.AppendAllText(_filePath, e + Environment.NewLine, Encoding.UTF8); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        EntryAdded?.Invoke(e);
    }

    public IReadOnlyList<LogEntry> Entries
    {
        get { lock (_lock) return _entries.ToList(); }
    }

    public string Export()
    {
        var sb = new StringBuilder();
        foreach (var e in Entries) sb.AppendLine(e.ToString());
        return sb.ToString();
    }
}
