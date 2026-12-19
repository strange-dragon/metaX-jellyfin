using Jellyfin.Plugin.MetaX.Providers;
using MediaBrowser.Controller.Entities;
using Xunit;

namespace Jellyfin.Plugin.MetaX.Tests;

public class PersonImageResolverTests
{
    [Fact]
    public async Task ReusesLookupWithoutSortingPeople()
    {
        var people = new[] { new PersonInfo { Name = "Z" }, new PersonInfo { Name = "A" },
            new PersonInfo { Name = "z" } };
        var calls = 0;
        await PersonImageResolver.SetImagesAsync(people, (person, _) =>
        {
            Interlocked.Increment(ref calls);
            person.ImageUrl = $"/{person.Name}";
            return Task.CompletedTask;
        }, CancellationToken.None);
        Assert.Equal(2, calls);
        Assert.Equal(new[] { "Z", "A", "z" }, people.Select(person => person.Name));
        Assert.Equal(new[] { "/Z", "/A", "/Z" }, people.Select(person => person.ImageUrl));
    }

    [Fact]
    public async Task LimitsConcurrencyAndPropagatesCancellation()
    {
        using var cancel = new CancellationTokenSource();
        var arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var people = Enumerable.Range(0, 9).Select(i => new PersonInfo { Name = i.ToString() });
        var result = PersonImageResolver.SetImagesAsync(people, async (_, token) =>
        {
            if (Interlocked.Increment(ref calls) == 4)
                arrived.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
        }, cancel.Token);
        try
        {
            await arrived.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            cancel.Cancel();
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result);
        Assert.Equal(4, calls);
    }
}
