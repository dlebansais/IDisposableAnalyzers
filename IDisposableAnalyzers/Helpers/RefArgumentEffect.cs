namespace IDisposableAnalyzers;

// What a call does with the value of a ref argument.
internal readonly struct RefArgumentEffect
{
    internal static readonly RefArgumentEffect None = new(isAssigned: false, isPreviousValueLost: false, isPreviousValueReturned: false, isReleased: false);

    // A method that cannot be followed can assign any value.
    internal static readonly RefArgumentEffect Unknown = new(isAssigned: true, isPreviousValueLost: true, isPreviousValueReturned: false, isReleased: false);

    // As x ??= value, the method assigns only an argument that has no value.
    internal static readonly RefArgumentEffect AssignedWhenNull = new(isAssigned: true, isPreviousValueLost: false, isPreviousValueReturned: false, isReleased: false);

    internal RefArgumentEffect(bool isAssigned, bool isPreviousValueLost, bool isPreviousValueReturned, bool isReleased)
    {
        this.IsAssigned = isAssigned;
        this.IsPreviousValueLost = isPreviousValueLost;
        this.IsPreviousValueReturned = isPreviousValueReturned;
        this.IsReleased = isReleased;
    }

    // The argument can get another value, also null.
    internal bool IsAssigned { get; }

    // The argument gets another value when nothing has disposed the previous one or taken its ownership.
    internal bool IsPreviousValueLost { get; }

    // The result of the call is the previous value that the argument had, and nothing else has it: it is lost when the result is not used.
    internal bool IsPreviousValueReturned { get; }

    // After the call, the argument has no value to dispose: it is null, or its value is disposed.
    internal bool IsReleased { get; }
}
