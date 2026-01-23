namespace BlazorHashRouter;

/// <summary>
/// Utility class for hash-based path manipulation.
/// Consolidates path normalization logic used throughout the library.
/// </summary>
public static class HashPath
{
    /// <summary>
    /// Normalizes a path to start with "/" and removes query strings.
    /// </summary>
    /// <param name="path">The path to normalize.</param>
    /// <returns>A normalized path starting with "/" without query string.</returns>
    public static string Normalize(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return "/";
        }

        // Remove query string if present
        var queryIndex = path.IndexOf('?');
        if (queryIndex >= 0)
        {
            path = path[..queryIndex];
        }

        // Remove leading # if present
        if (path.StartsWith('#'))
        {
            path = path[1..];
        }

        // Ensure starts with /
        if (!path.StartsWith('/'))
        {
            path = "/" + path;
        }

        return string.IsNullOrEmpty(path) || path == "/" ? "/" : path;
    }

    /// <summary>
    /// Converts a path to a hash-based href (e.g., "/counter" -> "#/counter").
    /// </summary>
    /// <param name="path">The path to convert.</param>
    /// <returns>A hash-prefixed href string.</returns>
    public static string ToHref(string? path)
    {
        if (string.IsNullOrEmpty(path) || path == "/")
        {
            return "#/";
        }

        var normalized = path.TrimStart('/');
        return $"#/{normalized}";
    }

    /// <summary>
    /// Extracts the hash path from a full URI.
    /// For example, "https://example.com/#/counter?id=5" returns "/counter".
    /// </summary>
    /// <param name="uri">The full URI.</param>
    /// <returns>The normalized path from the hash fragment.</returns>
    public static string FromUri(string uri)
    {
        if (string.IsNullOrEmpty(uri))
        {
            return "/";
        }

        var hashIndex = uri.IndexOf('#');
        if (hashIndex < 0 || hashIndex >= uri.Length - 1)
        {
            return "/";
        }

        return Normalize(uri[(hashIndex + 1)..]);
    }

    /// <summary>
    /// Extracts the full hash fragment from a URI, including query string.
    /// For example, "https://example.com/#/counter?id=5" returns "/counter?id=5".
    /// </summary>
    /// <param name="uri">The full URI.</param>
    /// <returns>The hash fragment with query string, normalized to start with /.</returns>
    public static string FragmentFromUri(string uri)
    {
        if (string.IsNullOrEmpty(uri))
        {
            return "/";
        }

        var hashIndex = uri.IndexOf('#');
        if (hashIndex < 0 || hashIndex >= uri.Length - 1)
        {
            return "/";
        }

        var fragment = uri[(hashIndex + 1)..];

        // Ensure starts with /
        if (!fragment.StartsWith('/'))
        {
            fragment = "/" + fragment;
        }

        return fragment;
    }

    /// <summary>
    /// Extracts the query string from a hash fragment.
    /// For example, "https://example.com/#/page?query=1" returns "query=1".
    /// </summary>
    /// <param name="uri">The full URI.</param>
    /// <returns>The query string without the leading ?, or null if none.</returns>
    public static string? QueryStringFromUri(string uri)
    {
        if (string.IsNullOrEmpty(uri))
        {
            return null;
        }

        var hashIndex = uri.IndexOf('#');
        if (hashIndex < 0 || hashIndex >= uri.Length - 1)
        {
            return null;
        }

        var fragment = uri[(hashIndex + 1)..];
        var queryIndex = fragment.IndexOf('?');

        if (queryIndex < 0 || queryIndex >= fragment.Length - 1)
        {
            return null;
        }

        return fragment[(queryIndex + 1)..];
    }
}
