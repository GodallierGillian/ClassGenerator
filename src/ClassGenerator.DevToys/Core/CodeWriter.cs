using System.Text;

namespace ClassGenerator.Core;

/// <summary>
/// Small fluent helper that writes indented source code with '\n' line endings.
/// </summary>
internal sealed class CodeWriter
{
    private readonly StringBuilder _sb = new();
    private readonly string _indentUnit;
    private int _level;

    /// <summary>
    /// Initializes a new instance of the <see cref="CodeWriter"/> class.
    /// </summary>
    /// <param name="indentUnit">Text of one indentation level: four spaces by default, two for TypeScript, a tab for Go.</param>
    public CodeWriter(string indentUnit = "    ")
    {
        _indentUnit = indentUnit;
    }

    /// <summary>
    /// Writes a line at the current indentation. Empty lines are not indented.
    /// </summary>
    /// <param name="text">Line content, without line break.</param>
    /// <returns>This writer.</returns>
    public CodeWriter Line(string text = "")
    {
        if (text.Length > 0)
        {
            for (int i = 0; i < _level; i++)
                _sb.Append(_indentUnit);
        }

        _sb.Append(text).Append('\n');
        return this;
    }

    /// <summary>
    /// Increases the indentation by one level.
    /// </summary>
    /// <returns>This writer.</returns>
    public CodeWriter Indent()
    {
        _level++;
        return this;
    }

    /// <summary>
    /// Decreases the indentation by one level (never below zero).
    /// </summary>
    /// <returns>This writer.</returns>
    public CodeWriter Dedent()
    {
        _level = Math.Max(0, _level - 1);
        return this;
    }

    /// <summary>
    /// Writes an Allman style block: header, "{" on its own line, indented body, closing line.
    /// </summary>
    /// <param name="header">Line before the opening brace.</param>
    /// <param name="body">Writes the content of the block.</param>
    /// <param name="close">Closing line.</param>
    /// <returns>This writer.</returns>
    public CodeWriter Block(string header, Action body, string close = "}")
    {
        Line(header);
        Line("{");
        Indent();
        body();
        Dedent();
        return Line(close);
    }

    /// <summary>
    /// Writes a K&amp;R style block: "header {", indented body, closing line.
    /// </summary>
    /// <param name="header">Text before the opening brace.</param>
    /// <param name="body">Writes the content of the block.</param>
    /// <param name="close">Closing line.</param>
    /// <returns>This writer.</returns>
    public CodeWriter Braces(string header, Action body, string close = "}")
    {
        Line(header + " {");
        Indent();
        body();
        Dedent();
        return Line(close);
    }

    /// <summary>
    /// Writes a Python style suite: "header:" then the indented body.
    /// </summary>
    /// <param name="header">Statement before the colon.</param>
    /// <param name="body">Writes the content of the suite.</param>
    /// <returns>This writer.</returns>
    public CodeWriter Suite(string header, Action body)
    {
        Line(header + ":");
        Indent();
        body();
        Dedent();
        return this;
    }

    /// <summary>
    /// Returns the written code, ending with exactly one line break.
    /// </summary>
    /// <returns>The code.</returns>
    public override string ToString() => _sb.ToString().TrimEnd('\n') + "\n";
}
