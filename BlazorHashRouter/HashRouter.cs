using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.JSInterop;

namespace BlazorHashRouter;

/// <summary>
/// Provides information about the current asynchronous hash navigation event
/// including the target path and the cancellation token.
/// </summary>
public sealed class HashNavigationContext
{
    internal HashNavigationContext(string path, CancellationToken cancellationToken)
    {
        Path = path;
        CancellationToken = cancellationToken;
    }

    /// <summary>
    /// The target hash path for the navigation (e.g., "/counter" from "#/counter").
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// The <see cref="CancellationToken"/> to use to cancel navigation.
    /// </summary>
    public CancellationToken CancellationToken { get; }
}

/// <summary>
/// A router component that uses hash-based URLs for client-side routing.
/// URLs take the form: https://example.com/#/path?query=value
/// </summary>
/// <remarks>
/// LIMITATION: In-page anchor scrolling (e.g., #/page#section) is not currently supported
/// since the hash is used for routing. Consider using query parameters (e.g., #/page?anchor=section)
/// or JavaScript scrolling as an alternative if in-page navigation is needed.
/// </remarks>
public partial class HashRouter : IComponent, IHandleAfterRender, IAsyncDisposable
{
    private const string JsModulePath = "./_content/BlazorHashRouter/hashRouter.js";

    private RenderHandle _renderHandle;
    private bool _navigationInterceptionEnabled;
    private string _locationAbsolute = string.Empty;
    private bool _isDisposed;
    private string? _lastRenderedHash;
    private DotNetObjectReference<HashRouter>? _dotNetRef;
    private IJSObjectReference? _jsModule;
    private int _jsCallbackIndex = -1;

    // Cached reflection state using Lazy<T> for thread-safe initialization
    private static readonly Lazy<ReflectionCache> _reflectionCache = new(
        () => new ReflectionCache(),
        LazyThreadSafetyMode.ExecutionAndPublication);

    [Inject]
    private NavigationManager NavigationManager { get; set; } = default!;

    [Inject]
    private INavigationInterception NavigationInterception { get; set; } = default!;

    [Inject]
    private IServiceProvider ServiceProvider { get; set; } = default!;

    [Inject]
    private IJSRuntime JSRuntime { get; set; } = default!;

    /// <summary>
    /// Gets or sets the assembly that should be searched for components matching the URI.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Assembly AppAssembly { get; set; } = default!;

    /// <summary>
    /// Gets or sets a collection of additional assemblies that should be searched for
    /// components that can match URIs.
    /// </summary>
    [Parameter]
    public IEnumerable<Assembly>? AdditionalAssemblies { get; set; }

    /// <summary>
    /// Gets or sets the content to display when a match is found for the requested route.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public RenderFragment<RouteData> Found { get; set; } = default!;

    /// <summary>
    /// Gets or sets the content to display when no match is found for the requested route.
    /// </summary>
    [Parameter]
    public RenderFragment? NotFound { get; set; }

    /// <summary>
    /// Gets or sets the type of the component to display when no match is found for the requested route.
    /// </summary>
    [Parameter]
    public Type? NotFoundPage { get; set; }

    /// <summary>
    /// Gets or sets a handler that should be called before navigating to a new page.
    /// </summary>
    [Parameter]
    public EventCallback<HashNavigationContext> OnNavigateAsync { get; set; }

    private object? _routeTable;
    private bool _routeTableInitialized;

    /// <inheritdoc />
    public void Attach(RenderHandle renderHandle)
    {
        _renderHandle = renderHandle;
        _locationAbsolute = NavigationManager.Uri;
        NavigationManager.LocationChanged += OnLocationChanged;
    }

