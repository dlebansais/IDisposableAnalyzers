namespace IDisposableAnalyzers;

using System.Diagnostics.CodeAnalysis;
using System.Threading;

using Gu.Roslyn.AnalyzerExtensions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

internal static partial class Disposable
{
    internal static bool DisposedByReturnValue(ArgumentSyntax candidate, SemanticModel semanticModel, CancellationToken cancellationToken, [NotNullWhen(true)] out ExpressionSyntax? creation)
    {
        if (candidate.TryFirstAncestor(out TypeDeclarationSyntax? containingTypeDeclaration) &&
            semanticModel.TryGetNamedType(containingTypeDeclaration, cancellationToken, out var containingType))
        {
            using var recursion = Recursion.Borrow(containingType, semanticModel, cancellationToken);
            if (recursion.Target(candidate) is { } target)
            {
                return DisposedByReturnValue(target, recursion, out creation);
            }
        }

        creation = null;
        return false;
    }

    // ReactiveUI 28 declares DisposeWith() and DisposeWith(Action), which return a new SingleDisposable that owns the receiver, unlike DisposeWith(container), which returns the receiver.
    private static bool WrapsReceiver(IMethodSymbol method)
        => method is { Name: "DisposeWith" } &&
           method.ReturnType == KnownSymbols.ReactiveUiSingleDisposable;

    private static bool WrapsReceiver(InvocationExpressionSyntax invocation, SemanticModel semanticModel, CancellationToken cancellationToken)
        => invocation.TryGetMethodName(out var name) &&
           name == "DisposeWith" &&
           semanticModel.TryGetSymbol(invocation, cancellationToken, out var method) &&
           WrapsReceiver(method);

