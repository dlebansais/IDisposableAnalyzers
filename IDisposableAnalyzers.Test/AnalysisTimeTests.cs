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

    // What each method does with its ref parameter depends on the methods that it calls with it.
    [Test]
    public static void MethodsThatPassTheirRefParameterToEachOther()
    {
        const int count = 64;
        var builder = new StringBuilder();
        builder.AppendLine("namespace N;");
        builder.AppendLine("using System;");
        builder.AppendLine("using System.IO;");
        builder.AppendLine("public sealed class C : IDisposable");
        builder.AppendLine("{");
        builder.AppendLine("    private FileStream? stream = File.OpenRead(string.Empty);");
        builder.AppendLine("    public void Open() { M0(ref this.stream); this.stream = File.OpenRead(string.Empty); }");
        builder.AppendLine("    public void Dispose() => this.stream?.Dispose();");
        for (var i = 0; i < count; i++)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"    private static void M{i}(ref FileStream? s) {{ M{((i * 7) + 1) % count}(ref s); M{((i * 7) + 14) % count}(ref s); M{((i * 7) + 11) % count}(ref s); s?.Dispose(); s = null; }}");
        }

        builder.AppendLine("}");
        AssertIsFast(builder.ToString(), new ArgumentAnalyzer(), new AssignmentAnalyzer());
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

    // Each link of the chain was one more level of recursion, which overflowed the stack and killed the compiler, and the chain was followed again from each link.
    [TestCase("public static void M(Builder x) { {0}; }")]
    [TestCase("public static Builder M(Builder x) => {0};")]
    [TestCase("public static Builder M(Builder x) { var y = {0}; return y; }")]
    [TestCase("public static Builder M() { var x = new Builder(); return {0}; }")]
    [TestCase("public static void M(Disposable x) { using var y = {0}; }")]
    [TestCase("public static void M() { using var y = new Disposable(){0}; }")]
    [TestCase("public static Disposable M() => new Disposable(){0};")]
    [TestCase("public static void M(System.Text.StringBuilder x) { {0}; }")]
    [TestCase("public static System.Collections.Immutable.IImmutableList<string> M(System.Collections.Immutable.IImmutableList<string> x) => {0};")]
    [TestCase("private static Disposable? f; public static void M() { f?.Dispose(); f = new Disposable(){0}; }")]
    public static void LongChainOfCalls(string member)
    {
        var builder = new StringBuilder();
        builder.AppendLine("namespace N;");
        builder.AppendLine("public class Builder { public Builder Add(string s) { return this; } }");
        builder.AppendLine("public sealed class Disposable : System.IDisposable { public Disposable Add(string s) { return this; } public void Dispose() { } }");
        builder.AppendLine("public static class C");
        builder.AppendLine("{");
        builder.AppendLine(member.Replace("{0}", Chain(), StringComparison.Ordinal));
        builder.AppendLine("}");

        // The analyzers that follow the values of a chain.
        AssertIsFast(builder.ToString(), new CreationAnalyzer(), new DisposeCallAnalyzer(), new LocalDeclarationAnalyzer(), new AssignmentAnalyzer(), new ReturnValueAnalyzer(), new MethodReturnValuesAnalyzer());

        string Chain()
        {
            var chain = new StringBuilder(member.Contains("(){0}", StringComparison.Ordinal) ? string.Empty : "x");
            var name = member.Contains("StringBuilder", StringComparison.Ordinal) ? "Append" : "Add";
            for (var i = 0; i < 1500; i++)
            {
                chain.AppendLine().Append(CultureInfo.InvariantCulture, $"            .{name}(\"a\")");
            }

            return chain.ToString();
        }
    }

    // The instance is followed from a local to the ones that it is assigned to, in both directions.
    [Test]
    public static void LocalsThatAreAssignedToEachOther()
    {
        var builder = new StringBuilder();
        builder.AppendLine("namespace N;");
        builder.AppendLine("using System.IO;");
        builder.AppendLine("public static class C");
        builder.AppendLine("{");
        builder.AppendLine("    public static Stream M(string path, Stream other)");
        builder.AppendLine("    {");
        builder.AppendLine("        Stream last;");
        builder.AppendLine("        var first = File.OpenRead(path);");
        for (var i = 0; i < 100; i++)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"        Stream s{i}; s{i} = first; last = s{i};");
        }

        builder.AppendLine("        last = other;");
        builder.AppendLine("        last.Flush();");
        builder.AppendLine("        return first;");
        builder.AppendLine("    }");
        builder.AppendLine("}");
        AssertIsFast(builder.ToString());
    }

    // The place of each statement in the block was searched for each pair of statements that is compared.
    [Test]
    public static void LongListOfStatements()
    {
        var builder = new StringBuilder();
        builder.AppendLine("namespace N;");
        builder.AppendLine("using System.IO;");
        builder.AppendLine("public static class C");
        builder.AppendLine("{");
        builder.AppendLine("    public static void M()");
        builder.AppendLine("    {");
        builder.AppendLine("        var s = File.OpenRead(\"a\");");
        for (var i = 0; i < 10000; i++)
        {
            builder.AppendLine("        ;");
        }

        for (var i = 0; i < 350; i++)
        {
            builder.AppendLine("        s.Dispose(); s = File.OpenRead(\"a\");");
        }

        builder.AppendLine("        s.Dispose();");
        builder.AppendLine("    }");
        builder.AppendLine("}");
        AssertIsFast(builder.ToString(), new DisposeCallAnalyzer());
    }

    private static void AssertIsFast(string code)
    {
        AssertIsFast(code, AllAnalyzers.ToArray());
    }

    private static void AssertIsFast(string code, params DiagnosticAnalyzer[] analyzers)
    {
        var stopwatch = Stopwatch.StartNew();
        foreach (var analyzer in analyzers)
        {
            RoslynAssert.Valid(analyzer, code);
        }

        stopwatch.Stop();

        Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)));
    }
}
