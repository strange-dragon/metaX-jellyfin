using Jellyfin.Plugin.MetaX.Extensions;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.MetaX.Providers;

/// <summary>
/// Resolves a Person image through the backend actor search. Gfriends is
/// preferred because it usually has the cleanest portrait, but any actor
/// provider with an image is accepted as a fallback.
/// </summary>
internal static class PersonImageResolver
{
    private const string Gfriends = "Gfriends";

    internal static async Task SetImagesAsync(IEnumerable<PersonInfo> people,
        Func<PersonInfo, CancellationToken, Task> resolve, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var groups = people.Where(person => !string.IsNullOrWhiteSpace(person.Name))
            .GroupBy(person => person.Name, StringComparer.OrdinalIgnoreCase);
        await Parallel.ForEachAsync(groups,
            new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellationToken },
            async (group, token) =>
            {
                var first = group.First();
                await resolve(first, token).ConfigureAwait(false);
                foreach (var duplicate in group.Skip(1))
                {
                    duplicate.ImageUrl = first.ImageUrl;
                    var providerId = first.GetProviderId(Plugin.ProviderName);
                    if (!string.IsNullOrEmpty(providerId))
                        duplicate.SetProviderId(Plugin.ProviderName, providerId);
                }
            }).ConfigureAwait(false);
    }

    public static async Task SetImageAsync(PersonInfo person, MetaXApiClient api, ImageProxyService imageProxy,
        ILogger logger, CancellationToken cancellationToken)
    {
        if (person == null || string.IsNullOrWhiteSpace(person.Name))
            return;

        try
        {
            var results = await api.SearchActorAsync(person.Name, cancellationToken).ConfigureAwait(false);
            var imageResult = results?
                .Where(result => result?.Images?.Any() == true)
                .OrderByDescending(result => string.Equals(result.Provider, Gfriends,
                    StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();

            if (imageResult == null)
            {
                logger.LogDebug("No MetaX actor image found for {Name}", person.Name);
                return;
            }

            var imageUrl = api.GetPrimaryImageApiUrl(imageResult.Provider, imageResult.Id,
                imageResult.Images.First(), 0.5, true);

            person.ImageUrl = GetProxiedImageUrl(imageUrl, imageProxy, logger);
            person.SetPid(Plugin.ProviderName, imageResult.Provider, imageResult.Id);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception e)
        {
            logger.LogWarning("MetaX person image lookup failed for {Name}: {Message}", person.Name, e.Message);
        }
    }

    private static string GetProxiedImageUrl(string imageUrl, ImageProxyService imageProxy, ILogger logger)
    {
        if (imageProxy == null || string.IsNullOrWhiteSpace(imageUrl))
            return imageUrl;

        try
        {
            return imageProxy.CreateUrl(imageUrl, null);
        }
        catch (Exception e)
        {
            logger.LogWarning("Falling back to direct person image URL: {Message}", e.Message);
            return imageUrl;
        }
    }
}
