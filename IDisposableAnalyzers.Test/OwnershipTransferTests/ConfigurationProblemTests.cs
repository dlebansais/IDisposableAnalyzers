namespace IDisposableAnalyzers.Test.OwnershipTransferTests;

using System;
using NUnit.Framework;

internal static class ConfigurationProblemTests
{
    private const string B = "0|N.B.B(N.A)|B|N";

    private static readonly string[] LibraryWithoutConfiguration = ["IDISP001 10", "IDISP001 17", "IDISP001 25", "IDISP001 33"];
    private static readonly string[] LibraryWithB = ["IDISP001 17", "IDISP001 25", "IDISP001 33"];

    [Test]
    public static void NotJson()
    {
        const string Brace = "{";
        const string Json = $"{Brace}";
        Assert.That(Analysis.Diagnostics(Code.Callers, Json, library: Code.Types), Is.EqualTo([.. LibraryWithoutConfiguration, "IDISP027 IDisposableAnalyzers.json(1): The file is not valid JSON: Expected a property name."]));
    }

    [TestCase("tru", "true")]
    [TestCase("fals", "false")]
    [TestCase("nul", "null")]
    public static void MisspelledLiteral(string literal, string expected)
    {
        var json = $$"""{"ownership_transfer_options":{{literal}}}""";
        Assert.That(Analysis.Diagnostics(Code.Callers, json, library: Code.Types), Is.EqualTo([.. LibraryWithoutConfiguration, $"IDISP027 IDisposableAnalyzers.json(1): The file is not valid JSON: Invalid literal, expected '{expected}'."]));
    }

    // A byte order mark is not JSON whitespace: it is accepted at the start of the file only.
    [Test]
    public static void ByteOrderMarkInsideTheText()
    {
        const string ByteOrderMark = "\uFEFF";
        const string EmptyArray = "[]";
        const string Json = $$"""{"ownership_transfer_options":{{ByteOrderMark}}{{EmptyArray}}}""";
        Assert.That(Analysis.Diagnostics(Code.Callers, Json, library: Code.Types), Is.EqualTo([.. LibraryWithoutConfiguration, "IDISP027 IDisposableAnalyzers.json(1): The file is not valid JSON: Unexpected character U+FEFF."]));
    }

    [Test]
    public static void NestingAtTheLimitIsAccepted()
    {
        // The root object is the first level.
        var json = NestedArrays(JsonReader.MaxDepth - 1);
        Assert.That(Analysis.Diagnostics(Code.Callers, json, library: Code.Types), Is.EqualTo(LibraryWithoutConfiguration));
    }

    [Test]
    public static void NestingOverTheLimit()
    {
        var json = NestedArrays(JsonReader.MaxDepth);
        Assert.That(Analysis.Diagnostics(Code.Callers, json, library: Code.Types), Is.EqualTo([.. LibraryWithoutConfiguration, "IDISP027 IDisposableAnalyzers.json(1): The file is not valid JSON: Objects and arrays are nested deeper than 64 levels."]));
    }

    [Test]
    public static void NotAnObject()
    {
        const string Empty = "";
        const string Json = $"[{Empty}]";
        Assert.That(Analysis.Diagnostics(Code.Callers, Json, library: Code.Types), Is.EqualTo([.. LibraryWithoutConfiguration, "IDISP027 IDisposableAnalyzers.json(1): The file must contain a JSON object."]));
    }

    [Test]
    public static void OptionsNotAnArray()
    {
        const string EmptyObject = "{}";
        const string Json = $$"""{"ownership_transfer_options": {{EmptyObject}}}""";
        Assert.That(Analysis.Diagnostics(Code.Callers, Json, library: Code.Types), Is.EqualTo([.. LibraryWithoutConfiguration, "IDISP027 IDisposableAnalyzers.json(1): 'ownership_transfer_options' must be an array."]));
    }

    [Test]
    public static void EntryNotAnObject()
    {
        Assert.That(Analysis.Diagnostics(Code.Callers, Code.Configuration("    1"), library: Code.Types), Is.EqualTo([.. LibraryWithoutConfiguration, "IDISP027 IDisposableAnalyzers.json(3): An entry of 'ownership_transfer_options' must be an object."]));
    }

    [TestCase("\"parameter\": 0,", "", "IDISP027 IDisposableAnalyzers.json(3): The entry has no 'symbol'.", "\"symbol\": \"N.B.B(N.A)\",")]
    [TestCase("\"parameter\": 0,", "\"parameter\": \"0\",", "IDISP027 IDisposableAnalyzers.json(4): 'parameter' must be an integer.", "")]
    [TestCase("\"parameter\": 0,", "\"parameter\": 1.5,", "IDISP027 IDisposableAnalyzers.json(4): 'parameter' must be an integer.", "")]
    [TestCase("\"parameter\": 0,", "\"parameter\": null,", "IDISP027 IDisposableAnalyzers.json(4): 'parameter' must be an integer.", "")]
    [TestCase("\"symbol\": \"N.B.B(N.A)\",", "\"symbol\": null,", "IDISP027 IDisposableAnalyzers.json(5): 'symbol' must be a string.", "")]
    [TestCase("\"type\": \"B\",", "\"type\": 1,", "IDISP027 IDisposableAnalyzers.json(6): 'type' must be a string.", "")]
    [TestCase("\"namespace\": \"N\",", "", "IDISP027 IDisposableAnalyzers.json(3): The entry has no 'namespace'.", "")]
    [TestCase("\"assembly\": \"Library\"", "\"assembly\": []", "IDISP027 IDisposableAnalyzers.json(8): 'assembly' must be a string.", "")]
    public static void InvalidEntryIsSkipped(string before, string after, string expected, string alsoRemoved)
    {
        var entry = Code.Entry(B, "Library").Replace(before, after, StringComparison.Ordinal);
        if (alsoRemoved.Length > 0)
        {
            entry = entry.Replace(alsoRemoved, string.Empty, StringComparison.Ordinal);
        }

        Assert.That(Analysis.Diagnostics(Code.Callers, Code.Configuration(entry), library: Code.Types), Is.EqualTo([.. LibraryWithoutConfiguration, expected]));
    }

