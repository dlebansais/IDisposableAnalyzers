namespace IDisposableAnalyzers.Test;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

// Code for which the analysis time used to explode. The limits are generous: each test runs all the analyzers in a small part of them.
internal static class AnalysisTimeTests
{
    private static readonly IReadOnlyList<DiagnosticAnalyzer> AllAnalyzers =
        typeof(AnalyzerCategory)
            .Assembly
            .GetTypes()
            .Where(t => !t.IsAbstract && typeof(DiagnosticAnalyzer).IsAssignableFrom(t))
            .Select(t => (DiagnosticAnalyzer)Activator.CreateInstance(t))
            .ToArray();

    // The body of each method called was walked for each call, even when the method cannot assign the local or parameter that is looked up.
    [Test]
    public static void ParserWithOutParameters()
    {
        const int count = 16;
        var builder = new StringBuilder();
        builder.AppendLine("namespace N;");
        builder.AppendLine("public class Node { }");
        builder.AppendLine("public sealed class Parser");
        builder.AppendLine("{");
        builder.AppendLine("    public int P;");
        for (var i = 0; i < count; i++)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"    private bool M{i}(out Node? n)");
            builder.AppendLine("    {");
            for (var j = 0; j < 4; j++)
            {
                builder.AppendLine(CultureInfo.InvariantCulture, $"        if (this.P == {j} && M{(i + j + 1) % count}(out Node? a{j})) {{ n = a{j}; return true; }}");
            }

            builder.AppendLine("        n = null;");
            builder.AppendLine("        return false;");
            builder.AppendLine("    }");
        }

        builder.AppendLine("    public Node? Parse() => M0(out Node? n) ? n : null;");
        builder.AppendLine("}");
        AssertIsFast(builder.ToString());
    }

    [Test]
    public static void MethodsThatReturnTheResultOfEachOther()
    {
        const int count = 64;
        var builder = new StringBuilder();
        builder.AppendLine("namespace N;");
        builder.AppendLine("public class Node { public Node? Next; }");
        builder.AppendLine("public class Binder");
        builder.AppendLine("{");
        for (var i = 0; i < count; i++)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"    Node B{i}(Node n) {{ var a = B{((i * 7) + 1) % count}(n); var b = B{((i * 7) + 14) % count}(a); var c = B{((i * 7) + 11) % count}(b); return c; }}");
        }

        builder.AppendLine("}");
        AssertIsFast(builder.ToString());
    }

    // The type of the expression of each call was looked up, and that binds the whole initializer again.
    [Test]
    public static void LargeTableInFieldInitializer()
    {
        var builder = new StringBuilder();
        builder.AppendLine("namespace N;");
        builder.AppendLine("using System;");
        builder.AppendLine("using System.Collections.Generic;");
        builder.AppendLine("public sealed class Item { public DateTime A { get; init; } public DateTime B { get; init; } public DateTime C { get; init; } }");
        builder.AppendLine("public static class Table");
        builder.AppendLine("{");
        builder.AppendLine("    public static readonly List<Item> Items =");
        builder.AppendLine("    [");
        for (var i = 0; i < 800; i++)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"        new() {{ A = At({i}), B = At({i}), C = At({i}) }},");
        }

        builder.AppendLine("    ];");
        builder.AppendLine("    private static DateTime At(int d) => new(d);");
        builder.AppendLine("}");
        AssertIsFast(builder.ToString());
    }

    private static void AssertIsFast(string code)
    {
        var stopwatch = Stopwatch.StartNew();
        foreach (var analyzer in AllAnalyzers)
        {
            RoslynAssert.Valid(analyzer, code);
        }

        stopwatch.Stop();

        Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)));
    }
}
