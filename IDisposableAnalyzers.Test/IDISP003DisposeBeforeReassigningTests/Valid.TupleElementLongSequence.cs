namespace IDisposableAnalyzers.Test.IDISP003DisposeBeforeReassigningTests;

using System;
using System.Diagnostics;
using System.Text;
using Gu.Roslyn.Asserts;
using NUnit.Framework;

// ReSharper disable once UnusedTypeParameter
internal static partial class Valid<T>
{
    // Each reassignment of a tuple element used to look for the creations assigned to the element after every earlier dispose call, analysis time grew with the cube of the length of the sequence.
    [TestCase(true)]
    [TestCase(false)]
    public static void LongSequenceOfTupleElementDisposeAndReassign(bool isMember)
    {
        var code = TupleElementLongSequence(200, isMember);

        var stopwatch = Stopwatch.StartNew();
        RoslynAssert.Valid(Analyzer, code);
        stopwatch.Stop();

        Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)));
    }

    private static string TupleElementLongSequence(int count, bool isMember)
    {
        var pair = isMember ? "this.pair" : "pair";
        var builder = new StringBuilder();
        builder.AppendLine("namespace N");
        builder.AppendLine("{");
        builder.AppendLine("    using System;");
        builder.AppendLine("    using System.IO;");
        builder.AppendLine("    public sealed class C : IDisposable");
        builder.AppendLine("    {");
        if (isMember)
        {
            builder.AppendLine("        private (Stream?, Stream?) pair;");
        }

        builder.AppendLine("        public void M()");
        builder.AppendLine("        {");
        if (!isMember)
        {
            builder.AppendLine("            (Stream?, Stream?) pair = (null, null);");
        }

        for (var i = 0; i < count; i++)
        {
            builder.AppendLine("            " + pair + ".Item1?.Dispose();");
            builder.AppendLine("            " + pair + ".Item1 = File.OpenRead(string.Empty);");
        }

        if (!isMember)
        {
            builder.AppendLine("            pair.Item1?.Dispose();");
        }

        builder.AppendLine("        }");
        builder.AppendLine("        public void Dispose()");
        builder.AppendLine("        {");
        if (isMember)
        {
            builder.AppendLine("            this.pair.Item1?.Dispose();");
            builder.AppendLine("            this.pair.Item2?.Dispose();");
        }

        builder.AppendLine("        }");
        builder.AppendLine("    }");
        builder.AppendLine("}");
        return builder.ToString();
    }
}
