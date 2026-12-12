namespace IDisposableAnalyzers.Test.IDISP006ImplementIDisposableTests;

using Gu.Roslyn.Asserts;
using NUnit.Framework;

internal static partial class CodeFix
{
    internal static class SemicolonBody
    {
        //// ReSharper disable once InconsistentNaming
        private static readonly ExpectedDiagnostic CS0535 = ExpectedDiagnostic.Create(nameof(CS0535));

        [Test]
        public static void MakeSealed()
        {
            var before = """
                namespace N;

                using System;

                public class C : ↓IDisposable;
                """;

            var after = """
                namespace N;

                using System;

                public sealed class C : IDisposable
                {
                    private bool disposed;

                    public void Dispose()
                    {
                        if (this.disposed)
                        {
                            return;
                        }

                        this.disposed = true;
                    }

                    private void ThrowIfDisposed()
                    {
                        if (this.disposed)
                        {
                            throw new ObjectDisposedException(this.GetType().FullName);
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Fix, CS0535, before, after, fixTitle: "Implement IDisposable and make class sealed.");
        }

        [Test]
        public static void VirtualDispose()
        {
            var before = """
                namespace N;

                using System;

                public class C : ↓IDisposable;
                """;

            var after = """
                namespace N;

                using System;

                public class C : IDisposable
                {
                    private bool disposed;

                    public virtual void Dispose()
                    {
                        if (this.disposed)
                        {
                            return;
                        }

                        this.disposed = true;
                    }

                    protected virtual void ThrowIfDisposed()
                    {
                        if (this.disposed)
                        {
                            throw new ObjectDisposedException(this.GetType().FullName);
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Fix, CS0535, before, after, fixTitle: "Implement IDisposable");
        }

        [Test]
        public static void LegacyPattern()
        {
            var before = """
                namespace N;

                using System;

                public class C : ↓IDisposable;
                """;

            var after = """
                namespace N;

                using System;

                public class C : IDisposable
                {
                    private bool disposed;

                    public void Dispose()
                    {
                        this.Dispose(true);
                        GC.SuppressFinalize(this);
                    }

                    protected virtual void Dispose(bool disposing)
                    {
                        if (this.disposed)
                        {
                            return;
                        }

                        this.disposed = true;
                        if (disposing)
                        {
                        }
                    }

                    protected virtual void ThrowIfDisposed()
                    {
                        if (this.disposed)
                        {
                            throw new ObjectDisposedException(this.GetType().FullName);
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Fix, CS0535, before, after, fixTitle: "LEGACY Implement IDisposable with protected virtual dispose method.");
        }

        [Test]
        public static void AbstractClass()
        {
            var before = """
                namespace N;

                using System;

                public abstract class C : ↓IDisposable;
                """;

            var after = """
                namespace N;

                using System;

                public abstract class C : IDisposable
                {
                    private bool disposed;

                    public virtual void Dispose()
                    {
                        if (this.disposed)
                        {
                            return;
                        }

                        this.disposed = true;
                    }

                    protected virtual void ThrowIfDisposed()
                    {
                        if (this.disposed)
                        {
                            throw new ObjectDisposedException(this.GetType().FullName);
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Fix, CS0535, before, after, fixTitle: "Implement IDisposable");
        }

        [Test]
        public static void SealedClassWithPrimaryConstructor()
        {
            var before = """
                namespace N;

                using System;

                public sealed class C(int i) : Base(i), ↓IDisposable;

                public class Base(int i)
                {
                    public int I { get; } = i;
                }
                """;

            var after = """
                namespace N;

                using System;

                public sealed class C(int i) : Base(i), IDisposable
                {
                    private bool disposed;

                    public void Dispose()
                    {
                        if (this.disposed)
                        {
                            return;
                        }

                        this.disposed = true;
                    }

                    private void ThrowIfDisposed()
                    {
                        if (this.disposed)
                        {
                            throw new ObjectDisposedException(this.GetType().FullName);
                        }
                    }
                }

                public class Base(int i)
                {
                    public int I { get; } = i;
                }
                """;
            RoslynAssert.CodeFix(Fix, CS0535, before, after, fixTitle: "Implement IDisposable");
        }

        [Test]
        public static void Struct()
        {
            var before = """
                namespace N;

                using System;

                public struct S : ↓IDisposable;
                """;

            var after = """
                namespace N;

                using System;

                public struct S : IDisposable
                {
                    public void Dispose()
                    {
                    }
                }
                """;
            RoslynAssert.CodeFix(Fix, CS0535, before, after, fixTitle: "Implement IDisposable");
        }

        [Test]
        public static void Nested()
        {
            var before = """
                namespace N;

                using System;

                public static class Outer
                {
                    private static readonly int F = 1;

                    public struct S : ↓IDisposable;

                    public static int P => F;
                }
                """;

            var after = """
                namespace N;

                using System;

                public static class Outer
                {
                    private static readonly int F = 1;

                    public struct S : IDisposable
                    {
                        public void Dispose()
                        {
                        }
                    }

                    public static int P => F;
                }
                """;
            RoslynAssert.CodeFix(Fix, CS0535, before, after, fixTitle: "Implement IDisposable");
        }

        [Test]
        public static void NestedClass()
        {
            var before = """
                namespace N;

                using System;

                public static class Outer
                {
                    private static readonly int F = 1;

                    public class C : ↓IDisposable;

                    public static int P => F;
                }
                """;

            var after = """
                namespace N;

                using System;

                public static class Outer
                {
                    private static readonly int F = 1;

                    public sealed class C : IDisposable
                    {
                        private bool disposed;

                        public void Dispose()
                        {
                            if (this.disposed)
                            {
                                return;
                            }

                            this.disposed = true;
                        }

                        private void ThrowIfDisposed()
                        {
                            if (this.disposed)
                            {
                                throw new ObjectDisposedException(this.GetType().FullName);
                            }
                        }
                    }

                    public static int P => F;
                }
                """;
            RoslynAssert.CodeFix(Fix, CS0535, before, after, fixTitle: "Implement IDisposable and make class sealed.");
        }

        [Test]
        public static void CommentsAreKept()
        {
            var before = """
                namespace N;

                using System;

                /// <summary>The type.</summary>
                public class C : ↓IDisposable; // After.

                // Before D.
                public class D;
                """;

            var after = """
                namespace N;

                using System;

                /// <summary>The type.</summary>
                public sealed class C : IDisposable
                {
                    private bool disposed;

                    public void Dispose()
                    {
                        if (this.disposed)
                        {
                            return;
                        }

                        this.disposed = true;
                    }

                    private void ThrowIfDisposed()
                    {
                        if (this.disposed)
                        {
                            throw new ObjectDisposedException(this.GetType().FullName);
                        }
                    }
                } // After.

                // Before D.
                public class D;
                """;
            RoslynAssert.CodeFix(Fix, CS0535, before, after, fixTitle: "Implement IDisposable and make class sealed.");
        }

        [Test]
        public static void GenericClassWithConstraint()
        {
            var before = """
                namespace N;

                using System;

                public class C<T> : ↓IDisposable
                    where T : class;
                """;

            var after = """
                namespace N;

                using System;

                public sealed class C<T> : IDisposable
                    where T : class
                {
                    private bool disposed;

                    public void Dispose()
                    {
                        if (this.disposed)
                        {
                            return;
                        }

                        this.disposed = true;
                    }

                    private void ThrowIfDisposed()
                    {
                        if (this.disposed)
                        {
                            throw new ObjectDisposedException(this.GetType().FullName);
                        }
                    }
                }
                """;
            RoslynAssert.CodeFix(Fix, CS0535, before, after, fixTitle: "Implement IDisposable and make class sealed.");
        }

        [Test]
        public static void SemicolonOnItsOwnLine()
        {
            var before = """
                namespace N;

                using System;

                public struct S : ↓IDisposable // Comment.
                ;
                """;

            var after = """
                namespace N;

                using System;

                public struct S : IDisposable // Comment.
                {
                    public void Dispose()
                    {
                    }
                }
                """;
            RoslynAssert.CodeFix(Fix, CS0535, before, after, fixTitle: "Implement IDisposable");
        }
    }
}
