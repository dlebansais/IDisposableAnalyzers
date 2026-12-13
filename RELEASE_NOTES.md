#### 5.1.1

* **False positives.**
  * IDISP001 and IDISP003 accept `x is object` and `x is not object` as null checks, like `x is not null` and `x is null`.
  * IDISP003 is no longer reported for `LazyInitializer.EnsureInitialized(ref this.value, ...)` when another method also assigns the member: it assigns only a member that has no value.
  * IDISP001 and IDISP004 no longer report the result of a library, interface or abstract method that returns by reference: it is a variable that exists already.
  * IDISP007 is no longer reported for a struct returned by a static property of a library: each reader has its own copy. A property that has a setter, or that returns by reference, is still reported.

#### 5.1.0

Methods without a body are judged by their name, and a fifth review of the analyzers found 54 problems, all fixed with regression tests: 4 crashes or very slow analyses, 37 false positives, 5 missed leaks and 8 wrong code fixes. Most code gets fewer diagnostics. These can be new in existing code:

* IDISP001, IDISP002, IDISP004 and IDISP006 for a value returned by an interface, abstract or `extern` method named `Create...` or `Open...`, and for one returned by a static library method named `Parse...`, `Load...` or `From...`, such as `JsonDocument.Parse`.
* IDISP001 for a value assigned with `??=`, and for a wrapper that replaces the value it wraps, as in `stream = new GZipStream(stream, mode);`, when nothing disposes it.
* IDISP003 for a value that replaces one disposed only in a branch that leaves the method, and for a value created after the call to a method that disposed the previous one, then replaced without being disposed.
* IDISP011 for a value returned after `Close()` or after `using (stream) { }`.

The changes:

