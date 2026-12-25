using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Definitions;

/// <summary>Kind of a <see cref="Token"/>.</summary>
internal enum TokenKind
{
    /// <summary>Keyword or identifier.</summary>
    Name,

    /// <summary>Identifier between quotes, which is never a keyword.</summary>
    QuotedName,

    /// <summary>Text or number.</summary>
    Literal,

    /// <summary>Punctuation.</summary>
    Symbol,

    /// <summary>End of the document.</summary>
    End,
}

/// <summary>
/// One word of a contract that is neither JSON, YAML nor XML.
/// </summary>
/// <param name="Kind">Its kind.</param>
/// <param name="Text">Its text, without quotes.</param>
/// <param name="Line">Its line, from 1.</param>
internal readonly record struct Token(TokenKind Kind, string Text, int Line);

/// <summary>
/// Moves through the tokens of a contract.
/// </summary>
/// <param name="tokens">The tokens, without the final <see cref="TokenKind.End"/>.</param>
/// <param name="formatName">Name of the format, for the error messages.</param>
/// <param name="ignoreCase">Whether keywords can be written in any case.</param>
internal sealed class TokenCursor(IReadOnlyList<Token> tokens, string formatName, bool ignoreCase = false)
{
    private readonly StringComparison _comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    private int _index;

    /// <summary>Gets the current token.</summary>
    public Token Current => Peek(0);

    /// <summary>Gets a value indicating whether every token has been read.</summary>
    public bool AtEnd => _index >= tokens.Count;

    /// <summary>Gets a token further on, without moving.</summary>
    public Token Peek(int offset) => _index + offset < tokens.Count
        ? tokens[_index + offset]
        : new Token(TokenKind.End, string.Empty, tokens.Count == 0 ? 1 : tokens[^1].Line);

    /// <summary>Returns the current token and moves to the next one.</summary>
    public Token Next()
    {
        Token token = Current;
        _index++;
        return token;
    }

    /// <summary>Moves back to the previous token, to report it.</summary>
    public void Back() => _index--;

    /// <summary>Tells whether the current tokens are these keywords or symbols.</summary>
    public bool Is(params string[] texts)
    {
        for (int i = 0; i < texts.Length; i++)
        {
            Token token = Peek(i);
            if (token.Kind is not (TokenKind.Name or TokenKind.Symbol) || !token.Text.Equals(texts[i], _comparison))
                return false;
        }

        return true;
    }

    /// <summary>Moves past these keywords or symbols when they come next.</summary>
    public bool Take(params string[] texts)
    {
        if (!Is(texts))
            return false;

        _index += texts.Length;
        return true;
    }

    /// <summary>Moves past a keyword or symbol, which is required.</summary>
    public void Expect(string text)
    {
        if (!Take(text))
            throw Unexpected();
    }

    /// <summary>Reads an identifier, which is required.</summary>
    public string Name() => Current.Kind is TokenKind.Name or TokenKind.QuotedName ? Next().Text : throw Unexpected();

    /// <summary>Reads "a.b.c", which is required. A leading dot is kept.</summary>
    public string QualifiedName()
    {
        string name = Take(".") ? "." + Name() : Name();
        while (Take("."))
            name += "." + Name();

        return name;
    }

    /// <summary>Moves past a token, or past the whole group it opens.</summary>
    public void SkipToken()
    {
        if (AtEnd)
            throw Unexpected();
        if (Is("(") || Is("[") || Is("{"))
            SkipGroup();
        else
            _index++;
    }

    /// <summary>Moves past the next semicolon.</summary>
    public void SkipStatement()
    {
        while (!Take(";"))
            SkipToken();
    }

    /// <summary>Moves past the group that the current token opens: "(…)", "[…]" or "{…}".</summary>
    public void SkipGroup()
    {
        int depth = 0;
        do
        {
            if (AtEnd)
                throw Unexpected();

            Token token = Next();
            if (token.Kind != TokenKind.Symbol)
                continue;
            if (token.Text is "(" or "[" or "{")
                depth++;
            else if (token.Text is ")" or "]" or "}")
                depth--;
        }
        while (depth > 0);
    }

    /// <summary>Creates the error for a current token that should not be there.</summary>
    public ClassGeneratorException Unexpected()
        => ClassGeneratorException.Format(Strings.Error_InvalidSyntax, formatName, Current.Line, AtEnd ? "…" : Current.Text);
}
