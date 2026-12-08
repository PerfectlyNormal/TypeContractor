using DotNetConfig;
using System.CommandLine;
using System.Runtime.InteropServices;
using TypeContractor;
using TypeContractor.Logger;
using TypeContractor.Tool;
using TypeContractor.Tool.vendor;

var config = Config.Build("typecontractor.config");

var rootCommand = new RootCommand("Tool for generating TypeScript definitions from C# code");

var assemblyOption = new Option<string>("--assembly")
{
	DefaultValueFactory = (arg) => config.TryGetString("assembly") ?? "",
	Description = "Path to the assembly to start with. Will be relative to the current directory.",
	Required = true,
};

var extraAssemblyOptions = new Option<string[]>("--also-look-in")
{
	DefaultValueFactory = (arg) => config.GetStrings("also-look-in"),
	Description = "Path to additional assemblies to look for relevant types in. Can be repeated.",
};

var outputOption = new Option<string>("--output")
{
	DefaultValueFactory = (arg) => config.TryGetString("output") ?? "",
	Description = "Output path to write to. Will be relative to the current directory.",
	Required = true,
};

var relativeRootOption = new Option<string>("--root")
{
	DefaultValueFactory = (arg) => config.TryGetString("root") ?? "",
	Description = "Relative root for generating cleaner imports. For example '~/api'.",
};

var cleanOption = new Option<CleanMethod>("--clean")
{
	DefaultValueFactory = (arg) => config.GetEnum("clean", CleanMethod.Smart),
	Description = "Choose how to clean up no longer relevant type files in output directory. Danger!",
};

var replaceOptions = new Option<string[]>("--replace")
{
	DefaultValueFactory = (arg) => config.GetStrings("replace"),
	Description = "Provide one replacement in the form '<search>:<replace>'. Can be repeated.",
};

var stripOptions = new Option<string[]>("--strip")
{
	DefaultValueFactory = (arg) => config.GetStrings("strip"),
	Description = "Provide a prefix to strip out of types. Can be repeated.",
};

var mapOptions = new Option<string[]>("--custom-map")
{
	DefaultValueFactory = (arg) => config.GetStrings("custom-map"),
	Description = "Provide a custom type map in the form '<from>:<to>'. Can be repeated.",
};

var constantOptions = new Option<string[]>("--generate-constants")
{
	DefaultValueFactory = (arg) => config.GetStrings("generate-constants"),
	Description = "Treat the provided type name as containing constants to convert. Can be repeated.",
};

var packsOptions = new Option<string>("--packs-path")
{
	DefaultValueFactory = (arg) => config.GetStringWithFallback("packs-path", GetDefaultPacksPath()),
	Description = "Path where dotnet reference packs is installed.",
};

var dotnetVersionOptions = new Option<int>("--dotnet-version")
{
	DefaultValueFactory = (arg) => config.GetNumberWithFallback("dotnet-version", 10),
	Description = "Major version of dotnet to look for.",
};

var logLevelOptions = new Option<LogLevel>("--log-level")
{
	DefaultValueFactory = (arg) => config.GetEnum("log-level", LogLevel.Info),
};

var buildZodSchemasOptions = new Option<bool>("--build-zod-schemas")
{
	DefaultValueFactory = (arg) => config.GetBoolean("build-zod-schemas", false),
	Description = "Enable experimental support for Zod schemas alongside generated types.",
};

var zodEnumTypeOptions = new Option<ZodEnumType?>("--zod-enum-type")
{
	DefaultValueFactory = (arg) => config.GetEnum("zod-enum-type", ZodEnumType.StringArray),
	Description = "What kind of enums to generate when Zod is enabled.",
};

var generateApiClientsOptions = new Option<bool>("--generate-api-clients")
{
	DefaultValueFactory = (arg) => config.GetBoolean("generate-api-clients", false),
	Description = "Enable experimental support for auto-generating API clients for each endpoint.",
};

var apiClientsTemplateOptions = new Option<string>("--api-client-template")
{
	DefaultValueFactory = (arg) => config.GetStringWithFallback("api-client-template", "aurelia"),
	Description = "Template to use for API clients. Either 'aurelia', 'react-axios' (built-in) or a path to a Handlebars file, including extension.",
};

var casingOptions = new Option<Casing>("--casing")
{
	DefaultValueFactory = (arg) => config.GetEnum("casing", Casing.Kebab),
	Description = "Casing to use for generated file names.",
};