    private static bool DisposedByReturnValue(ExpressionSyntax candidate, Recursion recursion, [NotNullWhen(true)] out ExpressionSyntax? creation)
    {
        switch (candidate)
        {
            case { Parent: MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } memberAccess }
                when memberAccess.Expression == candidate &&
                     WrapsReceiver(invocation, recursion.SemanticModel, recursion.CancellationToken):
                creation = invocation;
                return true;
            case { Parent: ArgumentSyntax argument }
                when recursion.Target(argument) is { } target:
                return DisposedByReturnValue(target, recursion, out creation);

            // A user-defined operator or conversion that wraps its operand, such as `=> new Wrapper(stream)`, gives it to its result.
            case { Parent: ExpressionSyntax parent and (BinaryExpressionSyntax or CastExpressionSyntax) }
                when recursion.Operand(candidate) is { } operand &&
                     DisposedByReturnValue(operand, recursion):
                creation = parent;
                return true;
            case { Parent: InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax objectCreation } }
                when recursion.SemanticModel.TryGetType(objectCreation, recursion.CancellationToken, out var type) &&
                     type == KnownSymbols.CompositeDisposable:
                creation = objectCreation;
                return true;
            case { Parent: ExpressionElementSyntax { Parent: CollectionExpressionSyntax collectionExpression } }
                when recursion.SemanticModel.GetTypeInfoSafe(collectionExpression, recursion.CancellationToken).ConvertedType == KnownSymbols.CompositeDisposable:
                creation = collectionExpression;
                return true;
            case { Parent: InitializerExpressionSyntax { Parent: ExpressionSyntax arrayCreation and (ArrayCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax) } }
                when DisposedByReturnValue(arrayCreation, recursion, out creation):
                return true;
            case { Parent: ExpressionElementSyntax { Parent: CollectionExpressionSyntax collectionExpression } }
                when DisposedByReturnValue(collectionExpression, recursion, out creation):
                return true;
            case { Parent: ConditionalAccessExpressionSyntax conditional }
                when conditional.WhenNotNull == candidate &&
                     recursion.Target(candidate) is { } target &&
                     DisposedByReturnValue(target, recursion):
                creation = conditional;
                return true;
            case { }
                when Identity(candidate, recursion) is { } id:
                return DisposedByReturnValue(id, recursion, out creation);
            case { } expression
                 when recursion.Target(expression) is { } target &&
                      DisposedByReturnValue(target, recursion):
                creation = expression;
                return true;
            default:
                creation = null;
                return false;
        }
    }

    private static bool DisposedByReturnValue(Target<ArgumentSyntax, IParameterSymbol, SyntaxNode> target, Recursion recursion, [NotNullWhen(true)] out ExpressionSyntax? creation)
    {
        switch (target)
        {
            case { Symbol.ContainingSymbol: IMethodSymbol constructor, Source.Parent: ArgumentListSyntax { Parent: BaseObjectCreationExpressionSyntax objectCreation } argumentList }:
                if (DisposedByConstructedInstance(target, constructor, argumentList, recursion))
                {
                    creation = objectCreation;
                    return true;
                }

                break;
            case { Symbol.ContainingSymbol: IMethodSymbol method, Source.Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } }:
                if (method == KnownSymbols.Task.FromResult ||
                    method == KnownSymbols.ValueTask.FromResult ||
                    (target.Symbol.Ordinal == 0 && WrapsReceiver(method)))
                {
                    creation = invocation;
                    return true;
                }

                if (OwnershipFlag(invocation, recursion) is { } owns)
                {
                    if (owns)
                    {
                        creation = invocation;
                        return true;
                    }

                    break;
                }

                if (OwnsByDefault(method, target.Symbol))
                {
                    creation = invocation;
                    return true;
                }

                if (Disposable.IsAssignableFrom(method.ReturnType, recursion.SemanticModel.Compilation) &&
                    DisposedByReturnValue(target, recursion))
                {
                    creation = invocation;
                    return true;
                }

                if (OwnershipTransfer.IsTransferred(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken))
                {
                    creation = invocation;
                    return true;
                }

                break;

            // The receiver in the static form of a call to a method of an extension block declared in source: the parameter belongs to the block.
            case { Symbol.ContainingSymbol: INamedTypeSymbol { IsExtension: true }, Source.Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax invocation } }
                when OwnershipFlag(invocation, recursion) is true ||
                     OwnershipTransfer.IsTransferred(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken):
                creation = invocation;
                return true;
        }

        creation = null;
        return false;
    }

    // The instance that receives the argument is the created object, or the instance under construction for a constructor initializer or a primary constructor base type.
    private static bool DisposedByConstructedInstance(Target<ArgumentSyntax, IParameterSymbol, SyntaxNode> target, IMethodSymbol constructor, ArgumentListSyntax argumentList, Recursion recursion)
    {
        if (constructor.ContainingType == KnownSymbols.SingleAssignmentDisposable ||
            constructor.ContainingType == KnownSymbols.RxDisposable ||
            constructor.ContainingType == KnownSymbols.CompositeDisposable)
        {
            return true;
        }

        // ASP.NET Core disposes the stream after it has written the response, the result itself is not disposable.
        if (constructor.ContainingType == KnownSymbols.FileStreamResult &&
            target.Symbol.Type == KnownSymbols.Stream)
        {
            return true;
        }

        if (!Disposable.IsAssignableFrom(target.Symbol.ContainingType, recursion.SemanticModel.Compilation) &&
            !target.Symbol.ContainingType.IsAssignableTo(KnownSymbols.IAsyncDisposable, recursion.SemanticModel.Compilation))
        {
            // Nothing disposes the instance later, but its constructor may acquire ownership of the argument, like any method.
            return OwnershipTransfer.IsTransferred(target.Symbol, recursion.SemanticModel.Compilation);
        }

        // CryptoStream owns its stream, but never disposes its transform.
        if (constructor.ContainingType == KnownSymbols.CryptoStream &&
            target.Symbol.Type == KnownSymbols.ICryptoTransform)
        {
            return false;
        }

        if (OwnershipFlag(constructor, argumentList, recursion) is { } owns)
        {
            return owns;
        }

        if (constructor.ContainingType == KnownSymbols.BinaryReader ||
            constructor.ContainingType == KnownSymbols.BinaryWriter ||
            constructor.ContainingType == KnownSymbols.StreamReader ||
            constructor.ContainingType == KnownSymbols.StreamWriter ||
            constructor.ContainingType == KnownSymbols.CryptoStream ||
            constructor.ContainingType == KnownSymbols.DeflateStream ||
            constructor.ContainingType == KnownSymbols.Attachment ||
            constructor.ContainingType == KnownSymbols.GZipStream ||
            constructor.ContainingType == KnownSymbols.BrotliStream ||
            constructor.ContainingType == KnownSymbols.ZLibStream ||
            constructor.ContainingType == KnownSymbols.ZipArchive ||
            constructor.ContainingType == KnownSymbols.BufferedStream ||
            constructor.ContainingType == KnownSymbols.StreamContent ||
            constructor.ContainingType == KnownSymbols.StreamMemoryBlockProvider ||
            constructor.ContainingType == KnownSymbols.PEReader ||
            constructor.ContainingType == KnownSymbols.ECDsaCng ||
            constructor.ContainingType == KnownSymbols.SslStream ||
            constructor.ContainingType == KnownSymbols.NegotiateStream ||
            constructor.ContainingType == KnownSymbols.TarWriter ||
            constructor.ContainingType == KnownSymbols.ResourceReader ||
            constructor.ContainingType == KnownSymbols.ResourceWriter ||
            constructor.ContainingType == KnownSymbols.XmlTextReader ||
            constructor.ContainingType == KnownSymbols.XmlTextWriter)
        {
            return true;
        }

        // HttpClient derives from HttpMessageInvoker.
        if (target.Symbol.Type.IsAssignableTo(KnownSymbols.HttpMessageHandler, recursion.SemanticModel.Compilation) &&
            constructor.ContainingType.IsAssignableTo(KnownSymbols.HttpMessageInvoker, recursion.SemanticModel.Compilation))
        {
            return true;
        }

        return DisposedByReturnValue(target, recursion) ||
               OwnershipTransfer.IsTransferred(target.Symbol, recursion.SemanticModel.Compilation);
    }

    // The parameters of the symbol that the invocation binds to match its arguments, in the reduced and in the static form of a call to an extension method.
    private static bool? OwnershipFlag(InvocationExpressionSyntax invocation, Recursion recursion)
    {
        return recursion.SemanticModel.TryGetSymbol(invocation, recursion.CancellationToken, out var method)
            ? OwnershipFlag(method, invocation.ArgumentList, recursion)
            : null;
    }

    // The flag of an extension method applies to its receiver, as to its arguments. The target is the receiver, or the invocation when the receiver is not next to it as in x?.M1().M2().
    private static bool? OwnershipFlagOfReceiver(SyntaxNode source, ISymbol symbol, Recursion recursion)
    {
        return symbol switch
        {
            IParameterSymbol { Ordinal: 0, ContainingSymbol: IMethodSymbol { IsExtensionMethod: true } }
                when source is ExpressionSyntax receiver &&
                     InvocationOn(receiver) is { } invocation
                => OwnershipFlag(invocation, recursion),
            IMethodSymbol method
                when source is InvocationExpressionSyntax invocation &&
                     OwnershipTransfer.Receiver(method) is { }
                => OwnershipFlag(invocation, recursion),
            _ => null,
        };
    }

    // A flag of the .NET conventions decides whether the constructor or method acquires ownership of its disposable argument: null when there is no flag, false when its value is not a constant.
    private static bool? OwnershipFlag(IMethodSymbol method, ArgumentListSyntax argumentList, Recursion recursion)
    {
        foreach (var parameter in method.Parameters)
        {
            if (parameter.Type.SpecialType == SpecialType.System_Boolean &&
                IsOwnershipFlag(parameter.Name, out var ownsWhen))
            {
                return EffectiveValue(parameter) is bool value &&
                       value == ownsWhen;
            }

            // PEReader and MetadataReaderProvider have a LeaveOpen option.
            if ((parameter.Type == KnownSymbols.PEStreamOptions || parameter.Type == KnownSymbols.MetadataStreamOptions) &&
                parameter.Type.GetMembers("LeaveOpen").TrySingle(out var member) &&
                member is IFieldSymbol { ConstantValue: int leaveOpen })
            {
                if (EffectiveValue(parameter) is int options)
                {
                    return (options & leaveOpen) == 0;
                }

                // The body of a method declared in source tells what it does with the stream.
                return method.DeclaringSyntaxReferences.IsEmpty ? false : null;
            }
        }

        return null;

        object? EffectiveValue(IParameterSymbol parameter)
        {
            if (argumentList.TryFind(parameter, out var argument))
            {
                return recursion.SemanticModel.SemanticModelFor(argument.Expression)?.GetConstantValue(argument.Expression, recursion.CancellationToken).Value;
            }

            return parameter.HasExplicitDefaultValue ? parameter.ExplicitDefaultValue : null;
        }
    }

    private static bool IsOwnershipFlag(string name, out bool ownsWhen)
    {
        switch (name)
        {
            case "leaveOpen":
            case "leaveInnerStreamOpen":
                ownsWhen = false;
                return true;
            case "disposeHandler":
            case "ownsSocket":
            case "ownsWebSocket":
            case "ownsStream":
            case "closeAfterWrite":
                ownsWhen = true;
                return true;
            default:
                ownsWhen = false;
                return false;
        }
    }

    // The overloads without the flag: the readers and writers of XmlDictionaryReader, XmlDictionaryWriter and JsonReaderWriterFactory own the stream, reader or writer that is their first argument, and WebSocketStream.Create with a close timeout owns its WebSocket.
    // ASP.NET Core disposes the stream of a file result after it has written the response.
    private static bool OwnsByDefault(IMethodSymbol method, IParameterSymbol parameter)
    {
        if (method.ContainingType == KnownSymbols.XmlDictionaryReader ||
            method.ContainingType == KnownSymbols.XmlDictionaryWriter ||
            method.ContainingType == KnownSymbols.JsonReaderWriterFactory)
        {
            return method.Name.StartsWith("Create", System.StringComparison.Ordinal) &&
                   parameter.Ordinal == 0;
        }

        if (parameter.Type == KnownSymbols.Stream &&
            IsFileResultFactory(method))
        {
            return true;
        }

        return method.ContainingType == KnownSymbols.WebSocketStream &&
               method.Name == "Create" &&
               method.Parameters.TryElementAt(2, out var closeTimeout) &&
               closeTimeout.Type == KnownSymbols.TimeSpan;

        static bool IsFileResultFactory(IMethodSymbol method)
        {
            return method.Name switch
            {
                "File" => method.ContainingType == KnownSymbols.ControllerBase ||
                          method.ContainingType == KnownSymbols.PageBase ||
                          method.ContainingType == KnownSymbols.PageModel ||
                          method.ContainingType == KnownSymbols.Results ||
                          method.ContainingType == KnownSymbols.TypedResults,
                "Stream" => method.ContainingType == KnownSymbols.Results ||
                            method.ContainingType == KnownSymbols.TypedResults,
                _ => false,
            };
        }
    }

    private static bool DisposedByReturnValue<TSource, TSymbol, TNode>(Target<TSource, TSymbol, TNode> target, Recursion recursion)
        where TSource : SyntaxNode
        where TSymbol : ISymbol
        where TNode : SyntaxNode
    {
        if (OwnershipFlagOfReceiver(target.Source, target.Symbol, recursion) is { } owns)
        {
            return owns;
        }

        switch (target.Symbol)
        {
            case IParameterSymbol { ContainingSymbol: IMethodSymbol method }
                when IsGuReactiveExtension(method):
                return true;
            case IMethodSymbol { ReturnsVoid: true }:
            case IMethodSymbol { ReturnType.MetadataName: "Task" }:
                return false;
            case IMethodSymbol { ReturnType: { } returnType, DeclaringSyntaxReferences.Length: 0 }:
                // we assume here, not sure it is the best assumption.
                return Disposable.IsAssignableFrom(returnType, recursion.SemanticModel.Compilation);
            case IMethodSymbol { IsExtensionMethod: true, ReducedFrom: { } reducedFrom }
                 when reducedFrom.Parameters.TryFirst(out var parameter):
                return DisposedByReturnValue(Target.Create(target.Source, parameter, target.Declaration), recursion);

            // The receiver of a member of an extension block is the parameter of the block, used in the body of the member.
            case IMethodSymbol { IsStatic: false, ContainingType.IsExtension: true } method
                when method.TryGetThisParameter(out var parameter):
                return DisposedByReturnValue(Target.Create(target.Source, parameter, target.Declaration), recursion);
            case IPropertySymbol { IsStatic: false, OriginalDefinition.ContainingType: { IsExtension: true, ExtensionParameter: { } parameter } }:
                return DisposedByReturnValue(Target.Create(target.Source, parameter, target.Declaration), recursion);
            case IFieldSymbol _:
            case IPropertySymbol _:
                return false;
        }

        if (target is { Symbol: IParameterSymbol primaryConstructorParameter, Declaration: TypeDeclarationSyntax } &&
            IsCapturedAndDisposed(primaryConstructorParameter, recursion))
        {
            return true;
        }

        if (target.Declaration is { })
        {
            using var walker = UsagesWalker.Borrow(target.Symbol, target.Declaration, recursion.SemanticModel, recursion.CancellationToken);
            foreach (var usage in walker.Usages)
            {
                if (Assigns(usage, recursion, out var fieldOrProperty) &&
                    DisposableMember.IsDisposed(fieldOrProperty, target.Symbol.ContainingType, recursion.SemanticModel, recursion.CancellationToken))
                {
                    return true;
                }

                if (IsOwnedThroughArgument(usage))
                {
                    return true;
                }
            }
        }

        return false;

        // The argument, or the wrappers around it, such as in this.writer = new Writer(new StreamWriter(stream)); and base(new BufferedStream(stream))
        bool IsOwnedThroughArgument(ExpressionSyntax value)
        {
            while (value.Parent is ArgumentSyntax argument &&
                   recursion.Target(argument) is { } argumentTarget)
            {
                // The instance under construction receives the arguments of a constructor initializer or of a primary constructor base type.
                if (argumentTarget is { Source.Parent: ArgumentListSyntax { Parent: ConstructorInitializerSyntax or PrimaryConstructorBaseTypeSyntax } argumentList, Symbol.ContainingSymbol: IMethodSymbol constructor })
                {
                    return DisposedByConstructedInstance(argumentTarget, constructor, argumentList, recursion);
                }

                if (!DisposedByReturnValue(argumentTarget, recursion, out var wrapper))
                {
                    return false;
                }

                if (IsKeptInDisposedMember(wrapper) ||
                    Returns(wrapper, recursion))
                {
                    return true;
                }

                value = wrapper;
            }

            return false;
        }

        // this.writer = new StreamWriter(stream); the wrapper owns the argument, and the instance disposes the wrapper.
        bool IsKeptInDisposedMember(ExpressionSyntax wrapper)
        {
            return Assigns(wrapper, recursion, out var fieldOrProperty) &&
                   DisposableMember.IsDisposed(fieldOrProperty, target.Symbol.ContainingType, recursion.SemanticModel, recursion.CancellationToken);
        }

        // A parameter of a primary constructor that the Dispose method disposes, directly or through a positional record property, is owned by the created instance.
        static bool IsCapturedAndDisposed(IParameterSymbol parameter, Recursion recursion)
        {
            if (InitializesPositionalProperty(parameter, recursion.CancellationToken, out var positionalProperty) &&
                DisposableMember.IsDisposed(positionalProperty, parameter.ContainingType, recursion.SemanticModel, recursion.CancellationToken))
            {
                return true;
            }

            using var walker = DisposeWalker.Borrow(parameter.ContainingType, recursion.SemanticModel, recursion.CancellationToken);
            return walker.IsMemberDisposed(parameter);
        }

        static bool IsGuReactiveExtension(IMethodSymbol method)
        {
            return method is { IsExtensionMethod: true, ContainingType.ContainingNamespace: { MetadataName: "Reactive", ContainingNamespace.MetadataName: "Gu" } }
                          or { IsExtensionMethod: true, ContainingType.ContainingNamespace: { MetadataName: "Reactive", ContainingNamespace: { MetadataName: "Wpf", ContainingNamespace.MetadataName: "Gu" } } };
        }
    }
}