* **Methods without a body.**
  * An interface, abstract or `extern` method declared in source, such as a `[DllImport]` method that returns a `SafeHandle`, is taken for one that creates the value it returns when its name starts with `Create` or `Open`, as for a method of a library ([#521](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/521)). Code that does not dispose a value returned by such a method gets new diagnostics, mainly IDISP001, IDISP002, IDISP004 and IDISP006. Other names, such as `Get`, are not reported, and IDISP004 no longer reports them when the call is an argument.
  * The name must start with the whole word: `CreatedItem` and `OpenedFile` do not count.
  * The value is also created when another method, property, local function or async method declared in source returns the result of the call, and when the method returns a tuple: each disposable element is created.
* **Crashes and speed.**
  * IDISP015 no longer throws an exception (AD0001) when a method returns the result of a method in another file that creates the value in a local.
  * A chain of more than a thousand calls, such as `builder.Add(x).Add(y)`, no longer overflows the stack, which stopped the compiler.
  * The analysis time no longer explodes for methods that call each other and have `out` or `ref` parameters, or return the results of each other, as in a generated parser.
  * The analysis time of IDISP007, IDISP016 and IDISP017 no longer grows with the square of the size of a large table of objects in a field initializer.
* **False positives: libraries.**
  * IDISP001 and IDISP004 accept `Close()` on a `Stream`, `TextReader`, `TextWriter`, `BinaryReader` or `BinaryWriter`, as in `File.Create(path).Close()`.
  * IDISP001 and IDISP004 accept a value given to `ChannelWriter<T>.WriteAsync` or `TryWrite`, `TaskCompletionSource<T>.SetResult` or `TrySetResult`, `PriorityQueue<TElement, TPriority>.Enqueue`, the add methods of `LinkedList<T>`, `AddRange` of a collection, or a `KeyValuePair<TKey, TValue>` that is returned or stored.
  * `PEReader` and `MetadataReaderProvider` own the stream they are given, unless the `LeaveOpen` option is passed (IDISP001, IDISP004).
  * The transaction returned by `GetDbTransaction` of Entity Framework Core, the client returned by `IHttpClientFactory.CreateClient`, and the result of `JsonElement.EnumerateArray` and `JsonElement.EnumerateObject` do not have to be disposed.
  * IDISP004 is no longer reported for a call that configures or checks a substitute of NSubstitute, such as `factory.Create().Returns(x)`, or for a created task passed to `AsTask`, `Task.WhenAll` or `ContinueWith` when its value is used. A value lost through `ValueTask<T>.AsTask` is now reported by IDISP001 on the local that gets it.
* **False positives: IDISP001.**
  * A local is not reported when another local for the same instance disposes it, returns it or gives it away, as in `using var file = File.OpenRead(path); Stream stream = file;` or `last?.Dispose(); last = current;`. IDISP003 is not reported either for the second variable.
  * When the condition of an `if` statement creates the value, as in `if (TryOpen(path, out var stream))`, only the branch that runs then has to handle it.
  * A condition can give the value away, as in `if (Interlocked.CompareExchange(ref this.source, next, null) is null)`, when the other path disposes it.
  * A local can be returned, disposed or given away under a condition that is false only when it is null, such as `x is not null || timeout`, or in the `else` branch of `if (x is null)`.
  * A local can be given to the constructor of a type declared in source that wraps it in a member it disposes, as in `this.writer = new StreamWriter(stream);`, or that passes it to such a constructor with `base(stream)` or `this(stream)`.
* **False positives: IDISP003.**
  * The previous value can have another owner: the new value that wraps it, as in `stream = new GZipStream(stream, mode)`, or a reader, a collection or a member that received it before. With `leaveOpen: true`, it is still reported.
  * The previous value can be moved to a local that is then disposed, returned or given away, such as in a `Detach` method.
  * The previous value can be disposed by `using (stream) { }`, by a static method for a static member, or by a helper that receives it by `ref`, such as `Release(ref stream)`.
  * A condition can say that the previous value is null: in an `else` branch, in an `if`, `switch` or `try` statement nested in the null check, in a loop that checks the value, or in `x = x is null ? Create() : x`.
  * A `ref` argument is not reported when the method, declared in source, does not assign it, or assigns it only when it is null. `Volatile.Read` only reads its argument.
  * A constructor is not reported because of a value assigned by another constructor when the type creates an instance of itself.
* **False positives: test classes.**
  * IDISP003 and IDISP006 accept a cleanup method that sets the member to null after disposing it, and a setup method that assigns the member in several branches or through a private method.
  * IDISP003 and IDISP006 know `InitializeAsync` and `DisposeAsync` of `IAsyncLifetime` in xUnit 2 and 3.
  * A member assigned in a `[TestInitialize]` method of MSTest can be disposed in `Dispose` or `DisposeAsync` (IDISP002, IDISP003), and so can one assigned in `[OneTimeSetUp]` of NUnit (IDISP003).
* **False positives: other rules.**
  * IDISP002 and IDISP006 accept a member disposed in an override of `DisposeAsyncCore` that `DisposeAsync` of the base type calls. When the override does not dispose the member, IDISP002 is reported instead of IDISP006, and its code fix adds the call to the override.
  * IDISP007 is no longer reported for a static property declared in source that creates a new value on each read, for `using (field)` on a static member in a static method of its type, or for a value created by an implicit user-defined conversion.
  * IDISP010 is no longer reported for an abstract override of `Dispose`.
  * IDISP011 is no longer reported for a value disposed in a branch that leaves the method or the loop, or replaced by null or another value before the return.
  * IDISP015 is no longer reported for a method that only returns the result of a method that creates and caches its value through a local.
  * IDISP016 is no longer reported for a `catch` clause that only disposes the value again or compares it with null, or when nothing can throw after the dispose in the `try` block.
  * IDISP017 is no longer reported for an early `Dispose` of a local declared with `using`, or when a method without a body can have accepted the local, as in `if (pool.TryReturn(x)) { return; } x.Dispose();`. The code fix disposed the instance that the method kept.
* **Code fixes.**
  * The using fix of IDISP001 is no longer offered when its result would not compile or would dispose a value still in use: a local that is assigned again, passed by `ref` or `out`, read after the block, returned, stored or given away, an `out` or `ref` argument of a call that is not the condition of an `if` statement, and a local whose type is not disposable. The one of IDISP004 is no longer offered when the result is kept in a member or in a local that is used after the block.
  * The fix of IDISP003 is no longer offered when the statement reads the previous value, as in `this.stream = File.OpenRead(this.stream.Name)`.
  * Fix All of IDISP017 no longer throws an exception when the statements of two disposed locals overlap. The fix keeps comments and directives, and is not offered when an `#if` contains only the declaration or only the dispose call.
  * The fix of IDISP025 and IDISP026 that seals a type keeps the comments and directives before the members it changes, and handles events, indexers, constructors and `private protected` accessors.
  * The fixes that implement `IDisposable` add braces to a type declared without a body, such as `class C : IDisposable;`.

#### 5.0.1

A review of the ownership transfer features added in 5.0.0. All the problems it found are fixed, with regression tests. Code that uses `[AcquireOwnership]` or an `IDisposableAnalyzers.json` file can get new diagnostics, and so can object initializers (IDISP003) and calls with a flag such as `leaveOpen` (IDISP004).

* **Crash.** Deeply nested JSON in `IDisposableAnalyzers.json` no longer overflows the stack, which stopped the compiler or the IDE. Objects and arrays can be nested at most 64 levels deep, and IDISP027 reports a deeper file.
* **Ownership transfer**, declared by the attribute or by an entry of the file. See [Ownership transfer](documentation/OwnershipTransfer.md).
  * A transfer declared on an interface member, or on a virtual or abstract member, also applies to its implementations and overrides.
  * It works for the members of C# 14 extension blocks and the receiver of a block, for an extension method called with `?.`, for the parameters of an indexer, and for the constructors of types that are not disposable.
  * A positional parameter of a record that acquires ownership also applies to its property, so IDISP007 is no longer reported when the record disposes it.
  * IDISP002 and IDISP006 check an auto-property that acquires ownership, and a primary constructor parameter that acquires ownership and is stored by the type.
  * IDISP003 reports a parameter that acquires ownership and is assigned again before it is disposed, and IDISP016 one that is used after it is disposed.
* **The `IDisposableAnalyzers.json` file.**
  * An entry on an `out` or `ref` parameter is ignored and reported by IDISP027, like the attribute.
  * The `.set` form of an entry also matches an `init` accessor.
  * A `//` comment ends at a lone carriage return, a byte order mark is only accepted at the start of the file, and a misspelled literal has a clearer message.
* **The .NET ownership flags**, such as `leaveOpen`.
  * A flag can be any constant, such as a `const` field, and not only `true` or `false`.
  * The flag is read when an extension method is called on its receiver, and IDISP004 no longer reports a value created in a call that acquires it through a flag.
  * IDISP004 reads the flag of the constructors and methods declared in source, as IDISP001 does: it reports `new Wrapper(new A(), leaveOpen: true)`, unless the caller has access to the value, for example through a property of the wrapper.
  * `TarWriter`, `HttpMessageInvoker`, `ResourceReader`, `ResourceWriter`, `XmlTextReader`, `XmlTextWriter` and the `XmlDictionaryReader` factory methods own what they are given without a flag.
  * A `CryptoStream` never disposes its `ICryptoTransform`, so IDISP001 and IDISP004 report a transform created for it.
* IDISP003 is no longer reported for an object initializer, such as `new P { Content = new A() }`, written inside the type it creates.
* IDISP003 knows what a new instance holds before its object initializer runs: only what the initializer of the member and the constructor that is called have assigned. It is also reported when the constructor, the setter or the `init` accessor of the property has a body, and no longer because of another constructor.
* IDISP003 is no longer reported for a `with` expression, such as `this with { Content = new A() }`: the original keeps its value. The exception is a copy constructor that creates the value, which is lost. In the copy constructor of a record, the initializers of the members no longer count, because it does not run them.
* IDISP002 and IDISP006 accept a member created by its initializer or by the constructor and disposed in an NUnit `[OneTimeTearDown]` or an MSTest `[TestCleanup]` method, which run once for each instance: the fixture does not need to implement `IDisposable`. NUnit's `[TearDown]` is still not enough, because the tests share the instance by default.
* **False positives reported upstream**, in the [issues of the original project](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues).
  * IDISP010 no longer asks for a call to an abstract base method, such as the `Dispose(bool)` of `MemoryManager<T>` ([#575](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/575)).
  * IDISP001 and IDISP004 know that ASP.NET Core disposes the stream of a file result: `Results.Stream`, `Results.File`, the same methods of `TypedResults`, the `File` method of controllers and Razor pages, and `FileStreamResult` ([#535](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/535), [#586](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/586)).
  * IDISP001 and IDISP004 no longer report `GetDbConnection` of Entity Framework Core: the context owns the connection ([#573](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/573)).
  * IDISP001 accepts a value created and then handled in the same branch of an `if` statement, for example given to a field with `Interlocked.CompareExchange`: the other branch has nothing to dispose ([#515](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/515)).
  * IDISP001 and IDISP004 no longer report a library method whose name starts with `GetOr`, such as `GetOrCreate`, `GetOrAdd` or `GetOrSet`: it returns a value that a cache keeps ([#552](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/552)).
  * A library method that returns its own type argument as nullable, such as `cache.Get<Image>(key)` or `dictionary.GetValueOrDefault(key)`, is no longer taken for one that creates the value. The same was already true without the `?`.
  * IDISP002, IDISP003 and IDISP006 accept a member of a WPF `Application` that is disposed in `OnExit` ([#578](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/578)).
  * IDISP013 is no longer reported for a task that a static readonly field or a static get-only property holds ([#512](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/512)).
* **Package.** The `install.ps1` and `uninstall.ps1` scripts, only used by `packages.config` projects, are removed.

#### 5.0.0

First release of the fork on Roslyn 5, for Visual Studio 2026 and the .NET 10 SDK.

* **Gu.Roslyn.Extensions.** The analyzers depend on [Gu.Roslyn.Extensions](https://github.com/GuOrg/Gu.Roslyn.Extensions), also by Johan Larsson (MIT license), which is no longer maintained. Its source (version 0.17.1) is now part of this repository, with the unused files removed.
* **Toolchain.** The tests and sample projects target .NET 10 and Roslyn 5. The analyzers reference Roslyn 5.0, so they run in Visual Studio 2026 and with the .NET 10 SDK. The code fixes moved to their own assembly, and the NuGet package is built by a dedicated project.
* **Fixes from other forks.** Five fixes come from [IDisposableAnalyzers.Reloaded](https://github.com/GioAbq/IDisposableAnalyzers.Reloaded) by Jan Abramek, with their tests:
  * IDISP004 no longer reports an enumerable created in a `foreach` expression. This fix includes upstream pull request [#574](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/pull/574) by [Corniel](https://github.com/Corniel).
  * The analyzers no longer crash on function pointer calls or on multi-targeted compilations.
  * IDISP003 no longer reports a `using var` captured before a reassignment.
  * IDISP013 no longer reports an awaitable inside a lambda.
  * IDISP004 no longer reports `TcpClient.GetStream`.

  A test for `DisposeWith` in System.Reactive 6.1 also comes from that fork.

  The support for types that implement only `IAsyncDisposable` starts from a fix by [Bouke Haarsma](https://github.com/Bouke) in [his fork](https://github.com/Bouke/IDisposableAnalyzers/tree/async-disposable), with its tests.

  The handling of `CancellationToken.Register` answers an issue raised by [ycherkes](https://github.com/ycherkes) in [his fork](https://github.com/ycherkes/IDisposableAnalyzers/tree/ycherkes/fix-cancellation-token-registration), which made every registration a creation.
* **Bug fixes.** A systematic review of the analyzers found 43 problems, each now covered by regression tests: one code fix crash, 19 false positives, 14 missing diagnostics, 6 code fixes that produced wrong code, and 3 follow-ups. Two of them turned out to be already fixed and only gained tests.
* **Tests.** The tests run on NUnit 5 and Microsoft.Testing.Platform, with the classic NUnit assertions replaced by `Assert.That`. This revealed tests that had never run: a test missing its `[Test]` attribute, and 16 tests in a generic fixture that NUnit 4 did not discover. They now run and pass. A `DisposeWith` test ignored since 2020 now passes too.
* **Dependencies.** The packages are on their latest versions, and the vulnerable ones are gone. Entity Framework Core is held back on purpose on version 10, the last for .NET 10. The build is free of warnings.
* **Documentation.** The pages of IDISP009, IDISP010, IDISP012, IDISP024 and IDISP025 were empty templates. They now explain each rule, with examples.
* **Visual Studio extension.** The VSIX installs in Visual Studio 2026, on x64 and Arm64.
* **New C# features.** The analyzers now understand the features of C# 11 to 14:
  * **Primary constructors and positional records.** A type that disposes a constructor parameter, directly or through a member initialized from it, owns the argument passed to it, so IDISP001 and IDISP004 no longer report that argument. A type that only reads the parameter is still reported.
  * **Partial members.** The body of a partial constructor, method or property is read from its implementing declaration. IDISP002 also finds a member assigned in a constructor declared in another part of a partial type.
  * **The `field` keyword.** A property whose accessors use `field`, such as a lazy `get => field ??= new()`, is analyzed like an auto-property by IDISP002, IDISP003, IDISP006 and IDISP008, and by their code fixes.
  * **Collection expressions.** They are handled like array and collection initializers: a local stored through a collection expression is not reported, a created element of a discarded one is, and a collection expression of a disposable type, including a `[CollectionBuilder]` type, is a creation.
  * **Extension blocks.** A `Dispose`, `Dispose(bool)` or `DisposeAsync` declared in an extension block is not the dispose method of a type (IDISP009, IDISP023). A member that returns its receiver, such as the `DisposeWith` of ReactiveUI 28, is recognized in source and in compiled assemblies, also in its static form. The tests and samples now use ReactiveUI 28, and a compiled stand-in keeps the tests of the `DisposableMixins.DisposeWith` of older versions, which the analyzers still recognize. Its `DisposeWith()` and `DisposeWith(Action)` overloads, which return a new disposable that owns the receiver, are recognized as such: the receiver is owned by the returned wrapper, and IDISP001 reports the wrapper when it is not disposed.
  * **User-defined operators.** An operator receives its operand like a method receives an argument, for C# 14 instance compound assignment operators such as `void operator +=(Stream stream)` and for static operators (IDISP001, IDISP004, IDISP007). An operator or an explicit conversion that wraps its operand, such as `=> new Wrapper(stream)`, takes ownership of it like a constructor: IDISP001 reports the result and not the operand, and IDISP004 reports both the ignored result and the created operand it owns. The C# 14 instance `++` and `--` operators already work without changes, and tests cover them.
  * **Ref structs.** A type parameter that `allows ref struct` is disposable when one of its constraints is. The pattern `Dispose` of a ref struct, such as the `Lock.Scope` returned by `Lock.EnterScope()`, is a dispose call for IDISP001, IDISP016 and IDISP017. A `lock` statement on a `Lock` stays silent.
* **Design changes.**
  * A type that implements only `IAsyncDisposable` is now disposable in every rule, disposed by `await using` or `DisposeAsync`. The using code fix writes `await using` in an async function and is not offered elsewhere. IDISP006 asks to implement `IAsyncDisposable` for such a member, and in a type that implements both interfaces, the member only needs to be disposed in `DisposeAsync`.
  * The `CancellationTokenRegistration` returned by `CancellationToken.Register` or `UnsafeRegister` is now a created value (IDISP001, IDISP002, IDISP004, IDISP006), except on `CancellationToken.None`, on `default`, or on the `Token` of a local `CancellationTokenSource` disposed in the same method, directly or through a local copy of the token, the common idiom that stays silent.
* **More bug fixes.** Testing the new features revealed older gaps, now fixed:
  * IDISP004 checks the arguments passed to a base constructor, through `base(...)`, `this(...)` or the base type of a primary constructor.
  * IDISP012 reports an expression-bodied indexer that returns a created value.
  * IDISP004 reports a created value passed to a method that only returns it, such as `E.Fluent(File.OpenRead(path));`, when the result is ignored. This also covers the static form of an extension method.
  * A method, operator or conversion that returns a target-typed `new(...)`, such as `=> new(stream)`, now creates a value, like one that returns `new Wrapper(stream)`. IDISP004 also reports a created value passed to a method that wraps it in its return value, when the result is ignored.
  * IDISP001 reports a local assigned from a method declared in source that returns its created receiver, such as `var s = new MemoryStream().Fluent();`.
  * IDISP001 no longer reports a local passed later to any `DisposeWith`, or a value passed to `ImmutableArray.Create`, to a wrapper that copies its collection parameter before storing it, or to such a wrapper held in a `using` local.
  * The dispose member fix no longer writes `?.Dispose()` for a field of a value type. It also writes `this.x.Dispose()` rather than `this.x?.Dispose()` for a member that cannot be null when nullable reference types are enabled in the project: it saw them only when enabled by a `#nullable` directive.
* **Second review.** Another systematic review found 51 more problems, now fixed and covered by regression tests. Four of them were already fixed and only gained tests.
  * False positives:
    * `BufferedStream`, `BrotliStream`, `ZLibStream`, `ZipArchive` and `StreamContent` own the stream they are given, like `GZipStream` and `StreamReader` (IDISP001, IDISP004).
    * A created local assigned to an `out` or `ref` parameter, returned inside a collection, or handed off as `x!` is no longer reported by IDISP001. `ValueTask.FromResult` passes its argument through, like `Task.FromResult`.
    * IDISP003 accepts `Interlocked.Exchange(ref x, null)?.Dispose()` and a `Dispose` call on a pattern variable, such as `if (x is { } old) old.Dispose();`, as disposing the old value.
    * IDISP002 accepts the `Dispose` of a test fixture as the cleanup of a member assigned in `[OneTimeSetUp]`.
    * IDISP023 no longer reports a type name, such as a P/Invoke class, in a helper called from a finalizer. IDISP021 and IDISP022 no longer count a `Dispose(x)` call on another object, such as `Timer.Dispose(WaitHandle)`.
    * IDISP005 is not reported when an override or an interface, such as `ICloneable.Clone`, imposes the return type.
    * `SslStream` and `NegotiateStream` own their inner stream, unless `leaveInnerStreamOpen` is true. A member of a C# 14 extension block that wraps its receiver takes ownership of it, like a classic extension method.
    * IDISP003 accepts `x = x ?? Create()`, a guard written `if (x is { }) return;`, a local taken from `Interlocked.Exchange` and then disposed, and a pattern variable of a `switch` that is disposed. It also follows a call to a helper of the same object, such as `this.Close();`, that disposes the member before it is reassigned.
    * IDISP014 accepts an `HttpClient` assigned lazily to a static member with `??=`, `x = x ?? new HttpClient()` or `x ?? (x = new HttpClient())`.
    * The cleanup of a test fixture is found in every part of a partial class, and the `DisposeAsync` of a fixture counts as the cleanup of a member assigned in `[OneTimeSetUp]`. IDISP025 and IDISP026 are reported once per partial class.
  * Missing diagnostics:
    * IDISP001 reports disposables created in a tuple and deconstructed into locals, and a local initialized with a target-typed conditional or switch expression. IDISP005 and IDISP012 report a created value returned through a conditional or switch expression, and IDISP011 a disposed local returned that way.
    * IDISP007 reports `await using (x.ConfigureAwait(false))` on an injected value. IDISP004 reports a creation discarded by a lambda converted to a `void` delegate, when the method it is passed to is in the same project. IDISP026 finds an explicit `IAsyncDisposable.DisposeAsync`. IDISP023 checks `Dispose(x)` calls on other objects.
    * In top-level statements, IDISP016 and IDISP017 are reported, IDISP004 now runs, and IDISP001 reports a local disposed on one branch only.
    * `await ValueTask.FromResult(x)` is followed back to `x`, like `Task.FromResult`.
    * `Interlocked.Exchange` and `CompareExchange` assign the member passed by `ref`, so IDISP002, IDISP006 and IDISP008 see it, and IDISP003 reports an `Interlocked.Exchange` that stores a created value and discards the previous one.
    * IDISP015 reports a method that returns either a member it owns or a new instance, not only an injected member. IDISP001 follows an implicit user-defined conversion that creates a disposable, like an explicit cast.
  * Code fixes:
    * The dispose member fix in a `DisposeAsync` that is not async awaits the task it returned, or drops a final return of a completed task, before it adds the awaited call. A member that implements only `IDisposable` gets a `Dispose()` call instead of a cast to `IAsyncDisposable`.
    * The IDISP017 fix declares a moved `var` local with a non-nullable type when its value is never null.
    * The seal fix is not offered for a class that has derived classes, and the IDISP004 fixes only when the statement is disposable, avoiding `using (Console.WriteLine(...))`.
    * In top-level statements, the using fixes are offered for IDISP001 and IDISP004, and the IDISP003 fix no longer crashes.
    * The IDISP017 fix works in a `switch` section, and the IDISP010 fix is offered for an expression-bodied `Dispose`.
* **Third review.** A review of the changes above found 42 problems, all fixed with regression tests. Most of them were in the new code and never released; these 13 were older:
  * The analyzers no longer crash (AD0001) when a `partial class Program` sits next to top-level statements.
  * IDISP003 is no longer reported on `this.x ?? (this.x = Create())`, or on a top-level local disposed and then reassigned.
  * The analysis of a long sequence of dispose and reassign of one variable no longer slows down with the cube of its length.
  * Code fixes: Fix All for "Add using to end of block" no longer crashes on consecutive statements; the IDISP003 fix works in an expression-bodied local function and in an `async` expression body; the IDISP002 fix no longer writes `await (throw ...)` in a stub `DisposeAsync`, and finds the implementation of a partial `TearDown`, where it also stops a false IDISP002; the seal fix is not offered for a partial class whose other parts have members it would have to change.
  * More code fixes: the IDISP003 fix writes `.Dispose()`, not `?.Dispose()`, for a value of struct type; the IDISP017 fix is no longer offered for a declaration of several variables, or when it would have to move a `Span` local initialized with `stackalloc`.
* **Fourth review.** A review of the third review's fixes found 27 more problems, all fixed with regression tests. Besides 10 problems in the new code, it found older code fix problems:
  * The IDISP003 fix no longer crashes when the assignment is nested in a local initializer, a loop condition, an interpolation or an `init` accessor, keeps `async` and the returned value of an expression lambda, and writes `.Dispose()` for a parenthesized struct member or a `ref struct` with a pattern `Dispose`.
  * The IDISP002, IDISP003 and IDISP010 fixes are no longer offered in a `Dispose` or `TearDown` stub whose body only throws.
  * "Add to new CompositeDisposable" is only offered in a constructor, where its `readonly` field can be assigned.
  * The using fixes are no longer offered when a later `goto` jumps back over the declaration, or when a local function declared after the dispose uses the local; IDISP017 is no longer reported for a local that a deconstruction reassigns after the dispose.
  * The seal fix also makes protected nested types private, and turns `protected internal` into `internal` and `private protected` into `private` instead of writing invalid modifiers, and drops an accessor modifier that the new property accessibility makes invalid.
* **Tuples.** A tuple is handled as several variables, so each created element is followed separately, through `pair.Item1` or a named element:
  * IDISP001 reports a tuple local, initialized with a tuple literal, `Tuple.Create`, `new Tuple<...>` or a method returning a tuple, when a created element is neither disposed nor handed off. Returning, passing, storing, deconstructing or capturing the whole tuple hands off every element. Deconstructing a tuple returned by a method checks each local.
  * IDISP002, IDISP006 and IDISP008 check a tuple field or property element by element, whether the tuple is assigned as a whole or one element at a time. The dispose member fix writes one dispose statement for each element.
  * IDISP003 reports a created element reassigned without being disposed first.
  * IDISP016 reports an element used after it is disposed, also through `Value` of a nullable tuple, until the element is replaced, including through a `ref` argument.
  * For a method without source, the signature rules that decide whether it creates the value it returns are applied to each element type.
* **New features.**
  * Ownership transfer, see [Ownership transfer](documentation/OwnershipTransfer.md). Code and files written for the 4.x versions of this fork keep working.
    * The `[AcquireOwnership]` attribute marks a parameter, including the `this` parameter of an extension method, or a property, whose receiver acquires ownership of the disposable passed to it. The package adds its source to each project as an internal class, replacing the `dlebansais.IDisposableAnalyzers.Attributes` package, whose attribute is still recognized. Setting `IDisposableAnalyzersAnalysis` to `false` keeps only the attribute, for a library that declares ownership transfers without being analyzed; setting `IDisposableAnalyzersAttributes` to `false` removes it.
    * An `IDisposableAnalyzers.json` file added to the project as an additional file declares the same for constructors, methods and property setters you cannot change. The `debug_file_path` setting is ignored.
    * A method or type that acquires ownership is checked as if it had created the value: IDISP002, IDISP003 and IDISP006 apply to it, and a setter that acquires ownership must dispose the value it replaces.
    * The `bool` parameters of .NET that decide who disposes are read in methods too, such as `Encoding.CreateTranscodingStream(stream, ..., leaveOpen: true)`, which was assumed to always own its stream, and the flags `ownsSocket`, `ownsWebSocket`, `ownsStream` and `closeAfterWrite` are recognized besides `leaveOpen` and `disposeHandler` (`NetworkStream`, `WebSocketStream`, `XmlDictionaryWriter`, `JsonReaderWriterFactory`, `ResourceWriter`). The `XmlDictionaryWriter` and `JsonReaderWriterFactory` writers without the flag, and `WebSocketStream.Create` with a close timeout, own their argument.
    * New rule IDISP027 reports problems in the file (invalid JSON, invalid entries, entries whose `assembly` does not match, which are still applied as before) and the attribute on an `out` or `ref` parameter, where it is ignored.
  * IDISP017 now suggests `await using` for an awaited `DisposeAsync()` call, under the same conditions as for `Dispose()`. With `ConfigureAwait`, the code fix keeps it by writing `await using (stream.ConfigureAwait(false))`, and adds `using System.Threading.Tasks;` when needed. Upstream issue [#204](https://github.com/DotNetAnalyzers/IDisposableAnalyzers/issues/204) had silenced the rule for this code, when only a plain `using` could be suggested.
  * The fixes of IDISP002 and IDISP003 in a test class now dispose a member that implements only `IAsyncDisposable` in its cleanup method, with `await`. A `void` cleanup method becomes `async Task` when nothing depends on its signature, and a missing `TearDown` is created as `async Task`.
  * A field or property declared as `object` that holds only values implementing just `IAsyncDisposable` is now handled as async-only: IDISP006 asks for `IAsyncDisposable`, IDISP002 expects it in `DisposeAsync` only, and the fixes await `DisposeAsync` through a cast instead of writing a `Dispose` call that would do nothing.

#### 4.0.7
BUGFIX: Handle target typed new

#### 4.0.6
BUGFIX: Handle ref struct
BUGFIX: Handle target typed new

#### 4.0.5
BUGFIX: Handle ValueTask
BUGFIX: awaited in expression

####  4.0.3
* BUGFIX: Handle recursive builder

#### 4.0.2
* BUGFIX: IDISP007 when disposing static member in static context

#### 4.0.1
* BUGFIX: IDISP007 false warning when using Rx
* BUGFIX: IDISP016 false warning when foreach
* BUGFIX: Handle leaveOpen when AsyncDisposable
* BUGIX: Handle top level statements.

#### 4.0.0
* BREAKING: For VS2022+ now.
* BUGFIX: AD0001 -> Could not load file or assembly

#### 3.4.15
* BUGFIX: IDISP005 with ServiceDescriptor
* BUGFIX: IDISP004 when DisposeWith

#### 3.4.14
* BUGFIX: IDISP005 should not warn in Assert.Throws.
* BUGFIX: Handle function pointer.

#### 3.4.13
* BUGFIX: Specialcase Gu.Reactive extension methods.

#### 3.4.12
* BUGFIX: When leaveOpen has default value

#### 3.4.11
* BUGFIX IDISP023 handle trivial and.
* BUGFIX IDISP023 when chained constructors
* BUGFIX IDISP001 when if statement.
* BUGFIX IDISP004 when chained leave open.

#### 3.4.10
* BUGFIX: Handle using in loop

#### 3.4.9
* BUGFIX: IDISP023 Allow touching static reference types.
* BUGFIX: AD0001: Analyzer 'IDisposableAnalyzers.LocalDeclarationAnalyzer

#### 3.4.8
* BUGFIX: Don't use Roslyn's SymbolEqualityComparer

#### 3.4.7
* Can't repro issues, thinking maybe the 3.4.6 release used wrong binaries.

#### 3.4.6
* BUGFIX: IDSP007 when using declaration.
* BUGFIX: Figure out chained calls.

#### 3.4.5
* FEATURE: Handle switch expression.
* BUGFIX: Figure out await in more places.
* BUGFIX: Tweak assumptions about binary symbols.
* BUGFIX: Handle Interlocked.Exchange

#### 3.4.4
* FEATURE: Handle some common uses of reflection.

#### 3.4.3
* Special case ConnectionFactory.CreateConnection
* BUGFIX: Handle chained calls
* BUGFIX: Cast and dispose correctly.

#### 3.4.2
* Handle some regressions in Roslyn 3.7

#### 3.4.1
* Publish with binaries.

#### 3.4.0
* FEATURE: Handle DisposableMixins.DisposeWith
* BUGFIX: IDISP025 when abstract dispose method.
* BUGFIX: IDISP006 when explicit implementation.

#### 3.3.0
* FEATURE: Initial support for AsyncDisposable

#### 3.1.0
* BUGFIX IDISP005 when local function.
* BUGFIX IDISP024 don't call SuppressFinalize if sealed and no finalizer.
* BUGFIX IDISP025 seal disposable.

#### 2.1.2
* BUGFIX IDISP011: when disposing before foreach.
* BUGFIX IDISP003 should not warn when reassigning after dispose.
* BUGFIX IDISP002 & IDISP006 should not warn when assigned with created and injected.
* BUGFIX IDISP023: when disposing members.

#### 2.1.1
* BUGFIX: File.ReadAllText does not create a disposable.

#### 2.1
* New analyzer: IDISP018.
* New analyzer: IDISP019.
* New analyzer: IDISP020.
* New analyzer: IDISP021.
* New analyzer: IDISP022.
* New analyzer: IDISP023.

#### 2.0.7
* BUGFIX: IDISP003 in loops.
* BUGFIX: Generate SuppressFinalize when virtual.

#### 2.0.6
* BUGFIX: IDISP003 figure out when assigned in switch.
* IDISP003 should not warn when assigning out parameter in if return.

#### 2.0.5
* IDISP004 warn on explicit discard.
* IDISP017 when disposing in finally.
* IDISP003 when assigning in loop.

#### 2.0.4
* BUGFIX: IDISP003 detect disposal of previous instance copied to local.
* BUGFIX: IDISP015 when returning from value from dictionary.
* FEATURE: Understand NOP disposable.

#### 2.0.3.3
* BUGFIX: IDISP013 ignore NUnit ThrowAsync
* BUGFIX: Code fix for IDISP001 doubles the indentation
* BUGFIX: Code fix for IDISP002 when calling base.Dispose(disposing)
* BUGFIX: IDISP006 should not warn when overriding Dispose(disposing)

#### 2.0.3
* BUGFIX: Handle extension methods in binary references better.

#### 2.0.1
* BUGFIX: INPC013 return early & return null.
* FEATURE: New analyzers & fixes.

#### 2.0.1
* BUGFIX: Handle recursion.

#### 2.0.0
* FEATURE: Support C#7.

#### 1.0.0
* Bugfixes

#### 0.1.4.4
* FEATÙRE: IDISP014 check that HttpClient is assigned to static field or property.
* BUGFIX: IDISP001 handle dispose in lambda closure.
* BUGFIX: IDISP004 handle properties.

#### 0.1.4.4
* BUGFIX: IDISP011 handle recursion.
* BUGFIX: IDISP011 handle yield return.
* BUGFIX: IDISP003 handle lambda.

#### 0.1.4.3
* BUGFIX: IDISP004 handle CompositeDisposable.Add.

#### 0.1.4
* PERFORMANCE: Merged many analyzers doing the same expensive analysis to fewer.
* BUGFIX: IDISP004 nag on argument to invocation.
* BUGFIX: IDISP003 handle lazy properties.
* BUGFIX: Generate correct code for disposing explicit disposable.
* BUGFIX: IDISP004 nag on chained invocation.
* BUGFIX: IDISP004 default warning.
* FEATURE: IDISP0011 Don't return disposed instance
* FEATURE: IDISP0011 Property should not return created disposable

#### 0.1.3.1
* BUGFIX: Don't nag about implementing IDisposable if disposing in teardown
* FEATURE: Codefix suggesting generate dispose in teardown for dispose before reassigning.

#### 0.1.3
* BUGFIX: Handle dispose in setter.
* FEATURE: Handle Setup & TearDown

#### 0.1.2
* BUGFIXES: whitespace in codegen.
* BUGFIX: Override public virtual Dispose