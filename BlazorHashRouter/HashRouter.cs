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
public partial class HashRouter : IComponent, IHandleAfterRender, IDisposable
{
    // Cached reflection members for accessing internal Blazor routing types
    private static Type? _routeTableFactoryType;
    private static MethodInfo? _createMethod;
    private static Type? _routeTableType;
    private static MethodInfo? _routeMethod;
    private static Type? _routeContextType;
    private static ConstructorInfo? _routeContextCtor;
    private static PropertyInfo? _handlerProperty;
    private static PropertyInfo? _parametersProperty;
    private static bool _reflectionInitialized;
    private static readonly object _reflectionLock = new();

    private RenderHandle _renderHandle;
    private bool _navigationInterceptionEnabled;
    private string _locationAbsolute = string.Empty;
    private bool _isDisposed;
    private string? _lastRenderedHash;
    private DotNetObjectReference<HashRouter>? _dotNetRef;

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
    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            NavigationManager.LocationChanged -= OnLocationChanged;
            _dotNetRef?.Dispose();
        }
    }

    /// <inheritdoc />
    async Task IHandleAfterRender.OnAfterRenderAsync()
    {
        if (!_navigationInterceptionEnabled)
        {
            _navigationInterceptionEnabled = true;
            await NavigationInterception.EnableNavigationInterceptionAsync();
            
            // Initialize JavaScript hashchange listener
            await InitializeJsInteropAsync();
        }
    }

    private async Task InitializeJsInteropAsync()
    {
        try
        {
            _dotNetRef = DotNetObjectReference.Create(this);
            
            // Register the hashchange handler function if not already registered
            await JSRuntime.InvokeVoidAsync("eval", @"
                if (!window.__hashRouterInitialized) {
                    window.__hashRouterCallbacks = [];
                    window.__hashRouterLastHash = window.location.hash;
                    
                    window.__hashRouterNotify = function() {
                        var hash = window.location.hash;
                        if (hash !== window.__hashRouterLastHash) {
                            window.__hashRouterLastHash = hash;
                            window.__hashRouterCallbacks.forEach(function(cb) {
                                if (cb) {
                                    cb.invokeMethodAsync('OnHashChanged', hash);
                                }
                            });
                        }
                    };
                    
                    // Listen for hashchange (back/forward navigation)
                    window.addEventListener('hashchange', window.__hashRouterNotify);
                    
                    // Listen for popstate (browser back/forward)
                    window.addEventListener('popstate', window.__hashRouterNotify);
                    
                    // Intercept pushState and replaceState to detect hash changes
                    var originalPushState = history.pushState;
                    history.pushState = function() {
                        originalPushState.apply(this, arguments);
                        setTimeout(window.__hashRouterNotify, 0);
                    };
                    
                    var originalReplaceState = history.replaceState;
                    history.replaceState = function() {
                        originalReplaceState.apply(this, arguments);
                        setTimeout(window.__hashRouterNotify, 0);
                    };
                    
                    window.__hashRouterInitialized = true;
                    
                    window.__hashRouterRegister = function(dotNetRef) {
                        var index = window.__hashRouterCallbacks.length;
                        window.__hashRouterCallbacks.push(dotNetRef);
                        return index;
                    };
                }
            ");
            
            // Register this instance's callback
            await JSRuntime.InvokeVoidAsync("__hashRouterRegister", _dotNetRef);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to initialize JS interop: {ex.Message}");
            Console.WriteLine(ex.ToString());
        }
    }

    /// <summary>
    /// Called from JavaScript when the hash changes.
    /// </summary>
    [JSInvokable]
    public async Task OnHashChanged(string newHash)
    {
        if (_isDisposed) return;
        
        // Extract the path from the hash passed from JavaScript
        var hashPath = HashNavigationManagerExtensions.ExtractPathFromHash(newHash);
        
        // Force re-render by clearing the last rendered hash
        _lastRenderedHash = null;
        await RefreshWithHashAsync(hashPath, isNavigationIntercepted: false);
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs args)
    {
        _locationAbsolute = args.Location;
        _ = RefreshAsync(args.IsNavigationIntercepted);
    }

    private async Task RefreshAsync(bool isNavigationIntercepted)
    {
        var hashPath = HashNavigationManagerExtensions.GetHashPath(NavigationManager);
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

        Refresh(hashPath, isNavigationIntercepted);
    }

    private void Refresh(string hashPath, bool isNavigationIntercepted)
    {
        // Ensure the path starts with /
        if (!hashPath.StartsWith('/'))
        {
            hashPath = "/" + hashPath;
        }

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

    [DynamicDependency(DynamicallyAccessedMemberTypes.All, "Microsoft.AspNetCore.Components.RouteTableFactory", "Microsoft.AspNetCore.Components")]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, "Microsoft.AspNetCore.Components.Routing.RouteTable", "Microsoft.AspNetCore.Components")]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, "Microsoft.AspNetCore.Components.Routing.RouteContext", "Microsoft.AspNetCore.Components")]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, "Microsoft.AspNetCore.Components.Routing.RouteKey", "Microsoft.AspNetCore.Components")]
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Route types are preserved via DynamicDependency attributes")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Route types are preserved via DynamicDependency attributes")]
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "Route types are preserved via DynamicDependency attributes")]
    private static void InitializeReflection()
    {
        if (_reflectionInitialized)
            return;

        lock (_reflectionLock)
        {
            if (_reflectionInitialized)
                return;

            var componentsAssembly = typeof(RouteData).Assembly;

            _routeTableFactoryType = componentsAssembly.GetType("Microsoft.AspNetCore.Components.RouteTableFactory");
            _routeTableType = componentsAssembly.GetType("Microsoft.AspNetCore.Components.Routing.RouteTable");
            _routeContextType = componentsAssembly.GetType("Microsoft.AspNetCore.Components.Routing.RouteContext");

            if (_routeTableFactoryType is null || _routeTableType is null || _routeContextType is null)
            {
                throw new InvalidOperationException(
                    "Failed to locate internal Blazor routing types. This may indicate an incompatible version of Blazor.");
            }

            // Get the RouteTableFactory.Instance field and Create method
            var instanceField = _routeTableFactoryType.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
            var factoryInstance = instanceField?.GetValue(null);

            // Get Create method with specific signature (RouteKey, IServiceProvider)
            var routeKeyType = componentsAssembly.GetType("Microsoft.AspNetCore.Components.Routing.RouteKey");
            _createMethod = _routeTableFactoryType.GetMethod("Create", BindingFlags.Public | BindingFlags.Instance, null, new[] { routeKeyType!, typeof(IServiceProvider) }, null);

            // Get RouteTable.Route method
            _routeMethod = _routeTableType.GetMethod("Route", BindingFlags.Public | BindingFlags.Instance);

            // Get RouteContext constructor and properties
            _routeContextCtor = _routeContextType.GetConstructor(new[] { typeof(string) });
            _handlerProperty = _routeContextType.GetProperty("Handler", BindingFlags.Public | BindingFlags.Instance);
            _parametersProperty = _routeContextType.GetProperty("Parameters", BindingFlags.Public | BindingFlags.Instance);

            _reflectionInitialized = true;
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Route types are preserved via DynamicDependency attributes")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Route types are preserved via DynamicDependency attributes")]
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "Route types are preserved via DynamicDependency attributes")]
    private void InitializeRouteTable()
    {
        if (_routeTableInitialized)
            return;

        InitializeReflection();

        var componentsAssembly = typeof(RouteData).Assembly;

        // Create RouteKey
        var routeKeyType = componentsAssembly.GetType("Microsoft.AspNetCore.Components.Routing.RouteKey");
        var routeKeyCtor = routeKeyType?.GetConstructor(new[] { typeof(Assembly), typeof(IEnumerable<Assembly>) });
        var routeKey = routeKeyCtor?.Invoke(new object?[] { AppAssembly, AdditionalAssemblies });

        // Get RouteTableFactory.Instance
        var instanceField = _routeTableFactoryType!.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
        var factoryInstance = instanceField?.GetValue(null);

        // Call Create method
        _routeTable = _createMethod?.Invoke(factoryInstance, new object?[] { routeKey, ServiceProvider });
        _routeTableInitialized = true;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Route types are preserved via DynamicDependency attributes")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Route types are preserved via DynamicDependency attributes")]
    private RouteData? MatchRoute(string path)
    {
        if (_routeTable is null || _routeContextCtor is null || _routeMethod is null || 
            _handlerProperty is null || _parametersProperty is null)
        {
            return null;
        }

        // Create RouteContext
        var context = _routeContextCtor.Invoke(new object[] { path });

        // Call RouteTable.Route(context)
        _routeMethod.Invoke(_routeTable, new[] { context });

        // Get the handler
        var handler = _handlerProperty.GetValue(context) as Type;

        if (handler is null)
        {
            return null;
        }

        // Get the parameters
        var parameters = _parametersProperty.GetValue(context) as IReadOnlyDictionary<string, object?>;
        parameters ??= new Dictionary<string, object?>();

        return new RouteData(handler, parameters);
    }
}
