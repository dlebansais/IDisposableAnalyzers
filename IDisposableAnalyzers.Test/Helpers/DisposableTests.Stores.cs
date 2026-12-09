namespace IDisposableAnalyzers.Test.Helpers;

using System.Threading;
using Gu.Roslyn.AnalyzerExtensions;
using Gu.Roslyn.Asserts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

internal static partial class DisposableTests
{
    internal static class Stores
    {
        [Test]
        public static void WhenNotUsed()
        {
            var code = @"
namespace N
{
    using System;

    internal class C
    {
        internal C(IDisposable disposable)
        {
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out _), Is.False);
        }

        [TestCase("string", "string.Format(\"{0}\", disposable)")]
        [TestCase("string", "disposable.ToString()")]
        [TestCase("bool", "disposable is null")]
        [TestCase("bool", "disposable == null")]
        [TestCase("bool", "Equals(disposable, null)")]
        [TestCase("bool", "this.Equals(disposable)")]
        [TestCase("bool", "object.Equals(disposable, null)")]
        public static void WhenNotUsed(string type, string expression)
        {
            var code = @"
namespace N
{
    using System;

    internal class C
    {
        private readonly bool value;

        internal C(IDisposable disposable)
        {
            this.value = Equals(disposable, null);
        }
    }
}".AssertReplace("bool", type)
.AssertReplace("Equals(disposable, null)", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out _), Is.False);
        }

