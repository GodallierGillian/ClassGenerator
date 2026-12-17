namespace ClassGenerator.Utils.Constants;

/// <summary>
/// Constants shared across the extension: tool names, resource names, setting keys and limits.
/// </summary>
internal static class AppConstants
{
    /// <summary>Internal name of the GUI tool (MEF <c>[Name]</c>).</summary>
    public const string GuiToolName = "ClassGenerator";

    /// <summary>Internal name of the CLI tool (MEF <c>[Name]</c>).</summary>
    public const string CliToolName = "ClassGenerator.Cli";

    /// <summary>Name of the CLI command: <c>devtoys.cli classgen …</c>.</summary>
    public const string CliCommandName = "classgen";

    /// <summary>Short alias of the CLI command: <c>devtoys.cli cg …</c>.</summary>
    public const string CliCommandAlias = "cg";

    /// <summary>Name of the resource assembly identifier (MEF <c>[Name]</c>).</summary>
    public const string ResourceAssemblyIdentifierName = "ClassGeneratorResourceAssemblyIdentifier";

    /// <summary>Base name of the embedded resources (Resources/Strings.resx).</summary>
    public const string ResourceBaseName = "ClassGenerator.Resources.Strings";

    /// <summary>Data type produced by the clipboard detector when it finds a CSV table.</summary>
    public const string CsvDataType = "csv";

    /// <summary>Largest document accepted, in characters (about 10 MB): beyond, inference becomes too slow for an interactive tool.</summary>
    public const int MaxInputLength = 10_000_000;

    /// <summary>Delay without typing before the code is regenerated in the GUI.</summary>
    public static readonly TimeSpan GenerationDebounce = TimeSpan.FromMilliseconds(200);

    /// <summary>
    /// Keys of the settings persisted by DevToys.
    /// </summary>
    internal static class SettingKeys
    {
        private const string Prefix = "ClassGenerator.";

        /// <summary>Selected target language.</summary>
        public const string Language = Prefix + "Language";

        /// <summary>Selected input format.</summary>
        public const string InputFormat = Prefix + "InputFormat";

        /// <summary>Selected CSV separator.</summary>
        public const string CsvDelimiter = Prefix + "CsvDelimiter";

        /// <summary>Name given to the root class.</summary>
        public const string RootClassName = Prefix + "RootClassName";

        /// <summary>Whether the parsing code is generated.</summary>
        public const string IncludeParser = Prefix + "IncludeParser";
    }

    /// <summary>
    /// Glyphs of the "FluentSystemIcons" font shipped with DevToys.
    /// </summary>
    internal static class Icons
    {
        /// <summary>Name of the icon font.</summary>
        public const string Font = "FluentSystemIcons";

        /// <summary>Code brackets icon (tool icon).</summary>
        public const char Code = '\uF2EF';
    }
}
