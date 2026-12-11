#nullable enable
namespace IDisposableAnalyzers.Test.OwnershipTransferTests;

using System;
using System.Collections.Generic;
using NUnit.Framework;

// The flags of the .NET conventions, such as leaveOpen, apply to the receiver of an extension method as to its arguments.
[TestFixture(false, false)]
[TestFixture(false, true)]
[TestFixture(true, false)]
[TestFixture(true, true)]
internal sealed class OwnershipFlagOfReceiverTests(bool isExtensionBlock, bool isMetadata)
{
    private const string Types = """
        namespace N
        {
            using System;

            public sealed class A : IDisposable
            {
                public void Dispose()
                {
                }
            }

            public sealed class Wrapper : IDisposable
            {
                private readonly A a;
                private readonly bool leaveOpen;

                public Wrapper(A a, bool leaveOpen)
                {
                    this.a = a;
                    this.leaveOpen = leaveOpen;
                }

                public void Dispose()
                {
                    if (!this.leaveOpen)
                    {
                        this.a.Dispose();
                    }
                }
            }

        """;

    private const string ExtensionMethods = """
            public static class Ext
            {
                public static Wrapper Wrap(this A a, bool leaveOpen) => new Wrapper(a, leaveOpen);

                public static Wrapper WrapNamed(this A a, int size, bool leaveOpen = false) => new Wrapper(a, leaveOpen);

                public static Wrapper WrapOwning(this A a, bool ownsStream = true) => new Wrapper(a, !ownsStream);

                public static Wrapper WrapNotOwning(this A a, bool ownsStream = false) => new Wrapper(a, !ownsStream);

                public static Wrapper Own(this A a) => new Wrapper(a, false);

                public static string Describe(this A a) => a.ToString() ?? string.Empty;
            }
        }

        """;

    private const string ExtensionBlock = """
            public static class Ext
            {
                extension(A a)
                {
                    public Wrapper Wrap(bool leaveOpen) => new Wrapper(a, leaveOpen);

                    public Wrapper WrapNamed(int size, bool leaveOpen = false) => new Wrapper(a, leaveOpen);

                    public Wrapper WrapOwning(bool ownsStream = true) => new Wrapper(a, !ownsStream);

                    public Wrapper WrapNotOwning(bool ownsStream = false) => new Wrapper(a, !ownsStream);

                    public Wrapper Own() => new Wrapper(a, false);

                    public string Describe() => a.ToString() ?? string.Empty;
                }
            }
        }

        """;

    [TestCase("a.Wrap(leaveOpen: false)")]
    [TestCase("a.Wrap(LeaveOpenFalse)")]
    [TestCase("a.WrapNamed(1)")]
    [TestCase("a.WrapNamed(1, false)")]
    [TestCase("a.WrapNamed(leaveOpen: false, size: 1)")]
    [TestCase("a.WrapOwning()")]
    [TestCase("a.WrapNotOwning(ownsStream: true)")]
    [TestCase("a?.Wrap(leaveOpen: false)")]
    [TestCase("a?.WrapOwning()")]
    [TestCase("Ext.Wrap(a, leaveOpen: false)")]
    [TestCase("Ext.WrapNamed(a, 1)")]
    [TestCase("Ext.WrapNamed(a, 1, false)")]
    [TestCase("Ext.WrapOwning(a)")]
    public void Owned(string expression)
    {
        Assert.That(this.Diagnostics(expression), Is.Empty);
    }

    [TestCase("a.Wrap(leaveOpen: true)")]
    [TestCase("a.Wrap(flag)")]
    [TestCase("a.Wrap(leaveOpen: flag)")]
    [TestCase("a.WrapNamed(1, true)")]
    [TestCase("a.WrapNamed(leaveOpen: true, size: 1)")]
    [TestCase("a.WrapOwning(false)")]
    [TestCase("a.WrapNotOwning()")]
    [TestCase("a?.Wrap(leaveOpen: true)")]
    [TestCase("a?.Wrap(flag)")]
    [TestCase("a?.WrapNotOwning()")]
    [TestCase("Ext.Wrap(a, leaveOpen: true)")]
    [TestCase("Ext.Wrap(a, flag)")]
    [TestCase("Ext.WrapNamed(a, 1, true)")]
    [TestCase("Ext.WrapNotOwning(a)")]
    public void NotOwned(string expression)
    {
        Assert.That(this.Diagnostics(expression), Is.EqualTo(["IDISP001 11"]));
    }

    [TestCase("new A().Wrap(leaveOpen: false)", false)]
    [TestCase("new A().WrapOwning()", false)]
    [TestCase("Ext.Wrap(new A(), leaveOpen: false)", false)]
    [TestCase("new A().Wrap(leaveOpen: true)", true)]
    [TestCase("new A().Wrap(flag)", true)]
    [TestCase("new A().WrapNotOwning()", true)]
    public void Inline(string expression, bool isReported)
    {
        Assert.That(this.Diagnostics(expression), Is.EqualTo(isReported ? ["IDISP004 12"] : Array.Empty<string>()));
    }

    // The assumptions about a method without a flag do not change: the result of a method of an extension block in metadata is assumed to own the receiver.
    [TestCase("a.Own()")]
    [TestCase("a?.Own()")]
    public void WithoutFlag(string expression)
    {
        Assert.That(this.Diagnostics(expression), Is.EqualTo(isMetadata && !isExtensionBlock ? ["IDISP001 11"] : Array.Empty<string>()));
    }

    [TestCase("a.Describe()")]
    [TestCase("a?.Describe()")]
    public void WithoutFlagNotDisposable(string expression)
    {
        Assert.That(this.Diagnostics(expression), Is.EqualTo(["IDISP001 11"]));
    }

    private IReadOnlyList<string> Diagnostics(string expression)
    {
        var library = Types + (isExtensionBlock ? ExtensionBlock : ExtensionMethods);
        var declaration = expression.Contains("new A()", StringComparison.Ordinal) ? "// Created in the expression." : "A? a = Create();";
        var caller = $$"""
            namespace M
            {
                using N;

                public static class C
                {
                    private const bool LeaveOpenFalse = false;

                    public static void M(bool flag)
                    {
                        {{declaration}}
                        {{(expression.Contains("Describe", StringComparison.Ordinal) ? "var" : "using var")}} wrapper = {{expression}};
                        System.GC.KeepAlive(wrapper);
                        System.GC.KeepAlive(LeaveOpenFalse);
                    }

                    private static A Create() => new A();
                }
            }

            """;
        return isMetadata
            ? Analysis.Diagnostics(caller, json: null, library: library)
            : Analysis.Diagnostics(caller + library, json: null);
    }
}
