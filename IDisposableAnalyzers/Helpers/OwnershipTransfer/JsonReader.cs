namespace IDisposableAnalyzers;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

using Microsoft.CodeAnalysis.Text;

/// <summary>
/// Reads JSON text, keeping the span of each value for diagnostics.
/// Comments and trailing commas are accepted.
/// An analyzer cannot safely load System.Text.Json: the host may have loaded another version.
/// </summary>
internal sealed class JsonReader
{
    /// <summary>
    /// The deepest nesting of objects and arrays that is accepted, as in System.Text.Json.
    /// The reader is recursive: without a limit, a deeply nested text would overflow the stack and end the process.
    /// </summary>
    internal const int MaxDepth = 64;

    private readonly string text;
    private int position;
    private int errorPosition;
    private int depth;

    private JsonReader(string text)
    {
        this.text = text;
    }

    /// <summary>
    /// Reads the whole text as one value.
    /// </summary>
    /// <param name="text">The JSON text.</param>
    /// <param name="value">The value, when the text is valid JSON.</param>
    /// <param name="error">Why the text is not valid JSON.</param>
    /// <param name="errorPosition">Where the problem is in the text.</param>
    /// <returns>Whether the text is valid JSON.</returns>
    internal static bool TryRead(string text, [NotNullWhen(true)] out JsonValue? value, [NotNullWhen(false)] out string? error, out int errorPosition)
    {
        var reader = new JsonReader(text);

        // A byte order mark is accepted at the start of the text only: it is not JSON whitespace.
        if (text.Length > 0 && text[0] == '\uFEFF')
        {
            reader.position = 1;
        }

        try
        {
            value = reader.ReadValue();
            reader.SkipWhitespaceAndComments();
            if (reader.position < text.Length)
            {
                throw reader.Error("Unexpected text after the end of the value");
            }

            error = null;
            errorPosition = 0;
            return true;
        }
        catch (FormatException e)
        {
            value = null;
            error = e.Message;
            errorPosition = reader.errorPosition;
            return false;
        }
    }

