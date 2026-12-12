using System;
using Umbraco.Cms.Core.Cache;

namespace Skybrud.Umbraco.Redirects.Caching;

/// <summary>
/// Cache refresher that clears the <see cref="RedirectsLookupCache"/>. Trigger it on all servers with
/// <c>DistributedCache.RefreshAll(RedirectsCacheRefresher.UniqueId)</c>.
/// </summary>
public sealed class RedirectsCacheRefresher : ICacheRefresher {

    /// <summary>
    /// Gets the unique ID of this cache refresher.
    /// </summary>
    public static readonly Guid UniqueId = Guid.Parse("5E1B7A41-4C8F-4E0C-9C8D-3A7C2B6F0D19");

    private readonly RedirectsLookupCache _lookupCache;

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    public RedirectsCacheRefresher(RedirectsLookupCache lookupCache) {
        _lookupCache = lookupCache;
    }

    /// <inheritdoc />
    public Guid RefresherUniqueId => UniqueId;

    /// <inheritdoc />
    public string Name => "Skybrud Redirects lookup cache refresher";

    /// <inheritdoc />
    public void RefreshAll() => _lookupCache.Clear();

    /// <inheritdoc />
    public void Refresh(int id) => _lookupCache.Clear();

    /// <inheritdoc />
    public void Refresh(Guid id) => _lookupCache.Clear();

    /// <inheritdoc />
    public void Remove(int id) => _lookupCache.Clear();

}
