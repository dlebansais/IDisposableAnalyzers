namespace IDisposableAnalyzers;

using System.Collections.Generic;

using Microsoft.CodeAnalysis.Text;

/// <summary>
/// A value read by <see cref="JsonReader"/>, with the span it covers in the text.
/// </summary>
internal abstract class JsonValue
{
    protected JsonValue(TextSpan span)
    {
        this.Span = span;
    }

    internal TextSpan Span { get; }

    internal sealed class Object : JsonValue
    {
        internal Object(TextSpan span, IReadOnlyList<Property> properties)
            : base(span)
        {
            this.Properties = properties;
        }

        internal IReadOnlyList<Property> Properties { get; }

        // Like System.Text.Json, the last of several properties with the same name wins.
        internal Property? Find(string name)
        {
            Property? found = null;
            foreach (var property in this.Properties)
            {
                if (property.Name == name)
                {
                    found = property;
                }
            }

            return found;
        }
    }

    internal sealed class Array : JsonValue
    {
        internal Array(TextSpan span, IReadOnlyList<JsonValue> items)
            : base(span)
        {
            this.Items = items;
        }

        internal IReadOnlyList<JsonValue> Items { get; }
    }

    internal sealed class String : JsonValue
    {
        internal String(TextSpan span, string value)
            : base(span)
        {
            this.Value = value;
        }

        internal string Value { get; }
    }

    internal sealed class Number : JsonValue
    {
        internal Number(TextSpan span, string text)
            : base(span)
        {
            this.Text = text;
        }

        internal string Text { get; }
    }

    internal sealed class Literal : JsonValue
    {
        internal Literal(TextSpan span, bool? value)
            : base(span)
        {
            this.Value = value;
        }

        /// <summary>
        /// Gets the value: true, false, or null for the null literal.
        /// </summary>
        internal bool? Value { get; }
    }

    internal sealed class Property
    {
        internal Property(string name, TextSpan nameSpan, JsonValue value)
        {
            this.Name = name;
            this.NameSpan = nameSpan;
            this.Value = value;
        }

        internal string Name { get; }

        internal TextSpan NameSpan { get; }

        internal JsonValue Value { get; }
    }
}
