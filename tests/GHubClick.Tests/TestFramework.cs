using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using GHubClick.Core.Profiles;
using GHubClick.Core.Serialization;

namespace GHubClick.Tests;

/// <summary>Marque une méthode de test (framework minimal sans dépendance externe).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TestAttribute : Attribute { }

public sealed class AssertionException : Exception
{
    public AssertionException(string message) : base(message) { }
}

public static class Assert
{
    public static void True(bool condition, string message = "Condition fausse")
    {
        if (!condition) throw new AssertionException(message);
    }

    public static void False(bool condition, string message = "Condition vraie") => True(!condition, message);

    public static void Equal<T>(T expected, T actual, string? message = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new AssertionException($"{message ?? "Valeurs différentes"} : attendu <{expected}>, obtenu <{actual}>");
    }

    public static void Near(double expected, double actual, double tolerance, string? message = null)
    {
        if (double.IsNaN(actual) || Math.Abs(expected - actual) > tolerance)
            throw new AssertionException($"{message ?? "Écart trop grand"} : attendu {expected} ± {tolerance}, obtenu {actual}");
    }

    public static void Throws<TException>(Action action) where TException : Exception
    {
        try { action(); }
        catch (TException) { return; }
        catch (Exception ex) { throw new AssertionException($"Exception {typeof(TException).Name} attendue, obtenu {ex.GetType().Name}"); }
        throw new AssertionException($"Exception {typeof(TException).Name} attendue, aucune levée");
    }

    public static void SequenceEqual(byte[] expected, byte[] actual)
    {
        if (!expected.SequenceEqual(actual))
            throw new AssertionException($"Octets différents :\n attendu {BitConverter.ToString(expected)}\n obtenu  {BitConverter.ToString(actual)}");
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--export-presets")
        {
            Directory.CreateDirectory(args[1]);
            foreach (var p in PresetProfiles.Create())
                File.WriteAllText(Path.Combine(args[1], p.Id + ".json"), Json.Serialize(p));
            Console.WriteLine($"Profils prédéfinis exportés dans {args[1]}");
            return 0;
        }

        if (args.Length == 1 && args[0] == "--zones")
        {
            for (int z = 1; z <= GHubClick.Core.Layout.G213Layout.ZoneCount; z++)
                Console.WriteLine($"Zone {z} : " + string.Join(" ", GHubClick.Core.Layout.G213Layout.KeysInZone(z).Select(k => k.Label)));
            return 0;
        }

        string? filter = args.Length > 0 ? args[0] : null;
        var tests = typeof(Program).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(m => m.GetCustomAttribute<TestAttribute>() != null)
            .Where(m => filter is null || (m.DeclaringType!.Name + "." + m.Name).Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(m => m.DeclaringType!.Name).ThenBy(m => m.Name)
            .ToList();

        int passed = 0, failed = 0;
        var sw = Stopwatch.StartNew();
        foreach (var m in tests)
        {
            string name = m.DeclaringType!.Name + "." + m.Name;
            try
            {
                m.Invoke(null, null);
                passed++;
                Console.WriteLine($"  [OK]    {name}");
            }
            catch (TargetInvocationException ex)
            {
                failed++;
                Console.WriteLine($"  [ÉCHEC] {name}\n          {ex.InnerException?.GetType().Name}: {ex.InnerException?.Message}");
                if (ex.InnerException is not AssertionException) Console.WriteLine(ex.InnerException?.StackTrace);
            }
        }
        Console.WriteLine();
        Console.WriteLine($"{passed} réussi(s), {failed} échec(s) sur {tests.Count} tests en {sw.Elapsed.TotalSeconds:0.00} s.");
        return failed == 0 && tests.Count > 0 ? 0 : 1;
    }
}
