using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Capstone.Core;
using Capstone.Core.Models;
using SharpQuest.Contracts;

namespace Capstone.Api;

public static class CatalogueEndpoints
{
    public static IServiceCollection AddCatalogue(this IServiceCollection services)
    {
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services.AddSingleton<IItemStore, CafeStore>();
        services.AddSingleton<IItemMapper, MenuItemMapper>();
        return services;
    }

    public static IEndpointRouteBuilder MapCatalogue(this IEndpointRouteBuilder endpoints)
    {
        var items = endpoints.MapGroup(ApiConventions.ItemsRoute);

        items.MapGet("/", GetAll);
        items.MapGet("/{id}", GetOne);
        items.MapPost("/", Add).AddEndpointFilter<ApiKeyEndpointFilter>();
        items.MapDelete("/{id}", Remove).AddEndpointFilter<ApiKeyEndpointFilter>();

        return endpoints;
    }

    private static IResult GetAll(IItemStore store, IItemMapper mapper)
    {
        var array = new JsonArray();
        foreach (var item in store.All())
            array.Add(JsonNode.Parse(mapper.ToJson(item)));

        return Results.Text(array.ToJsonString(), "application/json");
    }

    private static IResult GetOne(string id, IItemStore store, IItemMapper mapper)
    {
        var item = store.FindById(id);
        return item is null
            ? TypedResults.NotFound()
            : Results.Text(mapper.ToJson(item), "application/json");
    }

    private static async Task<IResult> Add(HttpRequest request, IItemStore store, IItemMapper mapper)
    {
        string body;
        using (var reader = new StreamReader(request.Body))
            body = await reader.ReadToEndAsync();

        if (string.IsNullOrWhiteSpace(body))
            return TypedResults.BadRequest("Request body must not be empty.");

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return TypedResults.BadRequest("Request body must be a JSON object.");
        }
        catch (JsonException)
        {
            return TypedResults.BadRequest("Request body is not valid JSON.");
        }

        var item = mapper.FromJson(body);
        if (item is null)
            return TypedResults.BadRequest("Request body is not a valid menu item.");

        if (store.FindById(item.Id) is not null)
            return TypedResults.Conflict($"There is already an item with id '{item.Id}'.");

        store.Add(item);
        var location = $"{ApiConventions.ItemsRoute}/{Uri.EscapeDataString(item.Id)}";
        request.HttpContext.Response.Headers.Location = location;
        return Results.Text(mapper.ToJson(item), "application/json", statusCode: StatusCodes.Status201Created);
    }

    private static IResult Remove(string id, IItemStore store)
    {
        return store.Remove(id)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }
}