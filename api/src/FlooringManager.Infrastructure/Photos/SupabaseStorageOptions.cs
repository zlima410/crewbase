namespace FlooringManager.Infrastructure.Photos;

/// <summary>
/// Settings for the Supabase Storage bucket that holds job photos. The key is a
/// server-only secret (the project's secret / service_role key): keep it in user
/// secrets or the host's environment, never in appsettings or the web client.
/// </summary>
public sealed class SupabaseStorageOptions
{
    public const string SectionName = "Supabase:Storage";

    /// <summary>Project URL, e.g. https://abcd.supabase.co (no /storage/v1).</summary>
    public string Url { get; set; } = string.Empty;

    public string ServiceKey { get; set; } = string.Empty;

    /// <summary>A private bucket. Never make it public: photo URLs would become permanent and guessable.</summary>
    public string Bucket { get; set; } = "job-photos";

    public bool IsConfigured =>
        Uri.TryCreate(Url, UriKind.Absolute, out _) && !string.IsNullOrWhiteSpace(ServiceKey) && !string.IsNullOrWhiteSpace(Bucket);
}