    // An invisible character is shown by its code point.
    private static string Describe(char c)
    {
        return char.IsWhiteSpace(c) || char.IsControl(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format
            ? $"U+{(int)c:X4}"
            : $"'{c}'";
    }

    private JsonValue ReadValue()
    {
        this.SkipWhitespaceAndComments();
        if (this.position >= this.text.Length)
        {
            throw this.Error("Unexpected end of the text");
        }

        return this.text[this.position] switch
        {
            '{' => this.ReadObject(),
            '[' => this.ReadArray(),
            '"' => this.ReadString(),
            't' => this.ReadLiteral("true", value: true),
            'f' => this.ReadLiteral("false", value: false),
            'n' => this.ReadLiteral("null", value: null),
            var c when c == '-' || (c >= '0' && c <= '9') => this.ReadNumber(),
            var c => throw this.Error($"Unexpected character {Describe(c)}"),
        };
    }

    private JsonValue.Object ReadObject()
    {
        var start = this.position;
        this.EnterNesting();
        this.position++;
        var properties = new List<JsonValue.Property>();
        while (true)
        {
            this.SkipWhitespaceAndComments();
            if (this.Peek() == '}')
            {
                this.position++;
                this.depth--;
                return new JsonValue.Object(TextSpan.FromBounds(start, this.position), properties);
            }

            if (this.Peek() != '"')
            {
                throw this.Error("Expected a property name");
            }

            var name = this.ReadString();
            this.SkipWhitespaceAndComments();
            this.Expect(':');
            var value = this.ReadValue();
            properties.Add(new JsonValue.Property(name.Value, name.Span, value));
            if (!this.ReadSeparator('}'))
            {
                this.position++;
                this.depth--;
                return new JsonValue.Object(TextSpan.FromBounds(start, this.position), properties);
            }
        }
    }

    private JsonValue.Array ReadArray()
    {
        var start = this.position;
        this.EnterNesting();
        this.position++;
        var items = new List<JsonValue>();
        while (true)
        {
            this.SkipWhitespaceAndComments();
            if (this.Peek() == ']')
            {
                this.position++;
                this.depth--;
                return new JsonValue.Array(TextSpan.FromBounds(start, this.position), items);
            }

            items.Add(this.ReadValue());
            if (!this.ReadSeparator(']'))
            {
                this.position++;
                this.depth--;
                return new JsonValue.Array(TextSpan.FromBounds(start, this.position), items);
            }
        }
    }

    private void EnterNesting()
    {
        if (this.depth == MaxDepth)
        {
            throw this.Error($"Objects and arrays are nested deeper than {MaxDepth} levels");
        }

        this.depth++;
    }

    // True after a comma, false when the closing character is next.
    private bool ReadSeparator(char closing)
    {
        this.SkipWhitespaceAndComments();
        switch (this.Peek())
        {
            case ',':
                this.position++;
                return true;
            case var c when c == closing:
                return false;
            default:
                throw this.Error($"Expected ',' or '{closing}'");
        }
    }

    private JsonValue.String ReadString()
    {
        var start = this.position;
        this.position++;
        var builder = new StringBuilder();
        while (true)
        {
            if (this.position >= this.text.Length)
            {
                throw this.Error("Unterminated string");
            }

            var c = this.text[this.position++];
            switch (c)
            {
                case '"':
                    return new JsonValue.String(TextSpan.FromBounds(start, this.position), builder.ToString());
                case '\\':
                    builder.Append(this.ReadEscape());
                    break;
                case var _ when c < ' ':
                    this.position--;
                    throw this.Error("Unescaped control character in a string");
                default:
                    builder.Append(c);
                    break;
            }
        }
    }

    private char ReadEscape()
    {
        if (this.position >= this.text.Length)
        {
            throw this.Error("Unterminated string");
        }

        var c = this.text[this.position++];
        switch (c)
        {
            case '"':
            case '\\':
            case '/':
                return c;
            case 'b':
                return '\b';
            case 'f':
                return '\f';
            case 'n':
                return '\n';
            case 'r':
                return '\r';
            case 't':
                return '\t';
            case 'u':
                if (this.position + 4 <= this.text.Length &&
                    int.TryParse(this.text.Substring(this.position, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
                {
                    this.position += 4;
                    return (char)code;
                }

                throw this.Error("Invalid \\u escape sequence");
            default:
                this.position--;
                throw this.Error($"Invalid escape sequence '\\{c}'");
        }
    }

    private JsonValue.Number ReadNumber()
    {
        var start = this.position;
        if (this.Peek() == '-')
        {
            this.position++;
        }

        if (this.Peek() == '0')
        {
            this.position++;
        }
        else if (!this.ReadDigits())
        {
            throw this.Error("Invalid number");
        }

        if (this.Peek() == '.')
        {
            this.position++;
            if (!this.ReadDigits())
            {
                throw this.Error("Invalid number");
            }
        }

        if (this.Peek() is 'e' or 'E')
        {
            this.position++;
            if (this.Peek() is '+' or '-')
            {
                this.position++;
            }

            if (!this.ReadDigits())
            {
                throw this.Error("Invalid number");
            }
        }

        return new JsonValue.Number(TextSpan.FromBounds(start, this.position), this.text.Substring(start, this.position - start));
    }

    private bool ReadDigits()
    {
        var start = this.position;
        while (this.Peek() is >= '0' and <= '9')
        {
            this.position++;
        }

        return this.position > start;
    }

    private JsonValue.Literal ReadLiteral(string literal, bool? value)
    {
        if (string.CompareOrdinal(this.text, this.position, literal, 0, literal.Length) != 0)
        {
            throw this.Error($"Unexpected character '{this.text[this.position]}'");
        }

        var start = this.position;
        this.position += literal.Length;
        return new JsonValue.Literal(new TextSpan(start, literal.Length), value);
    }

    private void Expect(char expected)
    {
        if (this.Peek() != expected)
        {
            throw this.Error($"Expected '{expected}'");
        }

        this.position++;
    }

    private char Peek() => this.position < this.text.Length ? this.text[this.position] : '\0';

    private void SkipWhitespaceAndComments()
    {
        while (this.position < this.text.Length)
        {
            var c = this.text[this.position];
            if (c is ' ' or '\t' or '\r' or '\n')
            {
                this.position++;
            }
            else if (c == '/' && this.position + 1 < this.text.Length && this.text[this.position + 1] == '/')
            {
                // A lone CR also ends a line, as in the SourceText that gives the line of a diagnostic.
                while (this.position < this.text.Length && this.text[this.position] is not ('\r' or '\n'))
                {
                    this.position++;
                }
            }
            else if (c == '/' && this.position + 1 < this.text.Length && this.text[this.position + 1] == '*')
            {
                var end = this.text.IndexOf("*/", this.position + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    throw this.Error("Unterminated comment");
                }

                this.position = end + 2;
            }
            else
            {
                return;
            }
        }
    }

    private FormatException Error(string message)
    {
        this.errorPosition = Math.Min(this.position, this.text.Length);
        return new FormatException(message);
    }
}