    /// <inheritdoc />
    public async Task SetParametersAsync(ParameterView parameters)
    {
        parameters.SetParameterProperties(this);

        if (AppAssembly is null)
        {
            throw new InvalidOperationException(
                $"The {nameof(HashRouter)} component requires a value for the parameter {nameof(AppAssembly)}.");
        }

        if (Found is null)
        {
            throw new InvalidOperationException(
                $"The {nameof(HashRouter)} component requires a value for the parameter {nameof(Found)}.");
        }

        InitializeRouteTable();
        await RefreshAsync(isNavigationIntercepted: false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        NavigationManager.LocationChanged -= OnLocationChanged;

        // Unregister JS callback to prevent memory leaks
        if (_jsModule is not null && _jsCallbackIndex >= 0)
        {
            try
            {
                await _jsModule.InvokeVoidAsync("unregister", _jsCallbackIndex);
            }
            catch (JSDisconnectedException)
            {
                // Circuit disconnected, nothing to clean up
            }
        }

        if (_jsModule is not null)
        {
            try
            {
                await _jsModule.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // Circuit disconnected
            }
        }

        _dotNetRef?.Dispose();
    }

    /// <inheritdoc />
    async Task IHandleAfterRender.OnAfterRenderAsync()
    {
        if (!_navigationInterceptionEnabled)
        {
            _navigationInterceptionEnabled = true;
            await NavigationInterception.EnableNavigationInterceptionAsync();
            await InitializeJsInteropAsync();
        }
    }

    private async Task InitializeJsInteropAsync()
    {
        try
        {
            _dotNetRef = DotNetObjectReference.Create(this);
            _jsModule = await JSRuntime.InvokeAsync<IJSObjectReference>("import", JsModulePath);
            _jsCallbackIndex = await _jsModule.InvokeAsync<int>("register", _dotNetRef);
        }
        catch (JSException ex)
        {
            Console.WriteLine($"HashRouter: Failed to initialize JS interop: {ex.Message}");
        }
    }

    /// <summary>
    /// Called from JavaScript when the hash changes.
    /// </summary>
    [JSInvokable]
    public async Task OnHashChanged(string newHash)
    {
        if (_isDisposed) return;

        var hashPath = HashPath.Normalize(newHash);
        _lastRenderedHash = null; // Force re-render
        await RefreshWithHashAsync(hashPath, isNavigationIntercepted: false);
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs args)
    {
        _locationAbsolute = args.Location;
        _ = RefreshAsync(args.IsNavigationIntercepted);
    }

    private async Task RefreshAsync(bool isNavigationIntercepted)
    {
        var hashPath = HashPath.FromUri(NavigationManager.Uri);
        await RefreshWithHashAsync(hashPath, isNavigationIntercepted);
    }

    private async Task RefreshWithHashAsync(string hashPath, bool isNavigationIntercepted)
    {
        // Avoid duplicate renders for the same hash
        if (hashPath == _lastRenderedHash)
        {
            return;
        }
        _lastRenderedHash = hashPath;

        // If there's an OnNavigateAsync callback, invoke it
        if (OnNavigateAsync.HasDelegate)
        {
            var cts = new CancellationTokenSource();
            var navigateContext = new HashNavigationContext(hashPath, cts.Token);

            try
            {
                await OnNavigateAsync.InvokeAsync(navigateContext);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        Refresh(hashPath);
    }

    private void Refresh(string hashPath)
    {
        // Normalize the path
        hashPath = HashPath.Normalize(hashPath);

        // Try to match the route
        var routeData = MatchRoute(hashPath);

        if (routeData is not null)
        {
            _renderHandle.Render(Found(routeData));
        }
        else if (NotFoundPage is not null)
        {
            var notFoundRouteData = new RouteData(NotFoundPage, new Dictionary<string, object?>());
            _renderHandle.Render(Found(notFoundRouteData));
        }
        else if (NotFound is not null)
        {
            _renderHandle.Render(NotFound);
        }
        else
        {
            // Default not found content
            _renderHandle.Render(builder =>
            {
                builder.OpenElement(0, "p");
                builder.AddContent(1, "Page not found");
                builder.CloseElement();
            });
        }
    }

    private void InitializeRouteTable()
    {
        if (_routeTableInitialized) return;

        var cache = _reflectionCache.Value;
        var componentsAssembly = typeof(RouteData).Assembly;

        // Create RouteKey
        var routeKey = cache.RouteKeyCtor?.Invoke(new object?[] { AppAssembly, AdditionalAssemblies });

        // Get RouteTableFactory.Instance
        var factoryInstance = cache.InstanceField?.GetValue(null);

        // Call Create method
        _routeTable = cache.CreateMethod?.Invoke(factoryInstance, new object?[] { routeKey, ServiceProvider });
        _routeTableInitialized = true;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Route types are preserved via DynamicDependency")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Route types are preserved via DynamicDependency")]
    private RouteData? MatchRoute(string path)
    {
        var cache = _reflectionCache.Value;

        if (_routeTable is null || cache.RouteContextCtor is null || cache.RouteMethod is null ||
            cache.HandlerProperty is null || cache.ParametersProperty is null)
        {
            return null;
        }

        // Create RouteContext
        var context = cache.RouteContextCtor.Invoke(new object[] { path });

        // Call RouteTable.Route(context)
        cache.RouteMethod.Invoke(_routeTable, new[] { context });

        // Get the handler
        var handler = cache.HandlerProperty.GetValue(context) as Type;
        if (handler is null)
        {
            return null;
        }

        // Get the parameters
        var parameters = cache.ParametersProperty.GetValue(context) as IReadOnlyDictionary<string, object?>;
        parameters ??= new Dictionary<string, object?>();

        return new RouteData(handler, parameters);
    }

    /// <summary>
    /// Cached reflection members for accessing internal Blazor routing types.
    /// Initialized once using Lazy&lt;T&gt; for thread-safe, lock-free access.
    /// </summary>
    private sealed class ReflectionCache
    {
        public FieldInfo? InstanceField { get; }
        public MethodInfo? CreateMethod { get; }
        public MethodInfo? RouteMethod { get; }
        public ConstructorInfo? RouteContextCtor { get; }
        public ConstructorInfo? RouteKeyCtor { get; }
        public PropertyInfo? HandlerProperty { get; }
        public PropertyInfo? ParametersProperty { get; }

        [DynamicDependency(DynamicallyAccessedMemberTypes.All, "Microsoft.AspNetCore.Components.RouteTableFactory", "Microsoft.AspNetCore.Components")]
        [DynamicDependency(DynamicallyAccessedMemberTypes.All, "Microsoft.AspNetCore.Components.Routing.RouteTable", "Microsoft.AspNetCore.Components")]
        [DynamicDependency(DynamicallyAccessedMemberTypes.All, "Microsoft.AspNetCore.Components.Routing.RouteContext", "Microsoft.AspNetCore.Components")]
        [DynamicDependency(DynamicallyAccessedMemberTypes.All, "Microsoft.AspNetCore.Components.Routing.RouteKey", "Microsoft.AspNetCore.Components")]
        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Route types are preserved via DynamicDependency")]
        [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Route types are preserved via DynamicDependency")]
        [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "Route types are preserved via DynamicDependency")]
        [UnconditionalSuppressMessage("Trimming", "IL2080", Justification = "Route types are preserved via DynamicDependency")]
        public ReflectionCache()
        {
            var componentsAssembly = typeof(RouteData).Assembly;

            var routeTableFactoryType = componentsAssembly.GetType("Microsoft.AspNetCore.Components.RouteTableFactory");
            var routeTableType = componentsAssembly.GetType("Microsoft.AspNetCore.Components.Routing.RouteTable");
            var routeContextType = componentsAssembly.GetType("Microsoft.AspNetCore.Components.Routing.RouteContext");
            var routeKeyType = componentsAssembly.GetType("Microsoft.AspNetCore.Components.Routing.RouteKey");

            if (routeTableFactoryType is null || routeTableType is null || routeContextType is null || routeKeyType is null)
            {
                throw new InvalidOperationException(
                    "Failed to locate internal Blazor routing types. This may indicate an incompatible version of Blazor.");
            }

            InstanceField = routeTableFactoryType.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
            CreateMethod = routeTableFactoryType.GetMethod("Create", BindingFlags.Public | BindingFlags.Instance, null,
                new[] { routeKeyType, typeof(IServiceProvider) }, null);
            RouteMethod = routeTableType.GetMethod("Route", BindingFlags.Public | BindingFlags.Instance);
            RouteContextCtor = routeContextType.GetConstructor(new[] { typeof(string) });
            RouteKeyCtor = routeKeyType.GetConstructor(new[] { typeof(Assembly), typeof(IEnumerable<Assembly>) });
            HandlerProperty = routeContextType.GetProperty("Handler", BindingFlags.Public | BindingFlags.Instance);
            ParametersProperty = routeContextType.GetProperty("Parameters", BindingFlags.Public | BindingFlags.Instance);
        }
    }
}