        [TestCase("Add(disposable)")]
        [TestCase("Insert(1, disposable)")]
        public static void InListOfTAdd(string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;

    internal class C
    {
        private List<IDisposable> disposables = new List<IDisposable>();

        internal C(IDisposable disposable)
        {
            this.disposables.Add(disposable);
        }
    }
}".AssertReplace("Add(disposable)", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.disposables"));
        }

        [TestCase("Initialize(disposable)")]
        [TestCase("this.Initialize(disposable)")]
        public static void ListOfTAddInInitialize(string call)
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;

    internal class C
    {
        private List<IDisposable> disposables = new List<IDisposable>();

        internal C(IDisposable disposable)
        {
            this.Initialize(disposable);
        }

        private void Initialize(IDisposable disposable)
        {
            this.disposables.Add(disposable);
        }
    }
}".AssertReplace("this.Initialize(disposable)", call);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.disposables"));
        }

        [TestCase("Initialize(disposables, disposable)")]
        [TestCase("this.Initialize(this.disposables, disposable)")]
        public static void ListOfTAddInInitializePassField(string call)
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;

    internal class C
    {
        private List<IDisposable> disposables = new List<IDisposable>();

        internal C(IDisposable disposable)
        {
            this.Initialize(this.disposables, disposable);
        }

        private void Initialize(List<IDisposable> disposables, IDisposable disposable)
        {
            disposables.Add(disposable);
        }
    }
}".AssertReplace("this.Initialize(this.disposables, disposable)", call);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.Kind, Is.EqualTo(SymbolKind.Parameter));
            Assert.That(container.Name, Is.EqualTo("disposables"));
        }

        [TestCase("Initialize(disposables, disposable)")]
        [TestCase("this.Initialize(disposables, disposable)")]
        public static void ListOfTAddInInitializeParameter(string call)
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;

    internal class C
    {
        internal C(List<IDisposable> disposables, IDisposable disposable)
        {
            this.Initialize(disposables, disposable);
        }

        private void Initialize(List<IDisposable> disposables, IDisposable disposable)
        {
            disposables.Add(disposable);
        }
    }
}".AssertReplace("this.Initialize(disposables, disposable)", call);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.Kind, Is.EqualTo(SymbolKind.Parameter));
            Assert.That(container.Name, Is.EqualTo("disposables"));
        }

        [Test]
        public static void ListOfTAssignIndexer()
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;

    internal class C
    {
        private List<IDisposable> disposables = new List<IDisposable> { null };

        internal C(IDisposable disposable)
        {
            this.disposables[0] = disposable;
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.disposables"));
        }

        [Test]
        public static void ListOfTInitializer()
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;

    internal class C
    {
        private List<IDisposable> disposables;

        internal C(IDisposable disposable)
        {
            this.disposables = new List<IDisposable> { disposable };
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.disposables"));
        }

        [TestCase("new Disposable[] { disposable }")]
        [TestCase("new[] { disposable }")]
        public static void ArrayOfTInitializer(string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;

    internal class C
    {
        private IDisposable[] disposables;

        internal C(IDisposable disposable)
        {
            this.disposables =  new Disposable[] { disposable };
        }
    }
}".AssertReplace("new Disposable[] { disposable }", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.disposables"));
        }

        [Test]
        public static void InStackOfT()
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;

    internal class C
    {
        private Stack<IDisposable> disposables = new Stack<IDisposable>();

        internal C(IDisposable disposable)
        {
            this.disposables.Push(disposable);
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.disposables"));
        }

        [TestCase("private Queue<IDisposable> disposables = new Queue<IDisposable>()")]
        [TestCase("private ConcurrentQueue<IDisposable> disposables = new ConcurrentQueue<IDisposable>()")]
        public static void InQueueOfT(string declaration)
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Concurrent;

    internal class C
    {
        private Queue<IDisposable> disposables = new Queue<IDisposable>();

        internal C(IDisposable disposable)
        {
            this.disposables.Enqueue(disposable);
        }
    }
}".AssertReplace("private Queue<IDisposable> disposables = new Queue<IDisposable>()", declaration);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.disposables"));
        }

        [TestCase("private Dictionary<int, IDisposable> disposables = new Dictionary<int, IDisposable>()")]
        [TestCase("private IDictionary<int, IDisposable> disposables = new Dictionary<int, IDisposable>()")]
        [TestCase("private IDictionary disposables = new Dictionary<int, IDisposable>()")]
        public static void InDictionaryAdd(string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections;
    using System.Collections.Generic;

    internal class C
    {
        private Dictionary<int, IDisposable> disposables = new Dictionary<int, IDisposable>();

        internal C(IDisposable disposable)
        {
            this.disposables.Add(1, disposable);
        }
    }
}".AssertReplace("private Dictionary<int, IDisposable> disposables = new Dictionary<int, IDisposable>()", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.disposables"));
        }

        [TestCase("TryAdd(1, disposable)")]
        [TestCase("TryUpdate(1, disposable, disposable)")]
        public static void InConcurrentDictionary(string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Concurrent;

    internal class C
    {
        private ConcurrentDictionary<int, IDisposable> disposables = new ConcurrentDictionary<int, IDisposable>();

        internal C(IDisposable disposable)
        {
            this.disposables.TryAdd(1, disposable);
        }
    }
}".AssertReplace("TryAdd(1, disposable)", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.disposables"));
        }

        [Test]
        public static void ArrayFieldAssignedInCtor()
        {
            var code = @"
namespace N
{
    using System;

    internal class C
    {
        private IDisposable[] disposables = new IDisposable[1];

        internal C(IDisposable disposable)
        {
            this.disposables[0] = disposable;
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.disposables"));
        }

        [TestCase("Tuple.Create(disposable, 1)")]
        [TestCase("new Tuple<IDisposable, int>(disposable, 1)")]
        public static void InTuple(string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;

    internal class C
    {
        private readonly Tuple<IDisposable, int> tuple;

        internal C(IDisposable disposable)
        {
            this.tuple = Tuple.Create(disposable, 1);
        }
    }
}".AssertReplace("Tuple.Create(disposable, 1)", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.tuple"));
        }

        [TestCase("_ = Tuple.Create(disposable, 1)")]
        [TestCase("Tuple.Create(disposable, 1)")]
        [TestCase("new Tuple<IDisposable, int>(disposable, 1)")]
        public static void InDiscardedTuple(string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;

    internal class C
    {
        internal C(IDisposable disposable)
        {
            _ = Tuple.Create(disposable, 1);
        }
    }
}".AssertReplace("Tuple.Create(disposable, 1)", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("IDisposable disposable");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out _), Is.False);
        }

        [TestCase("disposable1")]
        [TestCase("disposable2")]
        public static void InPairWhenNew(string parameter)
        {
            var code = @"
namespace N
{
    using System;
    using System.Collections.Generic;

    internal class C
    {
        private readonly Pair<IDisposable> pair;

        internal C(IDisposable disposable1, IDisposable disposable2)
        {
            this.pair = new Pair<IDisposable>(disposable1, disposable2);
        }

        public class Pair<T>
        {
            public Pair(T item1, T item2)
            {
                this.Item1 = item1;
                this.Item2 = item2;
            }

            public T Item1 { get; }

            public T Item2 { get; }
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter(parameter);
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.pair"));
        }

        [TestCase("disposable1")]
        [TestCase("disposable2")]
        public static void InPairWhenFactoryMethod(string parameter)
        {
            var code = @"
namespace N
{
    using System;

    internal class C
    {
        private readonly Pair<IDisposable> pair;

        internal C(IDisposable disposable1, IDisposable disposable2)
        {
            this.pair = Create<IDisposable>(disposable1, disposable2);
        }

        public static Pair<T> Create<T>(T x, T y) => new Pair<T>(x, y);

        public class Pair<T>
        {
            public Pair(T item1, T item2)
            {
                this.Item1 = item1;
                this.Item2 = item2;
            }

            public T Item1 { get; }

            public T Item2 { get; }
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter(parameter);
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.pair"));
        }

        [TestCase("disposable1")]
        [TestCase("disposable2")]
        public static void InDisposingPairWhenNew(string parameter)
        {
            var code = @"
namespace N
{
    using System;

    internal class C
    {
        private readonly Pair<IDisposable> pair;

        internal C(IDisposable disposable1, IDisposable disposable2)
        {
            this.pair = new Pair<IDisposable>(disposable1, disposable2);
        }

        private class Pair<T> : IDisposable
            where T : IDisposable
        {
            private readonly T item1;
            private readonly T item2;

            public Pair(T item1, T item2)
            {
                this.item1 = item1;
                this.item2 = item2;
            }

            public void Dispose()
            {
                this.item1.Dispose();
                (this.item2 as IDisposable)?.Dispose();
            }
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter(parameter);
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.pair"));
        }

        [TestCase("disposable1")]
        [TestCase("disposable2")]
        public static void InDisposingPairWhenFactoryMethod(string parameter)
        {
            var code = @"
namespace N
{
    using System;

    internal class C
    {
        private readonly Pair<IDisposable> pair;

        internal C(IDisposable disposable1, IDisposable disposable2)
        {
            this.pair = Create<IDisposable>(disposable1, disposable2);
        }

        private static Pair<T> Create<T>(T x, T y) where T : IDisposable => new Pair<T>(x, y);

        private class Pair<T> : IDisposable
            where T : IDisposable
        {
            private readonly T item1;
            private readonly T item2;

            public Pair(T item1, T item2)
            {
                this.item1 = item1;
                this.item2 = item2;
            }

            public void Dispose()
            {
                this.item1.Dispose();
                (this.item2 as IDisposable)?.Dispose();
            }
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter(parameter);
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.pair"));
        }

        [TestCase("new BinaryReader(stream)", true)]
        [TestCase("new BinaryReader(stream, new UTF8Encoding(), true)", false)]
        [TestCase("new BinaryReader(stream, new UTF8Encoding(), leaveOpen: true)", false)]
        [TestCase("new BinaryReader(stream, encoding: new UTF8Encoding(), leaveOpen: true)", false)]
        [TestCase("new BinaryReader(stream, leaveOpen: true, encoding: new UTF8Encoding())", false)]
        [TestCase("new BinaryReader(stream, new UTF8Encoding(), false)", true)]
        [TestCase("new BinaryReader(stream, leaveOpen: false, encoding: new UTF8Encoding())", true)]
        [TestCase("new BinaryWriter(stream, new UTF8Encoding(), leaveOpen: false)", true)]
        [TestCase("new BinaryWriter(stream, new UTF8Encoding(), leaveOpen: true)", false)]
        [TestCase("new StreamReader(stream, new UTF8Encoding(), true, 1024, leaveOpen: false)", true)]
        [TestCase("new StreamReader(stream, new UTF8Encoding(), true, 1024, leaveOpen: true)", false)]
        [TestCase("new StreamWriter(stream, new UTF8Encoding(), 1024, leaveOpen: false)", true)]
        [TestCase("new StreamWriter(stream, new UTF8Encoding(), 1024, leaveOpen: true)", false)]
        [TestCase("new CryptoStream(stream, new FromBase64Transform(), CryptoStreamMode.Read, leaveOpen: true)", false)]
        [TestCase("new CryptoStream(stream, new FromBase64Transform(), CryptoStreamMode.Read, leaveOpen: false)", true)]
        [TestCase("new DeflateStream(stream, CompressionLevel.Fastest)", true)]
        [TestCase("new DeflateStream(stream, CompressionLevel.Fastest, leaveOpen: true)", false)]
        [TestCase("new DeflateStream(stream, CompressionLevel.Fastest, leaveOpen: false)", true)]
        [TestCase("new GZipStream(stream, CompressionLevel.Fastest)", true)]
        [TestCase("new GZipStream(stream, CompressionLevel.Fastest, leaveOpen: true)", false)]
        [TestCase("new GZipStream(stream, CompressionLevel.Fastest, leaveOpen: false)", true)]
        [TestCase("new System.Net.Mail.Attachment(stream, string.Empty)", true)]
        public static void InLeaveOpen(string expression, bool stores)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.IO.Compression;
    using System.Security.Cryptography;
    using System.Text;

    public class C
    {
        private readonly IDisposable disposable;

        public C(Stream stream)
        {
            this.disposable = new BinaryReader(stream);
        }
    }
}".AssertReplace("new BinaryReader(stream)", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("stream");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.EqualTo(stores));
            Assert.That(Disposable.DisposedByReturnValue(syntaxTree.FindArgument("stream"), semanticModel, CancellationToken.None, out _), Is.EqualTo(stores));
            if (stores)
            {
                Assert.That(container.ToString(), Is.EqualTo("N.C.disposable"));
            }
        }

        [TestCase("new HttpClient(handler)", true)]
        [TestCase("new HttpClient(handler, disposeHandler: true)", true)]
        [TestCase("new HttpClient(handler, disposeHandler: false)", false)]
        public static void InHttpClient(string expression, bool stores)
        {
            var code = @"
namespace N
{
    using System.Net.Http;

    public class C
    {
        private readonly IDisposable disposable;

        public C(HttpClientHandler handler)
        {
            this.disposable = new HttpClient(handler);
        }
    }
}".AssertReplace("new HttpClient(handler)", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("handler");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.EqualTo(stores));
            Assert.That(Disposable.DisposedByReturnValue(syntaxTree.FindArgument("handler"), semanticModel, CancellationToken.None, out _), Is.EqualTo(stores));
            if (stores)
            {
                Assert.That(container.ToString(), Is.EqualTo("N.C.disposable"));
            }
        }

        [Test]
        public static void CallWrappingStreamInReader()
        {
            var code = @"
namespace N
{
    using System.IO;

    public class C
    {
        private readonly IDisposable disposable;

        public C(Stream stream)
        {
            this.disposable = GetReader(stream);
        }

        private static StreamReader GetReader(Stream arg)
        {
            return new StreamReader(arg);
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("Stream stream");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.ToString(), Is.EqualTo("N.C.disposable"));
        }

        [Test]
        public static void DisposedByReturnValueCallWrappingStreamInReader()
        {
            var code = @"
namespace N
{
    using System.IO;

    public class C
    {
        public string M()
        {
            using (var reader = GetReader(File.OpenRead(string.Empty)))
            {
                return reader.ReadLine();
            }
        }

        private static StreamReader GetReader(Stream stream)
        {
            return new StreamReader(stream);
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindArgument("File.OpenRead(string.Empty)");
            Assert.That(Disposable.DisposedByReturnValue(value, semanticModel, CancellationToken.None, out _), Is.True);
        }

        [Test]
        public static void Recursive()
        {
            var code = @"
namespace N
{
    using System.IO;

    public class C
    {
        public C(Stream stream)
        {
            this.disposable = GetReader(stream);
        }

        private static StreamReader GetReader(Stream arg) => GetReader(arg);
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("Stream stream");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out _), Is.False);
        }

        [TestCase("disposable.AddAndReturn(stream)")]
        [TestCase("disposable.AddAndReturn(stream).ToString()")]
        public static void CompositeDisposableExtAddAndReturn(string expression)
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Reactive.Disposables;

    public static class CompositeDisposableExt
    {
        public static T AddAndReturn<T>(this CompositeDisposable disposable, T item)
            where T : IDisposable
        {
            if (item != null)
            {
                disposable.Add(item);
            }

            return item;
        }
    }

    public sealed class C : IDisposable
    {
        private readonly CompositeDisposable disposable = new CompositeDisposable();

        public void Dispose()
        {
            this.disposable.Dispose();
        }

        internal object M(Stream stream)
        {
            return this.disposable.AddAndReturn(stream);
        }
    }
}".AssertReplace("disposable.AddAndReturn(stream)", expression);

            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("Stream stream");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container.Name, Is.EqualTo("disposable"));
            Assert.That(container.Kind, Is.EqualTo(SymbolKind.Parameter));
        }

        [Test]
        public static void DisposableMixinsDisposeWith()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Reactive.Disposables;

    sealed class C : IDisposable
    {
        private readonly CompositeDisposable compositeDisposable = new CompositeDisposable();

        public DisposeWith(Stream stream)
        {
            this.disposable = stream.DisposeWith(this.compositeDisposable);
        }

        public void Dispose()
        {
            this.compositeDisposable.Dispose();
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("Stream stream");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out _), Is.True);
        }

        [Test]
        public static void DisposableExtensionsDisposeWith()
        {
            var code = @"
namespace N
{
    using System;
    using System.IO;
    using System.Reactive.Disposables.Fluent;

    sealed class C : IDisposable
    {
        private readonly System.Reactive.Disposables.CompositeDisposable compositeDisposable = new System.Reactive.Disposables.CompositeDisposable();
        private readonly IDisposable disposable;

        public C(Stream stream)
        {
            this.disposable = stream.DisposeWith(this.compositeDisposable);
        }

        public void Dispose()
        {
            this.compositeDisposable.Dispose();
        }
    }
}";
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("Stream stream");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container?.Name, Is.EqualTo("compositeDisposable"));
        }

        [TestCase("stream.DisposeWith(this.compositeDisposable)")]
        [TestCase("DisposableExtensions.DisposeWith(stream, this.compositeDisposable)")]
        public static void ExtensionBlockDisposeWith(string expression)
        {
            var extensions = @"
namespace N
{
    using System;
    using System.Reactive.Disposables;

    public static class DisposableExtensions
    {
        extension<T>(T item)
            where T : IDisposable
        {
            public T DisposeWith(CompositeDisposable compositeDisposable)
            {
                compositeDisposable.Add(item);
                return item;
            }
        }
    }
}";
            var code = @"
namespace N
{
    using System;
    using System.IO;

    sealed class C : IDisposable
    {
        private readonly System.Reactive.Disposables.CompositeDisposable compositeDisposable = new System.Reactive.Disposables.CompositeDisposable();
        private readonly IDisposable disposable;

        public C(Stream stream)
        {
            this.disposable = stream.DisposeWith(this.compositeDisposable);
        }

        public void Dispose()
        {
            this.compositeDisposable.Dispose();
        }
    }
}".AssertReplace("stream.DisposeWith(this.compositeDisposable)", expression);
            var syntaxTree = CSharpSyntaxTree.ParseText(code, (CSharpParseOptions)Settings.Default.ParseOptions);
            var extensionsTree = CSharpSyntaxTree.ParseText(extensions, (CSharpParseOptions)Settings.Default.ParseOptions);
            var compilation = CSharpCompilation.Create("test", new[] { syntaxTree, extensionsTree }, Settings.Default.MetadataReferences);
            var semanticModel = compilation.GetSemanticModel(syntaxTree);
            var value = syntaxTree.FindParameter("Stream stream");
            using var scope = Assert.EnterMultipleScope();
            Assert.That(semanticModel.TryGetSymbol(value, CancellationToken.None, out var symbol), Is.True);
            Assert.That(LocalOrParameter.TryCreate(symbol, out var localOrParameter), Is.True);
            Assert.That(Disposable.Stores(localOrParameter, semanticModel, CancellationToken.None, out var container), Is.True);
            Assert.That(container?.Name, Is.EqualTo("compositeDisposable"));
        }
    }
}
