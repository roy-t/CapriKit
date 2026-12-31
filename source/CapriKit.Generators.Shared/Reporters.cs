using Microsoft.CodeAnalysis;

namespace CapriKit.Generators.Shared;

public static class Reporters
{
    public static void ReportNoOp(SourceProductionContext context, string message)
    {
        var description = new DiagnosticDescriptor
                            (
                                "CGS404",
                                $"No input files found",
                                message,
                                "SourceGeneration",
                                DiagnosticSeverity.Warning,
                                true
                            );
        var diagnostic = Diagnostic.Create(description, null);
        context.ReportDiagnostic(diagnostic);
    }

    public static void ReportFailure(SourceProductionContext context, string id, string title, string message, string? filePath = null)
    {
        var description = new DiagnosticDescriptor
                            (
                                id, title, message,
                                "SourceGeneration",
                                DiagnosticSeverity.Error,
                                true
                            );
        var location = filePath != null ? Location.Create(filePath, default, default) : null;
        var diagnostic = Diagnostic.Create(description, location);
        context.ReportDiagnostic(diagnostic);
    }

    /// <summary>
    /// Reports an error for each invalid value in the metadata, returns false if the metadata is invalid.
    /// </summary>
    public static bool ReportMetadataDiagnostics(SourceProductionContext context, AssetMetadata metadata)
    {
        if (metadata.SourceDirectoryError is { } sourceDirectoryError)
        {
            ReportFailure(context, "CGS407", $"Missing or invalid {AssetMetadata.SourceDirectoryKey}", sourceDirectoryError);
        }

        if (metadata.MountPointError is { } mountPointError)
        {
            ReportFailure(context, "CGS408", $"Invalid {AssetMetadata.MountPointKey}", mountPointError);
        }

        return metadata.IsValid;
    }

    public static void ReportFileOutsideSourceDirectory(SourceProductionContext context, AssetMetadata metadata, string filePath)
    {
        ReportFailure(context, "CGS409", "File outside the asset source directory",
            $"The file '{filePath}' is not in {AssetMetadata.SourceDirectoryKey} '{metadata.SourceDirectory}' and is skipped", filePath);
    }

    public static void ReportConfigDiagnostic<T>(SourceProductionContext context, ConfigResult<T> result, string configurationFile)
        where T : class
    {
        var descriptor = result.Error switch
        {
            ConfigError.Missing => new DiagnosticDescriptor
            (
                "CGS405",
                $"Missing configuration file '{configurationFile}'",
                $"To be able to use this generator you need to add exactly one configuration file to your project: `<ItemGroup><AdditionalFiles Include=\"{configurationFile}\"/></ItemGroup> " +
                "to describe the namespace to generate files in",
                "SourceGeneration",
                DiagnosticSeverity.Error,
                true
            ),
            ConfigError.Malformed => new DiagnosticDescriptor
            (
                "CGS406",
                $"Configuration file '{configurationFile}' is malformed",
                "Exception: {0}",
                "SourceGeneration",
                DiagnosticSeverity.Error,
                true
            ),
            _ => new DiagnosticDescriptor
            (
                "CGS500",
                $"Unexpected error parsing configuration file '{configurationFile}'",
                "Exception: {0}",
                "SourceGeneration",
                DiagnosticSeverity.Error,
                true
            ),
        };

        if (descriptor is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(descriptor, null, result.Message));
        }
    }
}
