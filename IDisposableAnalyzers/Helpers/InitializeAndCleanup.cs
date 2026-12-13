namespace IDisposableAnalyzers;

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class InitializeAndCleanup
{
    internal static bool IsAssignedAndDisposed(FieldOrProperty fieldOrProperty, TypeDeclarationSyntax scope, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (SingleAssignment(fieldOrProperty.Symbol, scope, semanticModel, cancellationToken) is { } assignment &&
            assignment.FirstAncestor<MethodDeclarationSyntax>() is { } methodDeclaration)
        {
            var cleanup = FindCleanup(KnownSymbols.NUnit.SetUpAttribute, KnownSymbols.NUnit.TearDownAttribute) ??
                          FindCleanup(KnownSymbols.NUnit.OneTimeSetUpAttribute, KnownSymbols.NUnit.OneTimeTearDownAttribute) ??
                          FindCleanup(KnownSymbols.TestInitializeAttribute, KnownSymbols.TestCleanupAttribute) ??
                          FindCleanup(KnownSymbols.ClassInitializeAttribute, KnownSymbols.ClassCleanupAttribute) ??
                          FindStopAsync() ??
                          FindOnExit();
            return cleanup is { } &&
                   DisposableMember.IsDisposed(fieldOrProperty, cleanup, semanticModel, cancellationToken);
        }

        return false;

        IMethodSymbol? FindCleanup(QualifiedType initialize, QualifiedType cleanup)
        {
            if (Attribute.TryFind(methodDeclaration, initialize, semanticModel, cancellationToken, out _))
            {
                if (fieldOrProperty.ContainingType.TryFindFirstMethodRecursive(x => x.GetAttributes().Any(a => a.AttributeClass == cleanup), out var tearDown))
                {
                    return tearDown;
                }
            }

            return null;
        }

        IMethodSymbol? FindStopAsync()
        {
            return IsStartAsync(methodDeclaration, semanticModel, cancellationToken) &&
                   fieldOrProperty.ContainingType.TryFindFirstMethod("StopAsync", x => x == KnownSymbols.IHostedService.StopAsync, out var stopAsync)
                       ? stopAsync
                       : null;
        }

        IMethodSymbol? FindOnExit()
        {
            return semanticModel.GetDeclaredSymbolSafe(methodDeclaration, cancellationToken) is IMethodSymbol method &&
                   IsOverrideOfApplication(method, "OnStartup")
                       ? fieldOrProperty.ContainingType.GetMembers("OnExit").OfType<IMethodSymbol>().FirstOrDefault(x => IsOverrideOfApplication(x, "OnExit"))
                       : null;
        }
    }

    internal static bool IsAssignedInInitialize(FieldOrProperty fieldOrProperty, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out AssignmentExpressionSyntax? assignment, [NotNullWhen(true)] out MethodDeclarationSyntax? initialize)
    {
        assignment = null;
        initialize = null;
        TypeDeclarationSyntax? scope = null;

        // The parts of a partial type are searched, the member must be assigned in only one of them.
        foreach (var typeDeclaration in TypeDeclarations(fieldOrProperty.ContainingType, cancellationToken))
        {
            if (AssignmentExecutionWalker.FirstFor(fieldOrProperty.Symbol, typeDeclaration, SearchScope.Member, semanticModel, cancellationToken, out _))
            {
                if (scope is { })
                {
                    return false;
                }

                scope = typeDeclaration;
            }
        }

        return scope is { } &&
               IsAssignedInInitialize(fieldOrProperty, scope, semanticModel, cancellationToken, out assignment, out initialize);
    }

    internal static bool IsAssignedInInitialize(FieldOrProperty fieldOrProperty, TypeDeclarationSyntax scope, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out AssignmentExpressionSyntax? assignment, [NotNullWhen(true)] out MethodDeclarationSyntax? initialize)
    {
        if (AssignmentExecutionWalker.SingleFor(fieldOrProperty.Symbol, scope, SearchScope.Member, semanticModel, cancellationToken, out assignment) &&
            assignment.FirstAncestor<MethodDeclarationSyntax>() is { } methodDeclaration)
        {
            initialize = methodDeclaration;
            return IsInitialize(methodDeclaration, semanticModel, cancellationToken);
        }

        initialize = null;
        return false;
    }

    // A SetUp, OneTimeSetUp, TestInitialize or ClassInitialize method, or StartAsync of a hosted service.
    internal static bool IsInitialize(MethodDeclarationSyntax methodDeclaration, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return Attribute.TryFind(methodDeclaration, KnownSymbols.NUnit.SetUpAttribute, semanticModel, cancellationToken, out _) ||
               Attribute.TryFind(methodDeclaration, KnownSymbols.NUnit.OneTimeSetUpAttribute, semanticModel, cancellationToken, out _) ||
               Attribute.TryFind(methodDeclaration, KnownSymbols.TestInitializeAttribute, semanticModel, cancellationToken, out _) ||
               Attribute.TryFind(methodDeclaration, KnownSymbols.ClassInitializeAttribute, semanticModel, cancellationToken, out _) ||
               IsStartAsync(methodDeclaration, semanticModel, cancellationToken);
    }

    // A method that a test framework calls once for each instance, before it disposes an instance that implements IDisposable or IAsyncDisposable:
    // OneTimeSetUp of NUnit, TestInitialize of MSTest that creates an instance for each test, and InitializeAsync of xUnit.
    internal static bool IsInitializeOfInstance(MethodDeclarationSyntax methodDeclaration, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return Attribute.TryFind(methodDeclaration, KnownSymbols.NUnit.OneTimeSetUpAttribute, semanticModel, cancellationToken, out _) ||
               Attribute.TryFind(methodDeclaration, KnownSymbols.TestInitializeAttribute, semanticModel, cancellationToken, out _) ||
               IsInitializeAsync(methodDeclaration, semanticModel, cancellationToken);
    }

    // The framework disposes the instance once, after the cleanup methods, so it is a valid cleanup for a method that it calls once for each instance.
    internal static bool IsDisposedInFixtureDispose(FieldOrProperty fieldOrProperty, MethodDeclarationSyntax initialize, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return IsDisposedInFixtureDispose(fieldOrProperty, initialize, isNullAssignmentIgnored: false, semanticModel, cancellationToken);
    }

    internal static bool IsDisposedInFixtureDispose(FieldOrProperty fieldOrProperty, MethodDeclarationSyntax initialize, bool isNullAssignmentIgnored, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return IsInitializeOfInstance(initialize, semanticModel, cancellationToken) &&
               (IsDisposedIn(DisposeMethod.FindFirst(fieldOrProperty.ContainingType, semanticModel.Compilation, Search.TopLevel)) ||
                IsDisposedIn(DisposeMethod.FindDisposeAsync(fieldOrProperty.ContainingType, semanticModel.Compilation, Search.TopLevel)) ||
                IsDisposedIn(DisposeMethod.FindDisposeAsyncCore(fieldOrProperty.ContainingType, semanticModel, cancellationToken)));

        bool IsDisposedIn(IMethodSymbol? dispose)
        {
            return dispose is { } &&
                   dispose.TrySingleMethodDeclaration(cancellationToken, out var declaration) &&
                   DisposableMember.IsDisposed(fieldOrProperty, declaration, isNullAssignmentIgnored, semanticModel, cancellationToken);
        }
    }

    internal static MethodDeclarationSyntax? FindCleanup(MethodDeclarationSyntax initialize, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        if (initialize.FirstAncestor<TypeDeclarationSyntax>() is { } typeDeclarationSyntax &&
            semanticModel.GetDeclaredSymbolSafe(typeDeclarationSyntax, cancellationToken) is INamedTypeSymbol type)
        {
            foreach (var attributeList in initialize.AttributeLists)
            {
                foreach (var attribute in attributeList.Attributes)
                {
                    if (TearDownAttribute(semanticModel.GetTypeInfoSafe(attribute, cancellationToken).Type) is { } tearDownAttributeType)
                    {
                        foreach (var methodDeclaration in MethodDeclarations(type, cancellationToken))
                        {
                            if (Attribute.TryFind(methodDeclaration, tearDownAttributeType, semanticModel, cancellationToken, out _))
                            {
                                return Implementation(methodDeclaration, type, cancellationToken);
                            }
                        }
                    }
                }
            }

            if (IsStartAsync(initialize, semanticModel, cancellationToken))
            {
                return FindStopAsync(type, semanticModel, cancellationToken);
            }

            if (IsInitializeAsync(initialize, semanticModel, cancellationToken))
            {
                foreach (var member in type.GetMembers())
                {
                    if (member is IMethodSymbol method &&
                        IsImplementationOfAsyncLifetime(method, "DisposeAsync") &&
                        method.TrySingleDeclaration(cancellationToken, out MethodDeclarationSyntax? disposeAsync))
                    {
                        return disposeAsync;
                    }
                }
            }
        }

        return null;

        // The attributes of a partial method can be on its definition, while its statements are in its implementation.
        static MethodDeclarationSyntax Implementation(MethodDeclarationSyntax declaration, INamedTypeSymbol type, CancellationToken cancellationToken)
        {
            if (declaration is { Body: null, ExpressionBody: null })
            {
                foreach (var member in type.GetMembers(declaration.Identifier.ValueText))
                {
                    if (member is IMethodSymbol { PartialImplementationPart: { } implementation } method &&
                        method.DeclaringSyntaxReferences.Any(x => x.GetSyntax(cancellationToken) == declaration) &&
                        implementation.DeclaringSyntaxReferences.TrySingle(out var reference) &&
                        reference.GetSyntax(cancellationToken) is MethodDeclarationSyntax implementationDeclaration)
                    {
                        return implementationDeclaration;
                    }
                }
            }

            return declaration;
        }

        static QualifiedType? TearDownAttribute(ITypeSymbol? initializeAttribute)
        {
            if (initializeAttribute is null)
            {
                return null;
            }

            if (initializeAttribute == KnownSymbols.NUnit.SetUpAttribute)
            {
                return KnownSymbols.NUnit.TearDownAttribute;
            }

            if (initializeAttribute == KnownSymbols.NUnit.OneTimeSetUpAttribute)
            {
                return KnownSymbols.NUnit.OneTimeTearDownAttribute;
            }

            if (initializeAttribute == KnownSymbols.TestInitializeAttribute)
            {
                return KnownSymbols.TestCleanupAttribute;
            }

            if (initializeAttribute == KnownSymbols.ClassInitializeAttribute)
            {
                return KnownSymbols.ClassCleanupAttribute;
            }

            return null;
        }
    }

    // The methods that a framework calls once for each instance of the type, after its last use: they can dispose what the instance creates, in its initializers and constructor too.
    // NUnit shares the instance between the tests by default, so TearDown is not one of them. MSTest creates an instance for each test.
    // xUnit creates an instance for each test or fixture, and calls IAsyncLifetime.DisposeAsync. In version 3, this method is the one of IAsyncDisposable, that is handled like in other types.
    // WPF calls Application.OnExit once, and never disposes the application.
    internal static IEnumerable<MethodDeclarationSyntax> InstanceCleanups(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IMethodSymbol { IsStatic: false } method &&
                IsInstanceCleanup(method) &&
                (method.PartialImplementationPart ?? method).TrySingleDeclaration(cancellationToken, out MethodDeclarationSyntax? declaration))
            {
                yield return declaration;
            }
        }

        static bool IsInstanceCleanup(IMethodSymbol method)
        {
            // The attributes are inherited.
            for (var current = method; current is { }; current = current.OverriddenMethod)
            {
                if (current.GetAttributes().Any(x => x.AttributeClass == KnownSymbols.NUnit.OneTimeTearDownAttribute ||
                                                     x.AttributeClass == KnownSymbols.TestCleanupAttribute))
                {
                    return true;
                }
            }

            return IsOverrideOfApplication(method, "OnExit") ||
                   IsImplementationOfAsyncLifetime(method, "DisposeAsync");
        }
    }

    internal static MethodDeclarationSyntax? FindStopAsync(INamedTypeSymbol type, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        foreach (var methodDeclaration in MethodDeclarations(type, cancellationToken))
        {
            if (IsStopAsync(methodDeclaration, semanticModel, cancellationToken))
            {
                return methodDeclaration;
            }
        }

        return null;
    }

    internal static bool IsStopAsync(MethodDeclarationSyntax methodDeclaration, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return methodDeclaration is { Identifier.ValueText: "StopAsync", ParameterList.Parameters: { Count: 1 } parameters } &&
               parameters[0].Type == KnownSymbols.CancellationToken &&
               semanticModel.TryGetSymbol(methodDeclaration, cancellationToken, out var method) &&
               method == KnownSymbols.IHostedService.StopAsync;
    }

    // The single assignment of the member in scope, where Interlocked.Exchange(ref member, value) and Interlocked.CompareExchange(ref member, value, comparand) count as assignments.
    // An exchange that stores null, such as Interlocked.Exchange(ref member, null)?.Dispose() in a cleanup method or a read with CompareExchange(ref member, null, null), does not.
    private static ExpressionSyntax? SingleAssignment(ISymbol symbol, TypeDeclarationSyntax scope, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        var exchanges = scope.DescendantNodes()
                             .OfType<InvocationExpressionSyntax>()
                             .Where(x => IsInterlockedExchangeOf(x))
                             .Take(2)
                             .ToList();
        return exchanges.Count switch
        {
            0 => AssignmentExecutionWalker.SingleFor(symbol, scope, SearchScope.Member, semanticModel, cancellationToken, out var assignment) ? assignment : null,
            1 => AssignmentExecutionWalker.FirstFor(symbol, scope, SearchScope.Member, semanticModel, cancellationToken, out _) ? null : exchanges[0],
            _ => null,
        };

        bool IsInterlockedExchangeOf(InvocationExpressionSyntax invocation)
        {
            return invocation.ArgumentList is { Arguments.Count: >= 2 } &&
                   semanticModel.TryGetSymbol(invocation, cancellationToken, out var method) &&
                   InterlockedExchange.TryGetArguments(method, invocation, out var location, out var value) &&
                   semanticModel.GetConstantValue(value.Expression, cancellationToken) is not { HasValue: true, Value: null } &&
                   semanticModel.TryGetSymbol(location.Expression, cancellationToken, out var locationSymbol) &&
                   SymbolComparer.Equal(locationSymbol, symbol);
        }
    }

    private static bool IsOverrideOfApplication(IMethodSymbol method, string name)
    {
        for (var current = method.OverriddenMethod; current is { }; current = current.OverriddenMethod)
        {
            if (current.Name == name &&
                current.ContainingType == KnownSymbols.SystemWindowsApplication)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInitializeAsync(MethodDeclarationSyntax methodDeclaration, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return methodDeclaration is { Identifier.ValueText: "InitializeAsync", ParameterList.Parameters.Count: 0 } &&
               semanticModel.GetDeclaredSymbolSafe(methodDeclaration, cancellationToken) is IMethodSymbol method &&
               IsImplementationOfAsyncLifetime(method, "InitializeAsync");
    }

    // True when the method, or one that it overrides, implements the method that Xunit.IAsyncLifetime declares with this name.
    private static bool IsImplementationOfAsyncLifetime(IMethodSymbol method, string name)
    {
        for (var current = method; current is { }; current = current.OverriddenMethod)
        {
            foreach (var interfaceType in current.ContainingType.AllInterfaces)
            {
                if (interfaceType == KnownSymbols.XunitIAsyncLifetime &&
                    interfaceType.GetMembers(name).FirstOrDefault() is { } member &&
                    SymbolEqualityComparer.Default.Equals(current.ContainingType.FindImplementationForInterfaceMember(member), current))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static IEnumerable<TypeDeclarationSyntax> TypeDeclarations(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(cancellationToken) is TypeDeclarationSyntax typeDeclaration)
            {
                yield return typeDeclaration;
            }
        }
    }

    // The methods of all the parts of a partial type.
    private static IEnumerable<MethodDeclarationSyntax> MethodDeclarations(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        foreach (var typeDeclaration in TypeDeclarations(type, cancellationToken))
        {
            foreach (var member in typeDeclaration.Members)
            {
                if (member is MethodDeclarationSyntax methodDeclaration)
                {
                    yield return methodDeclaration;
                }
            }
        }
    }

    private static bool IsStartAsync(MethodDeclarationSyntax methodDeclaration, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        return methodDeclaration is { Identifier.ValueText: "StartAsync", ParameterList.Parameters: { Count: 1 } parameters } &&
               parameters[0].Type == KnownSymbols.CancellationToken &&
               semanticModel.TryGetSymbol(methodDeclaration, cancellationToken, out var method) &&
               method == KnownSymbols.IHostedService.StartAsync;
    }
}
