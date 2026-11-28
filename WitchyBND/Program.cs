using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using CommandLine;
using CommandLine.Text;
using SoulsFormats;
using WitchyBND.CliModes;
using WitchyBND.Parsers;
using WitchyBND.Services;
using WitchyLib;
using Oodle = SoulsOodleLib.Oodle;

namespace WitchyBND;

[SupportedOSPlatform("windows")]
internal static class Program
{
    public static int ProcessedItems;

    private static IOutputService _output = null!;
    private static string BuildName =>
        $"WitchyBND Bloodborne {Assembly.GetExecutingAssembly().GetName().Version}";

    // Parse the command and return a meaningful exit code to the DIY caller.
    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;

        using var parser = new Parser(settings =>
        {
            settings.AutoHelp = false;
            settings.AutoVersion = false;
        });
        var result = parser.ParseArguments<CliOptions>(args);
        if (result is not Parsed<CliOptions> parsed)
        {
            DisplayHelp(result);
            return 2;
        }

        var options = parsed.Value;
        if (options.Help)
        {
            DisplayHelp(result);
            return 0;
        }
        if (options.Version)
        {
            Console.WriteLine(BuildName);
            return 0;
        }
        if (!options.Paths.Any())
        {
            DisplayHelp(result);
            return 2;
        }

        // Set unattended output before constructing parsers or reaching any format code.
        Configuration.Active.Passive = true;
        Configuration.Active.Silent = options.Silent;
        ServiceProvider.InitializeProvider();
        var errors = ServiceProvider.GetService<IErrorService>();
        _output = ServiceProvider.GetService<IOutputService>();

        try
        {
            ApplyOptions(options);
            _output.DoubleDash(BuildName);
            PrintConfiguration();

            // Only use an Oodle library supplied beside the executable.
            Oodle.GrabOodle(_ => { }, useFolderPicker: false, copyToAppFolder: false, gamePath: AppContext.BaseDirectory);
            var watch = Stopwatch.StartNew();
            ParseMode.CliParseMode(options);
            _output.WriteLine($"Operation completed on {ProcessedItems} item(s) in {watch.Elapsed:c}.");
        }
        catch (ArgumentException error)
        {
            errors.RegisterError(error.Message);
            return 2;
        }
        catch (Exception error) when (!Configuration.IsTest && !Configuration.IsDebug)
        {
            errors.RegisterException(error);
        }

        if (ProcessedItems > 5)
            errors.PrintIssues();
        return errors.HasErrors ? 1 : 0;
    }

    // Apply transient command-line choices without reading or writing a user profile.
    private static void ApplyOptions(CliOptions options)
    {
        if (options.Mode != CliMode.Parse)
            throw new ArgumentException("This build supports file processing only.");
        if (options.BasicBnd && options.SpecializedBnd)
            throw new ArgumentException("Choose either --bnd or --special.");
        if (options.Parallel && options.SingleThread)
            throw new ArgumentException("Choose either --parallel or --singlethread.");
        if (options.ParamDefaultValueThreshold is float threshold &&
            (!float.IsFinite(threshold) || threshold is < 0f or > 1f))
            throw new ArgumentException("--param-default-value-threshold must be between 0 and 1.");
        if (options.ParamCellStyle is WPARAM.CellStyle style && !Enum.IsDefined(style))
            throw new ArgumentException("--param-cell-style must be Attribute, Element or CSV.");

        var active = Configuration.Active;
        active.Dcx = options.Dcx;
        if (options.BasicBnd || options.SpecializedBnd)
            active.Bnd = options.SpecializedBnd;
        active.Recursive = options.Recursive;
        if (options.Parallel || options.SingleThread)
            active.Parallel = options.Parallel;
        active.Flexible = options.Flexible;
        active.RepackOnly = options.RepackOnly;
        active.UnpackOnly = options.UnpackOnly;
        active.ParamCellStyle = options.ParamCellStyle ?? active.ParamCellStyle;
        active.ParamDefaultValueThreshold = options.ParamDefaultValueThreshold ?? active.ParamDefaultValueThreshold;
        BinaryReaderEx.IsFlexible = active.Flexible;
        TAE.ValidateEventBank = false;

        // Only a concrete destination can be supplied for unattended extraction.
        if (string.IsNullOrWhiteSpace(options.Location))
            return;
        if (string.Equals(options.Location, "prompt", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("--location requires a destination path.");
        active.Location = OSPath.GetFullPath(options.Location);
        Directory.CreateDirectory(active.Location);
    }

    // Record the settings that affect the produced files for each invocation.
    private static void PrintConfiguration()
    {
        var active = Configuration.Active;
        _output.WriteLine($"Game: Bloodborne, specialized BND: {active.Bnd}, recursive: {active.Recursive}, " +
            $"flexible: {active.Flexible}, parallel: {active.Parallel}");
        _output.WriteLine($"PARAM cell style: {active.ParamCellStyle}, default-value threshold: {active.ParamDefaultValueThreshold}");
    }

    // Keep the parser-generated help usable with no console window.
    public static void DisplayHelp(ParserResult<CliOptions>? result = null, System.Collections.Generic.IEnumerable<Error>? errors = null)
        => DisplayHelp<CliOptions>(result, errors);

    public static void DisplayHelp<T>(ParserResult<T>? result = null, System.Collections.Generic.IEnumerable<Error>? errors = null)
    {
        result ??= new Parser(settings => { settings.AutoHelp = false; settings.AutoVersion = false; })
            .ParseArguments<T>(["--help"]);
        var help = HelpText.AutoBuild(result, text =>
        {
            text.AutoHelp = false;
            text.AutoVersion = false;
            text.AdditionalNewLineAfterOption = false;
            text.Heading = BuildName;
            text.Copyright = "WitchyBND by ividyon";
            return HelpText.DefaultParsingErrorsHandler(result, text);
        }, examples => examples);
        Console.WriteLine(help);
    }
}
