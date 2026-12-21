using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GHubClick.Core.Animation;
using GHubClick.Core.Serialization;

namespace GHubClick.Core.Profiles;

/// <summary>Écriture de fichier atomique (fichier temporaire puis remplacement).</summary>
public static class SafeFile
{
    public static void WriteAllText(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, content, new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }
}

/// <summary>Emplacements des données locales de l'application.</summary>
public sealed class DataPaths
{
    public DataPaths(string root)
    {
        Root = root;
        Profiles = Path.Combine(root, "profils");
        Animations = Path.Combine(root, "animations");
        SettingsFile = Path.Combine(root, "parametres.json");
        Logs = Path.Combine(root, "journaux");
    }

    public string Root { get; }
    public string Profiles { get; }
    public string Animations { get; }
    public string SettingsFile { get; }
    public string Logs { get; }

    /// <summary>Nom du dossier de données des versions antérieures à 1.4.0 (ancien nom du logiciel), migré automatiquement.</summary>
    public const string LegacyFolderName = "RGB Fusion Studio";

    /// <summary>Description de la dernière migration effectuée, ou null.</summary>
    public static string? LastMigration { get; private set; }

    /// <summary>Dossier par défaut : %APPDATA%\G-HubClick, ou dossier « Donnees » à côté de l'exécutable en version portable.</summary>
    public static DataPaths Default(bool portable, string? exeDirectory = null)
    {
        if (portable && exeDirectory != null) return new DataPaths(Path.Combine(exeDirectory, "Donnees"));
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(appData)) appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        var root = Path.Combine(appData, "G-HubClick");
        MigrateLegacy(Path.Combine(appData, LegacyFolderName), root);
        return new DataPaths(root);
    }

    /// <summary>
    /// Déplace les données de l'ancien dossier vers le nouveau si celui-ci n'existe pas encore
    /// (copie si le déplacement est impossible). Retourne vrai si une migration a eu lieu.
    /// </summary>
    public static bool MigrateLegacy(string legacyRoot, string newRoot)
    {
        if (Directory.Exists(newRoot) || !Directory.Exists(legacyRoot)) return false;
        try
        {
            Directory.Move(legacyRoot, newRoot);
            LastMigration = $"Données déplacées de « {legacyRoot} » vers « {newRoot} ».";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            CopyDirectory(legacyRoot, newRoot);
            LastMigration = $"Données copiées de « {legacyRoot} » vers « {newRoot} » (l'ancien dossier peut être supprimé).";
        }
        return true;
    }

    private static void CopyDirectory(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), overwrite: false);
        foreach (var dir in Directory.GetDirectories(from)) CopyDirectory(dir, Path.Combine(to, Path.GetFileName(dir)));
    }
}

/// <summary>Stockage des profils (un fichier JSON par profil).</summary>
public sealed class ProfileStore
{
    private readonly string _folder;

    public ProfileStore(string folder)
    {
        _folder = folder;
        Directory.CreateDirectory(folder);
    }

    public string Folder => _folder;

    private string PathFor(string id) => Path.Combine(_folder, id + ".json");

    /// <summary>Charge tous les profils valides ; les fichiers corrompus sont signalés dans <paramref name="errors"/>.</summary>
    public List<Profile> LoadAll(List<string>? errors = null)
    {
        var result = new List<Profile>();
        foreach (var file in Directory.EnumerateFiles(_folder, "*.json"))
        {
            try
            {
                var p = Json.Deserialize<Profile>(File.ReadAllText(file));
                if (p is null) continue;
                p.Normalize();
                if (Path.GetFileNameWithoutExtension(file) != p.Id)
                {
                    // Renomme le fichier pour qu'il corresponde à l'identifiant.
                    Save(p);
                    File.Delete(file);
                }
                result.Add(p);
            }
            catch (Exception ex)
            {
                errors?.Add($"{Path.GetFileName(file)} : {ex.Message}");
            }
        }
        return result.OrderByDescending(p => p.IsFavorite).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public void Save(Profile profile)
    {
        profile.Normalize();
        profile.ModifiedUtc = DateTime.UtcNow;
        SafeFile.WriteAllText(PathFor(profile.Id), Json.Serialize(profile));
    }

    public void Delete(string id)
    {
        var p = PathFor(id);
        if (File.Exists(p)) File.Delete(p);
    }

    public Profile Duplicate(Profile source)
    {
        var copy = source.Clone();
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Name = source.Name + " (copie)";
        copy.IsFavorite = false;
        copy.Applications = new List<string>();
        copy.CreatedUtc = DateTime.UtcNow;
        foreach (var l in copy.Lighting.Layers) l.Id = Guid.NewGuid().ToString("N");
        Save(copy);
        return copy;
    }

    public void Rename(Profile profile, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) throw new ArgumentException("Le nom ne peut pas être vide.", nameof(newName));
        profile.Name = newName.Trim();
        Save(profile);
    }

