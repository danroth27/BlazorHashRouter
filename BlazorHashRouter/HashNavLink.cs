using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;

namespace BlazorHashRouter;

/// <summary>
/// A navigation link component that generates hash-based URLs and applies CSS classes
/// when the link matches the current hash route.
/// </summary>
public class HashNavLink : ComponentBase, IDisposable
{
    private bool _isActive;
    private string? _hrefAbsolute;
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
        // Compute the hash href
        string? hashHref = null;
        if (Href is not null)
        {
            var path = Href.TrimStart('/');
            hashHref = $"#{(path.Length > 0 ? "/" : "")}{path}";
            _hrefAbsolute = NavigationManager.ToAbsoluteUri(hashHref).AbsoluteUri;
        }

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

        var currentHashPath = HashNavigationManagerExtensions.GetHashPath(NavigationManager);
        var linkPath = Href.TrimStart('/');

        // Normalize both paths
        if (!currentHashPath.StartsWith('/'))
        {
            currentHashPath = "/" + currentHashPath;
        }
        if (!linkPath.StartsWith('/'))
        {
            linkPath = "/" + linkPath;
        }

        // Remove query string from current path for matching
        var queryIndex = currentHashPath.IndexOf('?');
        if (queryIndex >= 0)
        {
            currentHashPath = currentHashPath[..queryIndex];
        }

        // Remove query string from link path for matching
        queryIndex = linkPath.IndexOf('?');
        if (queryIndex >= 0)
        {
            linkPath = linkPath[..queryIndex];
        }

        return Match switch
        {
            NavLinkMatch.All => string.Equals(currentHashPath, linkPath, StringComparison.OrdinalIgnoreCase),
            NavLinkMatch.Prefix => IsPathPrefix(currentHashPath, linkPath),
            _ => false
        };
    }

    private static bool IsPathPrefix(string currentPath, string linkPath)
    {
        // Handle root path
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

    private void OnClick(MouseEventArgs args)
    {
        // Navigate using NavigationManager with the full absolute URL
        if (Href is not null)
        {
            var path = Href.TrimStart('/');
            var hashHref = $"#{(path.Length > 0 ? "/" : "")}{path}";
            // Use absolute URL to ensure NavigationManager treats it as a navigation
            var absoluteUri = NavigationManager.ToAbsoluteUri(hashHref).AbsoluteUri;
            NavigationManager.NavigateTo(absoluteUri);
        }
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "a");

        // Add the href as a hash URL (for accessibility and right-click support)
        if (Href is not null)
        {
            var path = Href.TrimStart('/');
            var hashHref = $"#{(path.Length > 0 ? "/" : "")}{path}";
            builder.AddAttribute(1, "href", hashHref);
        }

        // Add click handler to use NavigationManager
        builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, OnClick));
        builder.AddEventPreventDefaultAttribute(3, "onclick", true);

        // Add additional attributes, but exclude 'class' since we handle it specially
        if (AdditionalAttributes is not null)
        {
            foreach (var attribute in AdditionalAttributes)
            {
                if (!string.Equals(attribute.Key, "class", StringComparison.OrdinalIgnoreCase))
                {
                    builder.AddAttribute(4, attribute.Key, attribute.Value);
                }
            }
        }

        // Add the computed class
        if (!string.IsNullOrEmpty(_class))
        {
            builder.AddAttribute(5, "class", _class);
        }

        // Add child content
        builder.AddContent(6, ChildContent);

        builder.CloseElement();
    }
}

