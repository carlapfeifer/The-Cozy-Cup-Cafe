using Capstone.Core.Models;
using Capstone.Core.Wiring;
using SharpQuest.Contracts;

namespace Capstone.Api;

public sealed class Lab10Wiring : ILab10Wiring
{
    private readonly Lab08Wiring _lab08 = new();

    public IItemStore CreateStore() => _lab08.CreateStore();

    public IItem CreateSample(int seed) => _lab08.CreateSample(seed);

    public IItemMapper CreateMapper() => new MenuItemMapper();

    public IReadOnlyList<Type> KindTypes => _lab08.KindTypes;

    public IItem CreateOfKind(int kindIndex, int seed) => _lab08.CreateOfKind(kindIndex, seed);

    public void AddServices(IServiceCollection services) => services.AddCatalogue();

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => endpoints.MapCatalogue();
}