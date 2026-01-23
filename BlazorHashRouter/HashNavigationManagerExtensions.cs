using Microsoft.AspNetCore.Components;

namespace BlazorHashRouter;

/// <summary>
/// Extension methods for NavigationManager to support hash-based routing.
/// </summary>
public static class HashNavigationManagerExtensions
{
    /// <summary>
    /// Extracts the path portion from the hash fragment of the current URL.
    /// For example, if the URL is "https://example.com/#/counter?query=1", 
    /// this returns "/counter".
    /// </summary>
    /// <param name="navigationManager">The navigation manager.</param>
    /// <returns>The path from the hash fragment, or "/" if no hash path is present.</returns>
    public static string GetHashPath(this NavigationManager navigationManager)
    {
        return HashPath.FromUri(navigationManager.Uri);
    }

    /// <summary>
    /// Extracts the query string from the hash fragment of the current URL.
    /// For example, if the URL is "https://example.com/#/counter?query=1&foo=bar",
    /// this returns "query=1&amp;foo=bar".
    /// </summary>
    /// <param name="navigationManager">The navigation manager.</param>
    /// <returns>The query string from the hash fragment (without the leading ?), or null if none.</returns>
    public static string? GetHashQueryString(this NavigationManager navigationManager)
    {
        return HashPath.QueryStringFromUri(navigationManager.Uri);
    }

    /// <summary>
    /// Navigates to a hash-based route. The path is automatically prefixed with "#".
    /// </summary>
    /// <param name="navigationManager">The navigation manager.</param>
    /// <param name="path">The path to navigate to (e.g., "/counter" or "counter").</param>
    /// <param name="forceLoad">If true, forces a full page reload.</param>
    /// <param name="replace">If true, replaces the current entry in the history stack instead of pushing a new one.</param>
    public static void NavigateToHashRoute(
        this NavigationManager navigationManager, 
        string path, 
        bool forceLoad = false, 
        bool replace = false)
    {
        var hashHref = HashPath.ToHref(path);
        navigationManager.NavigateTo(hashHref, forceLoad, replace);
    }

    /// <summary>
    /// Gets the full hash fragment from the current URL, including query string.
    /// For example, if the URL is "https://example.com/#/counter?query=1",
    /// this returns "/counter?query=1".
    /// </summary>
    /// <param name="navigationManager">The navigation manager.</param>
    /// <returns>The full hash fragment without the leading #, or "/" if no hash is present.</returns>
    public static string GetHashFragment(this NavigationManager navigationManager)
    {
        return HashPath.FragmentFromUri(navigationManager.Uri);
    }

    /// <summary>
    /// Parses query parameters from the hash fragment.
    /// </summary>
    /// <param name="navigationManager">The navigation manager.</param>
    /// <returns>A dictionary of query parameter names and values.</returns>
    public static IReadOnlyDictionary<string, string> GetHashQueryParameters(this NavigationManager navigationManager)
    {
        var queryString = GetHashQueryString(navigationManager);
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrEmpty(queryString))
        {
            return result;
        }

        var pairs = queryString.Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var pair in pairs)
        {
            var parts = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(parts[0]);
            var value = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty;
            result[key] = value;
        }

        return result;
    }

    /// <summary>
    /// Extracts the path from a hash fragment string (e.g., "#/counter" -> "/counter").
    /// </summary>
    internal static string ExtractPathFromHash(string hash)
    {
        return HashPath.Normalize(hash);
    }
}
