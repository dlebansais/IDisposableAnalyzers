namespace IDisposableAnalyzers.Test.IDISP016DoNotUseDisposedInstanceTests;

using System;
using System.Diagnostics;
using System.Text;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

internal static partial class Valid
{
    // Each dispose call used to scan the whole sequence for every later use, analysis time grew with the fourth power of its length.
    [TestCase(true)]
    [TestCase(false)]
    public static void LongSequenceOfDisposeAndReassign(bool isTopLevel)
    {
        var code = LongSequence(200, isTopLevel);
        var settings = isTopLevel ? Settings.Default.WithCompilationOptions(x => x.WithOutputKind(OutputKind.ConsoleApplication)) : Settings.Default;

        var stopwatch = Stopwatch.StartNew();
        RoslynAssert.Valid(Analyzer, Descriptor, code, settings: settings);
        stopwatch.Stop();

        Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)));
    }

    private static string LongSequence(int count, bool isTopLevel)
    {
        var builder = new StringBuilder();
        builder.AppendLine("using System.IO;");
        if (!isTopLevel)
        {
            builder.AppendLine("internal static class C { internal static void M() {");
        }

        builder.AppendLine("var stream = File.OpenRead(\"a.txt\");");
        for (var i = 0; i < count; i++)
        {
            builder.AppendLine("System.Console.WriteLine(stream.Length);");
            builder.AppendLine("stream.Dispose();");
            builder.AppendLine("stream = File.OpenRead(\"a.txt\");");
        }

        builder.AppendLine("stream.Dispose();");
        if (!isTopLevel)
        {
            builder.AppendLine("} }");
        }

        return builder.ToString();
    }
}
