using System.Collections.Concurrent;

namespace WorldSeed.Api;

/// <summary>Serializes project writes so reviewed migrations cannot race another API mutation.</summary>
internal sealed class ProjectMutationFilter : IEndpointFilter
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(StringComparer.Ordinal);
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) ||
            request.RouteValues["projectId"] is not string projectId) return await next(context);
        var gate = Gates.GetOrAdd(projectId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(context.HttpContext.RequestAborted);
        try { return await next(context); }
        finally { gate.Release(); }
    }
}
