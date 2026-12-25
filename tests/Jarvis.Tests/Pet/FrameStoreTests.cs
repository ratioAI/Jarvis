using Jarvis.Core.Pet;

namespace Jarvis.Tests.Pet;

public sealed class FrameStoreTests
{
    private readonly List<string> _decoded = [];

    [Fact]
    public void DecodeNext_DecodesTheWishesInOrder_AndOnlyWhatIsMissing()
    {
        var store = Store(maxBytes: 1_000);
        store.Prepare([F(1), F(2)]);
        Assert.Null(store.TryGet(F(1)));
        Assert.True(store.DecodeNext());
        Assert.True(store.DecodeNext());
        Assert.False(store.DecodeNext());
        Assert.Equal((P(1), 200L), (store.TryGet(F(1)), store.TotalBytes));
        store.Prepare([F(1), F(3)]);
        Drain(store);
        Assert.Equal([P(1), P(2), P(3)], _decoded);
    }

    [Fact]
    public void Prepare_ReplacesOlderWishes()
    {
        var store = Store(maxBytes: 1_000);
        store.Prepare([F(1), F(2)]);
        store.Prepare([F(3)]);
        Drain(store);
        Assert.Equal([P(3)], _decoded);
    }

    [Fact]
    public void Cache_StaysWithinItsBudget_AndKeepsWhatWasShownLast()
    {
        var store = Store(maxBytes: 300);
        store.Prepare([F(1), F(2), F(3)]);
        Drain(store);
        store.TryGet(F(1));                                   // eben gezeigt
        store.Prepare([F(4)]);
        Drain(store);
        Assert.Equal(300, store.TotalBytes);
        Assert.Null(store.TryGet(F(2)));                      // am längsten unbenutzt
        Assert.NotNull(store.TryGet(F(1)));
        Assert.NotNull(store.TryGet(F(3)));
        Assert.NotNull(store.TryGet(F(4)));
        store.Clear();
        Assert.Equal(0, store.TotalBytes);
        Assert.Null(store.TryGet(F(4)));
        Assert.False(store.DecodeNext());
    }

    [Fact]
    public void Cache_KeepsEveryWishedFrame_EvenOverBudget()
    {
        var store = Store(maxBytes: 200);
        store.Prepare([F(1), F(2), F(3)]);
        Drain(store);
        Assert.NotNull(store.TryGet(F(1)));
        Assert.NotNull(store.TryGet(F(2)));
        Assert.NotNull(store.TryGet(F(3)));
    }

    [Fact]
    public void DamagedFrame_HidesThePetOnce_WithoutThrowing()
    {
        var store = Store(maxBytes: 1_000, failOn: P(2));
        var reasons = new List<string>();
        store.Damaged += reasons.Add;
        store.Prepare([F(1), F(2), F(3)]);
        Drain(store);
        store.Prepare([F(1), F(3)]);
        Drain(store);
        Assert.Equal([Path.Combine("sit", "0002.png") + ": kaputt"], reasons);
        Assert.Null(store.TryGet(F(1)));
        Assert.Equal(0, store.TotalBytes);
        Assert.Equal([P(1), P(2)], _decoded);
    }

    private FrameStore<string> Store(long maxBytes, string? failOn = null) =>
        new("pet", maxBytes, (_, path) =>
        {
            _decoded.Add(path);
            return path == failOn ? throw new InvalidOperationException("kaputt") : (path, 100L);
        });

    private static PetFrame F(int number) => new("sit", number);
    private static string P(int number) => Path.Combine("pet", "sit", $"{number:D4}.png");

    private static void Drain(FrameStore<string> store)
    {
        while (store.DecodeNext()) { }
    }
}