var lineEndingsOptions = new Option<LineEndings>("--line-endings")
{
	DefaultValueFactory = (arg) => config.GetEnum("line-endings", LineEndings.CrLf),
	Description = "Line endings to use in generated files.",
};

rootCommand.Options.Add(assemblyOption);
rootCommand.Options.Add(extraAssemblyOptions);
rootCommand.Options.Add(outputOption);
rootCommand.Options.Add(relativeRootOption);
rootCommand.Options.Add(cleanOption);
rootCommand.Options.Add(replaceOptions);
rootCommand.Options.Add(stripOptions);
rootCommand.Options.Add(mapOptions);
rootCommand.Options.Add(constantOptions);
rootCommand.Options.Add(packsOptions);
rootCommand.Options.Add(dotnetVersionOptions);
rootCommand.Options.Add(logLevelOptions);
rootCommand.Options.Add(buildZodSchemasOptions);
rootCommand.Options.Add(zodEnumTypeOptions);
rootCommand.Options.Add(generateApiClientsOptions);
rootCommand.Options.Add(apiClientsTemplateOptions);
rootCommand.Options.Add(casingOptions);
rootCommand.Options.Add(lineEndingsOptions);

apiClientsTemplateOptions.Validators.Add(result =>
{
	var value = result.GetValue(apiClientsTemplateOptions)!;
	if (value.Equals("aurelia", StringComparison.CurrentCultureIgnoreCase) || value.Equals("react-axios", StringComparison.CurrentCultureIgnoreCase))
		return;

	var generateClients = result.GetValue(generateApiClientsOptions);
	if (!generateClients)
	{
		result.AddError($"Must generate API clients for --{apiClientsTemplateOptions.Name} to have any effect.");
		return;
	}

	if (!File.Exists(value))
	{
		result.AddError($"The template specified does not exist or is not readable. Searched for {Path.GetFullPath(Path.Join(Directory.GetCurrentDirectory(), value))}.");
		return;
	}
});

rootCommand.SetAction(async (parseResult, cancellationToken) =>
{
	var assemblyOptionValue = parseResult.GetValue(assemblyOption)!;
	var extraAssembliesValue = parseResult.GetValue(extraAssemblyOptions) ?? [];
	var outputValue = parseResult.GetValue(outputOption)!;
	var relativeRootValue = parseResult.GetValue(relativeRootOption);
	var cleanValue = parseResult.GetValue(cleanOption);
	var replacementsValue = parseResult.GetValue(replaceOptions) ?? [];
	var stripValue = parseResult.GetValue(stripOptions) ?? [];
	var customMapsValue = parseResult.GetValue(mapOptions) ?? [];
	var constantsValue = parseResult.GetValue(constantOptions) ?? [];
	var packsPathValue = parseResult.GetValue(packsOptions)!;
	var dotnetVersionValue = parseResult.GetValue(dotnetVersionOptions);
	var logLevelValue = parseResult.GetValue(logLevelOptions);
	var buildZodSchemasValue = parseResult.GetValue(buildZodSchemasOptions);
	var zodEnumTypeValue = parseResult.GetValue(zodEnumTypeOptions);
	var generateApiClientsValue = parseResult.GetValue(generateApiClientsOptions);
	var apiClientsTemplateValue = parseResult.GetValue(apiClientsTemplateOptions)!;
	var casingValue = parseResult.GetValue(casingOptions);
	var lineEndingsValue = parseResult.GetValue(lineEndingsOptions);

	Log.Instance = new ConsoleLogger(logLevelValue);
	var generator = new Generator(assemblyOptionValue,
								  extraAssembliesValue,
								  outputValue,
								  relativeRootValue,
								  cleanValue,
								  replacementsValue,
								  stripValue,
								  customMapsValue,
								  constantsValue,
								  packsPathValue,
								  dotnetVersionValue,
								  buildZodSchemasValue,
								  zodEnumTypeValue,
								  generateApiClientsValue,
								  apiClientsTemplateValue,
								  casingValue,
								  lineEndingsValue);

	return await generator.Execute(cancellationToken);
});

var parsedResult = rootCommand.Parse(args);
return await parsedResult.InvokeAsync();

static string GetDefaultPacksPath()
{
	var path = Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", "packs");
	return Path.GetFullPath(path);
}
