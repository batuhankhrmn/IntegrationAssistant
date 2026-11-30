namespace IntegrationAssistant.Application.Services;

public static class DomainNormalizer
{
    public static string Normalize(string? rawDomain)
    {
        if (string.IsNullOrWhiteSpace(rawDomain))
            return string.Empty;

        var normalized = rawDomain.Trim().ToLowerInvariant();

        if (normalized.StartsWith("http://"))
            normalized = normalized.Substring(7);
        if (normalized.StartsWith("https://"))
            normalized = normalized.Substring(8);

        if (normalized.StartsWith("www."))
            normalized = normalized.Substring(4);

        var slashIndex = normalized.IndexOf('/');
        if (slashIndex > -1)
            normalized = normalized.Substring(0, slashIndex);

        return normalized;
    }
}