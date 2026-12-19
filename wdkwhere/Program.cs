using CliWrap;

using CommandLine;

using Nefarius.Tools.WDKWhere;

using StringWriter helpText = new();
using Parser parser = new(settings =>
{
    settings.HelpWriter = helpText;
    settings.CaseInsensitiveEnumValues = true;
});

int commandArgumentStart = args.Length;
if (args.Length > 0 && args[0] == "run")
{
    // Only the arguments through the filename belong to wdkwhere.
    for (int i = 1; i < args.Length; i++)
    {
        if (!args[i].StartsWith('-'))
        {
            commandArgumentStart = i + 1;
            break;
        }

        if (args[i] is "--build" or "--subdir" or "--arch" &&
            i + 1 < args.Length && !args[i + 1].StartsWith('-'))
        {
            i++;
        }
    }
}

try
{
    ParserResult<object> parsed = parser.ParseArguments<QueryOptions, RunOptions, OpenOptions>(
        args[..commandArgumentStart]);

    switch (parsed)
    {
        case NotParsed<object> failed:
        {
            bool informational = failed.Errors.All(error =>
                error is HelpRequestedError or HelpVerbRequestedError or VersionRequestedError);
            TextWriter output = informational ? Console.Out : Console.Error;
            output.Write(helpText.ToString());
            return informational ? 0 : 1;
        }

        case Parsed<object> { Value: QueryOptions options }:
            Console.WriteLine(options.ResolvePath());
            return 0;

        case Parsed<object> { Value: RunOptions options }:
        {
            string sdkPath = options.ResolvePath();
            string filename = Path.HasExtension(options.Filename) ? options.Filename : $"{options.Filename}.exe";
            if (Path.IsPathRooted(filename))
            {
                throw new InvalidOperationException("The command filename must be relative to the SDK directory.");
            }

            string commandPath = Path.GetFullPath(filename, sdkPath);
            string relativePath = Path.GetRelativePath(sdkPath, commandPath);
            if (relativePath == ".." || relativePath.StartsWith($"..{Path.DirectorySeparatorChar}",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The command filename must stay within the SDK directory.");
            }

            if (!File.Exists(commandPath))
            {
                throw new InvalidOperationException($"Path {commandPath} for command not found.");
            }

            using Stream stdOut = Console.OpenStandardOutput();
            using Stream stdErr = Console.OpenStandardError();

            Command command = Cli.Wrap(commandPath)
                                  .WithValidation(CommandResultValidation.None)
                                  .WithWorkingDirectory(Directory.GetCurrentDirectory())
                                  .WithArguments(args[commandArgumentStart..])
                              | (stdOut, stdErr);

            CommandResult result = await command.ExecuteAsync();
            return result.ExitCode;
        }

        case Parsed<object> { Value: OpenOptions options }:
        {
            string sdkPath = options.ResolvePath();
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            await Cli.Wrap(explorer)
                .WithValidation(CommandResultValidation.None)
                .WithArguments([sdkPath])
                .ExecuteAsync();
            return 0;
        }

        default:
            throw new InvalidOperationException("Unrecognized command.");
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    return 1;
}
