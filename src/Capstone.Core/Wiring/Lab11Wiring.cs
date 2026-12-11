using Capstone.Core.Data;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

public sealed class Lab11Wiring : ILab11Wiring
{
    private readonly Lab08Wiring _lab08 = new();

    public IItem CreateSample(int seed) => _lab08.CreateSample(seed);

    public IReadOnlyList<Type> KindTypes => _lab08.KindTypes;

    public IItem CreateOfKind(int kindIndex, int seed) => _lab08.CreateOfKind(kindIndex, seed);

    public IItemDatabase Open(string path) => SqliteItemDatabase.Open(path);
}