    [Test]
    public static void ValidEntryAfterInvalidOneIsApplied()
    {
        var json = Code.Configuration($"    1,\n{Code.Entry(B, "Library")}");
        Assert.That(Analysis.Diagnostics(Code.Callers, json, library: Code.Types), Is.EqualTo([.. LibraryWithB, "IDISP027 IDisposableAnalyzers.json(3): An entry of 'ownership_transfer_options' must be an object."]));
    }

    [Test]
    public static void EntryThatMatchesNothingIsNotReported()
    {
        Assert.That(Analysis.Diagnostics(Code.Callers, Code.Configuration("Library", "0|N.B.B(N.A)|C|N"), library: Code.Types), Is.EqualTo(LibraryWithoutConfiguration));
    }

    // As for the attribute, an entry on an out or ref parameter is ignored and reported.
    [TestCase("0|N.L.Swap(ref N.A)|L|N", "IDISP027 IDisposableAnalyzers.json(3): Parameter 0 of 'N.L.Swap(ref N.A)' is a ref parameter, which passes its value both ways: the entry is ignored.")]
    [TestCase("0|N.L.Create(out N.A)|L|N", "IDISP027 IDisposableAnalyzers.json(3): Parameter 0 of 'N.L.Create(out N.A)' is an out parameter, whose value the caller acquires: the entry is ignored.")]
    public static void EntryOnOutOrRefParameterIsIgnoredInTheCallee(string entry, string expected)
    {
        const string Source = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public static class L
                {
                    public static void Swap(ref A a) => a.Dispose();

                    public static void Create(out A created) => created = new();
                }
            }
            """;
        var withoutConfiguration = Analysis.Diagnostics(Source, json: null);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(withoutConfiguration, Is.EqualTo(["IDISP007 12"]));
        Assert.That(Analysis.Diagnostics(Source, Code.Configuration("Project", entry)), Is.EqualTo([.. withoutConfiguration, expected]));
    }

    // The entry is ignored for its parameter, so the message about the assembly does not say that it is applied.
    [TestCase("0|N.L.Swap(ref N.A)|L|N", "N.L.Swap(ref N.A)", "a ref parameter, which passes its value both ways")]
    [TestCase("0|N.L.Create(out N.A)|L|N", "N.L.Create(out N.A)", "an out parameter, whose value the caller acquires")]
    public static void EntryOnOutOrRefParameterWithWrongAssembly(string entry, string symbol, string reason)
    {
        const string Source = """
            namespace N
            {
                using System;

                public sealed class A : IDisposable
                {
                    public void Dispose() { }
                }

                public static class L
                {
                    public static void Swap(ref A a) { }

                    public static void Create(out A created) => created = new();
                }
            }
            """;
        var expected = new[]
        {
            $"IDISP027 IDisposableAnalyzers.json(3): Parameter 0 of '{symbol}' is {reason}: the entry is ignored.",
            $"IDISP027 IDisposableAnalyzers.json(8): '{symbol}' is in 'Project', which does not start with 'Wrong'.",
        };
        Assert.That(Analysis.Diagnostics(Source, Code.Configuration("Wrong", entry)), Is.EqualTo(expected));
    }

    [Test]
    public static void EntryOnRefParameterIsIgnoredInTheCaller()
    {
        const string Library = """
            namespace N
            {
                public static class L
                {
                    public static void Swap(ref A a) { }
                }
            }
            """;
        const string Caller = """
            namespace M
            {
                using N;

                public static class Helper
                {
                    public static void Run()
                    {
                        A a = new();
                        L.Swap(ref a);
                    }
                }
            }
            """;
        var withoutConfiguration = Analysis.Diagnostics(Caller, json: null, library: Code.Types + Library);
        using var scope = Assert.EnterMultipleScope();
        Assert.That(withoutConfiguration, Does.Contain("IDISP001 9"));
        Assert.That(
            Analysis.Diagnostics(Caller, Code.Configuration("Library", "0|N.L.Swap(ref N.A)|L|N"), library: Code.Types + Library),
            Is.EqualTo([.. withoutConfiguration, "IDISP027 IDisposableAnalyzers.json(3): Parameter 0 of 'N.L.Swap(ref N.A)' is a ref parameter, which passes its value both ways: the entry is ignored."]));
    }

    // An object with a property whose value is the given number of nested arrays.
    private static string NestedArrays(int count) => $"{{\"a\":{new string('[', count)}{new string(']', count)}}}";
}