    public static void Export(Profile profile, string path) => SafeFile.WriteAllText(path, Json.Serialize(profile));

    /// <summary>Importe un profil ; un nouvel identifiant est attribué s'il existe déjà.</summary>
    public Profile Import(string path, IEnumerable<string> existingIds)
    {
        var p = Json.Deserialize<Profile>(File.ReadAllText(path)) ?? throw new InvalidDataException("Fichier de profil vide.");
        p.Normalize();
        if (existingIds.Contains(p.Id)) p.Id = Guid.NewGuid().ToString("N");
        Save(p);
        return p;
    }

    /// <summary>Restaure les profils prédéfinis (les profils utilisateur sont conservés).</summary>
    public List<Profile> RestoreDefaults()
    {
        var presets = PresetProfiles.Create();
        foreach (var p in presets) Save(p);
        return presets;
    }
}

/// <summary>Stockage des animations personnalisées.</summary>
public sealed class AnimationStore
{
    private readonly string _folder;

    public AnimationStore(string folder)
    {
        _folder = folder;
        Directory.CreateDirectory(folder);
    }

    public List<CustomAnimation> LoadAll(List<string>? errors = null)
    {
        var list = new List<CustomAnimation>();
        foreach (var file in Directory.EnumerateFiles(_folder, "*.json"))
        {
            try
            {
                var a = Json.Deserialize<CustomAnimation>(File.ReadAllText(file));
                if (a is null) continue;
                a.EnsureTracks();
                list.Add(a);
            }
            catch (Exception ex)
            {
                errors?.Add($"{Path.GetFileName(file)} : {ex.Message}");
            }
        }
        return list.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public void Save(CustomAnimation a)
    {
        a.EnsureTracks();
        SafeFile.WriteAllText(Path.Combine(_folder, a.Id + ".json"), Json.Serialize(a));
    }

    public void Delete(string id)
    {
        var p = Path.Combine(_folder, id + ".json");
        if (File.Exists(p)) File.Delete(p);
    }

    public static string ToJson(CustomAnimation a) => Json.Serialize(a);

    public static CustomAnimation FromJson(string json)
    {
        var a = Json.Deserialize<CustomAnimation>(json) ?? throw new InvalidDataException("Animation vide.");
        a.EnsureTracks();
        return a;
    }

    public static void Export(CustomAnimation a, string path) => SafeFile.WriteAllText(path, ToJson(a));

    public CustomAnimation Import(string path, IEnumerable<string> existingIds)
    {
        var a = FromJson(File.ReadAllText(path));
        if (existingIds.Contains(a.Id)) a.Id = Guid.NewGuid().ToString("N");
        Save(a);
        return a;
    }
}

/// <summary>Stockage des paramètres.</summary>
public sealed class SettingsStore
{
    private readonly string _path;
    public SettingsStore(string path) => _path = path;

    public AppSettings Load(out string? error)
    {
        error = null;
        try
        {
            if (File.Exists(_path))
            {
                var s = Json.Deserialize<AppSettings>(File.ReadAllText(_path)) ?? new AppSettings();
                s.Normalize();
                return s;
            }
        }
        catch (Exception ex)
        {
            error = ex.Message;
            try { File.Copy(_path, _path + ".corrompu", true); } catch (IOException) { }
        }
        var d = new AppSettings();
        d.Normalize();
        return d;
    }

    public void Save(AppSettings settings)
    {
        settings.Normalize();
        SafeFile.WriteAllText(_path, Json.Serialize(settings));
    }
}
