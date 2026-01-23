using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;

namespace BlazorHashRouter;

/// <summary>
/// A navigation link component that generates hash-based URLs and applies CSS classes
/// when the link matches the current hash route.
/// </summary>
public class HashNavLink : ComponentBase, IDisposable
{
    private bool _isActive;
    private string? _class;
    private bool _isDisposed;

    [Inject]
    private NavigationManager NavigationManager { get; set; } = default!;

    /// <summary>
    /// Gets or sets the CSS class name applied to the NavLink when the current route matches the NavLink href.
    /// </summary>
    [Parameter]
    public string? ActiveClass { get; set; }

    /// <summary>
    /// Gets or sets a collection of additional attributes that will be added to the generated anchor tag.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <summary>
    /// Gets or sets the child content of the component.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Gets or sets the path portion of the hash URL (without the # prefix).
    /// For example, to navigate to #/counter, set Href="/counter" or Href="counter".
    /// </summary>
    [Parameter]
    public string? Href { get; set; }

    /// <summary>
    /// Gets or sets a value representing the URL matching behavior.
    /// </summary>
    [Parameter]
    public NavLinkMatch Match { get; set; } = NavLinkMatch.Prefix;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        NavigationManager.LocationChanged += OnLocationChanged;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // Compute if active
        _isActive = ShouldMatch();

        // Build the CSS class
        _class = null;
        if (AdditionalAttributes is not null && AdditionalAttributes.TryGetValue("class", out var classObj))
        {
            _class = Convert.ToString(classObj);
        }

        if (_isActive)
        {
            var activeClass = ActiveClass ?? "active";
            _class = string.IsNullOrEmpty(_class) ? activeClass : $"{_class} {activeClass}";
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            NavigationManager.LocationChanged -= OnLocationChanged;
        }
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs args)
    {
        var shouldBeActive = ShouldMatch();
        if (shouldBeActive != _isActive)
        {
            _isActive = shouldBeActive;
            StateHasChanged();
        }
    }

    private bool ShouldMatch()
    {
        if (Href is null)
        {
            return false;
        }

        var currentHashPath = HashPath.FromUri(NavigationManager.Uri);
        var linkPath = HashPath.Normalize(Href);

        return Match switch
        {
            NavLinkMatch.All => string.Equals(currentHashPath, linkPath, StringComparison.OrdinalIgnoreCase),
            NavLinkMatch.Prefix => IsPathPrefix(currentHashPath, linkPath),
            _ => false
        };
    }

    private static bool IsPathPrefix(string currentPath, string linkPath)
    {
        // Handle root path - only matches exact root
        if (linkPath == "/")
        {
            return currentPath == "/";
        }

        if (currentPath.Length < linkPath.Length)
        {
            return false;
        }

        if (!currentPath.StartsWith(linkPath, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Check that the match is at a segment boundary
        if (currentPath.Length == linkPath.Length)
        {
            return true;
        }

        return currentPath[linkPath.Length] == '/';
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "a");

        // Add the href as a hash URL - browser handles navigation natively via hashchange
        if (Href is not null)
        {
            var hashHref = HashPath.ToHref(Href);
            builder.AddAttribute(1, "href", hashHref);
        }

        // Add additional attributes, but exclude 'class' since we handle it specially
        if (AdditionalAttributes is not null)
        {
            foreach (var attribute in AdditionalAttributes)
            {
                if (!string.Equals(attribute.Key, "class", StringComparison.OrdinalIgnoreCase))
                {
                    builder.AddAttribute(2, attribute.Key, attribute.Value);
                }
            }
        }

        // Add the computed class
        if (!string.IsNullOrEmpty(_class))
        {
            builder.AddAttribute(3, "class", _class);
        }

        // Add child content
        builder.AddContent(4, ChildContent);

        builder.CloseElement();
    }
}

