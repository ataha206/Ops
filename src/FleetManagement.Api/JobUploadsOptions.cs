namespace FleetManagement.Api;

/// <summary>Relative request path for driver job media (served as static files from <see cref="RootFolder"/>).</summary>
public sealed class JobUploadsOptions
{
    public const string SectionName = "JobUploads";

    /// <summary>Folder name under content root (default: job-uploads).</summary>
    public string RootFolder { get; set; } = "job-uploads";

    /// <summary>URL path prefix e.g. /job-uploads.</summary>
    public string RequestPath { get; set; } = "/job-uploads";
}
