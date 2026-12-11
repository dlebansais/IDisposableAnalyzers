namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

/// <summary>
/// The content of the IDisposableAnalyzers.json file of a project.
/// </summary>
internal sealed class OwnershipTransferConfiguration
{
    internal const string FileName = "IDisposableAnalyzers.json";

    internal static readonly OwnershipTransferConfiguration Empty = new([], []);

    private OwnershipTransferConfiguration(IReadOnlyList<OwnershipTransferOption> options, IReadOnlyList<Problem> problems)
    {
        this.Options = options;
        this.Problems = problems;
    }

    /// <summary>
    /// Gets the valid entries of ownership_transfer_options.
    /// </summary>
    internal IReadOnlyList<OwnershipTransferOption> Options { get; }

    /// <summary>
    /// Gets what makes the file or some of its entries invalid. An invalid entry is not in <see cref="Options"/>.
    /// </summary>
    internal IReadOnlyList<Problem> Problems { get; }

    internal static bool IsConfigurationFile(AdditionalText file) => string.Equals(Path.GetFileName(file.Path), FileName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Reads the first IDisposableAnalyzers.json file among the additional files, as the first version of the feature did.
    /// </summary>
    internal static OwnershipTransferConfiguration Find(ImmutableArray<AdditionalText> additionalFiles, CancellationToken cancellationToken)
    {
        foreach (var file in additionalFiles)
        {
            if (IsConfigurationFile(file))
            {
                return Read(file, cancellationToken);
            }
        }

        return Empty;
    }

    internal static OwnershipTransferConfiguration Read(AdditionalText file, CancellationToken cancellationToken)
    {
        return file.GetText(cancellationToken) is { } text
            ? Read(text.ToString())
            : Empty;
    }

    internal static OwnershipTransferConfiguration Read(string text)
    {
        if (!JsonReader.TryRead(text, out var root, out var error, out var errorPosition))
        {
            return new([], [new Problem($"The file is not valid JSON: {error}.", new TextSpan(errorPosition, 0))]);
        }

        var options = new List<OwnershipTransferOption>();
        var problems = new List<Problem>();
        if (root is not JsonValue.Object rootObject)
        {
            problems.Add(new Problem("The file must contain a JSON object.", root.Span));
        }
        else if (rootObject.Find("ownership_transfer_options") is { } property)
        {
            if (property.Value is JsonValue.Array array)
            {
                foreach (var item in array.Items)
                {
                    if (ReadOption(item, problems) is { } option)
                    {
                        options.Add(option);
                    }
                }
            }
            else
            {
                problems.Add(new Problem("'ownership_transfer_options' must be an array.", property.Value.Span));
            }
        }

        // debug_file_path is accepted for compatibility and ignored: an analyzer must not write files, problems are reported as diagnostics instead.
        return new(options, problems);
    }

    private static OwnershipTransferOption? ReadOption(JsonValue item, List<Problem> problems)
    {
        if (item is not JsonValue.Object entry)
        {
            problems.Add(new Problem("An entry of 'ownership_transfer_options' must be an object.", item.Span));
            return null;
        }

        var count = problems.Count;
        var parameter = ReadParameter(entry, problems);
        var symbol = ReadString(entry, "symbol", problems);
        var type = ReadString(entry, "type", problems);
        var @namespace = ReadString(entry, "namespace", problems);
        var assembly = ReadString(entry, "assembly", problems);
        if (problems.Count > count ||
            symbol is null ||
            type is null ||
            @namespace is null ||
            assembly is null)
        {
            return null;
        }

        return new OwnershipTransferOption(parameter, symbol.Value, type.Value, @namespace.Value, assembly.Value, entry.Span, assembly.Span);
    }

    // A missing parameter is the first one, as in the first version of the feature.
    private static int ReadParameter(JsonValue.Object entry, List<Problem> problems)
    {
        switch (entry.Find("parameter"))
        {
            case null:
                return 0;
            case { Value: JsonValue.Number number }
                when int.TryParse(number.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value):
                return value;
            case { } property:
                problems.Add(new Problem("'parameter' must be an integer.", property.Value.Span));
                return 0;
        }
    }

    private static JsonValue.String? ReadString(JsonValue.Object entry, string name, List<Problem> problems)
    {
        switch (entry.Find(name))
        {
            case null:
                problems.Add(new Problem($"The entry has no '{name}'.", entry.Span));
                return null;
            case { Value: JsonValue.String value }:
                return value;
            case { } property:
                problems.Add(new Problem($"'{name}' must be a string.", property.Value.Span));
                return null;
        }
    }

    /// <summary>
    /// A problem in the file, with the span of the text it is about.
    /// </summary>
    internal sealed class Problem
    {
        internal Problem(string message, TextSpan span)
        {
            this.Message = message;
            this.Span = span;
        }

        internal string Message { get; }

        internal TextSpan Span { get; }
    }
}
