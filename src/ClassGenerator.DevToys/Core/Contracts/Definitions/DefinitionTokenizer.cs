using System.Text;
using ClassGenerator.Resources;
using ClassGenerator.Utils.Exceptions;

namespace ClassGenerator.Core.Contracts.Definitions;

/// <summary>
/// Splits a definition file written with braces and <c>//</c> comments into tokens: Protocol Buffers, Avro IDL,
/// Thrift and FlatBuffers.
/// </summary>
internal static class DefinitionTokenizer
{
    /// <summary>
    /// Reads every token.
    /// </summary>
    /// <param name="input">Text of the file.</param>
    /// <param name="formatName">Name of the format, for the error messages.</param>
    /// <param name="hashComments">Whether <c>#</c> also starts a comment.</param>
    /// <returns>A cursor on the first token.</returns>
    /// <exception cref="ClassGeneratorException">A text is not closed.</exception>
    public static TokenCursor Read(string input, string formatName, bool hashComments = false)
    {
        var tokens = new List<Token>();
        int line = 1;
        int i = 0;
        while (i < input.Length)
        {
            char c = input[i];
            char next = i + 1 < input.Length ? input[i + 1] : '\0';
            int start = i;
            if (c == '\n')
            {
                line++;
                i++;
            }
            else if (char.IsWhiteSpace(c) || c == '\uFEFF')
            {
                i++;
            }
            else if ((c == '/' && next == '/') || (c == '#' && hashComments))
            {
                int end = input.IndexOf('\n', i);
                i = end < 0 ? input.Length : end;
            }
            else if (c == '/' && next == '*')
            {
                int end = input.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? input.Length : end + 2;
                line += input.AsSpan(start, i - start).Count('\n');
            }
            else if (c is '"' or '\'' or '`')
            {
                int startLine = line;
                var text = new StringBuilder();
                for (i++; i < input.Length && input[i] != c; i++)
                {
                    if (input[i] == '\\' && i + 1 < input.Length)
                        i++;
                    if (input[i] == '\n')
                        line++;
                    text.Append(input[i]);
                }

                if (i >= input.Length)
                    throw ClassGeneratorException.Format(Strings.Error_InvalidSyntax, formatName, startLine, c);

                i++;
                tokens.Add(new Token(c == '`' ? TokenKind.QuotedName : TokenKind.Literal, text.ToString(), startLine));
            }
            else if (char.IsLetter(c) || c == '_')
            {
                while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] == '_'))
                    i++;
                tokens.Add(new Token(TokenKind.Name, input[start..i], line));
            }
            else if (char.IsAsciiDigit(c))
            {
                while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] == '.' || (input[i] is '-' or '+' && input[i - 1] is 'e' or 'E' && !input[start..i].StartsWith("0x", StringComparison.Ordinal))))
                    i++;
                tokens.Add(new Token(TokenKind.Literal, input[start..i], line));
            }
            else
            {
                tokens.Add(new Token(TokenKind.Symbol, c.ToString(), line));
                i++;
            }
        }

        return new TokenCursor(tokens, formatName);
    }
}
