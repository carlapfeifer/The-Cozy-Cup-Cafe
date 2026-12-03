using System.Security.Cryptography;
using System.Text;
using SharpQuest.Contracts;

namespace Capstone.Api;

public sealed class ApiKeyEndpointFilter(IConfiguration configuration) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var configured = configuration[ApiConventions.ApiKeySetting];
        var presented = context.HttpContext.Request.Headers[ApiConventions.ApiKeyHeader].FirstOrDefault();

        if (!IsValidKey(configured, presented))
            return TypedResults.Unauthorized();

        return await next(context);
    }

    private static bool IsValidKey(string? configured, string? presented)
    {
        if (string.IsNullOrEmpty(configured) || presented is null)
            return false;

        var expectedBytes = Encoding.UTF8.GetBytes(configured);
        var actualBytes = Encoding.UTF8.GetBytes(presented);
        return CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }
}