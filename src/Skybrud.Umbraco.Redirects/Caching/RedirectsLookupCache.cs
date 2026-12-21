using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Skybrud.Umbraco.Redirects.Models.Dtos;
using Skybrud.Umbraco.Redirects.Models.Settings;
using Umbraco.Cms.Infrastructure.Scoping;
using Umbraco.Extensions;

namespace Skybrud.Umbraco.Redirects.Caching;

/// <summary>
/// In-memory cache of all redirects, used for inbound lookups by path.
/// </summary>
/// <remarks>
/// The cache is loaded lazily on the first lookup, and holds an immutable snapshot of all redirects grouped by path.
/// It is cleared by <see cref="RedirectsCacheRefresher"/> (via Umbraco's distributed cache) whenever a redirect is
/// added, saved or deleted, and reloaded when older than <see cref="RedirectsCacheSettings.MaxAge"/>.
/// </remarks>
public class RedirectsLookupCache {

    private readonly IScopeProvider _scopeProvider;
    private readonly IOptionsMonitor<RedirectsSettings> _settings;
    private readonly ILogger<RedirectsLookupCache> _logger;
    private readonly Lock _lock = new();

    private Snapshot? _snapshot;
    private long _version;

    #region Properties

    /// <summary>
    /// Gets whether the cache is enabled via <see cref="RedirectsCacheSettings.Enabled"/>.
    /// </summary>
    public bool IsEnabled => _settings.CurrentValue.Cache.Enabled;

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    public RedirectsLookupCache(IScopeProvider scopeProvider, IOptionsMonitor<RedirectsSettings> settings, ILogger<RedirectsLookupCache> logger) {
        _scopeProvider = scopeProvider;
        _settings = settings;
        _logger = logger;
    }

    #endregion

    #region Member methods

    /// <summary>
    /// Returns all redirects whose path matches <paramref name="path"/> (case-insensitive, like the default SQL Server
    /// collation). The returned DTOs are shared and must not be modified.
    /// </summary>
    /// <param name="path">The path, already normalized by the caller (trimmed, without trailing slash).</param>
    /// <returns>The matching redirects, or an empty list.</returns>
    public IReadOnlyList<RedirectDto> GetByPath(string path) {
        return GetSnapshot().ByPath.TryGetValue(path, out RedirectDto[]? dtos) ? dtos : [];
    }

    /// <summary>
    /// Clears the cache on the current server. The next lookup reloads all redirects from the database.
    /// </summary>
    /// <remarks>
    /// To clear the cache on all servers, use <c>DistributedCache.RefreshAll(RedirectsCacheRefresher.UniqueId)</c>.
    /// </remarks>
    public void Clear() {
        lock (_lock) {
            _version++;
            _snapshot = null;
        }
    }

    private Snapshot GetSnapshot() {

        Snapshot? snapshot = Volatile.Read(ref _snapshot);
        if (snapshot is not null && !IsExpired(snapshot)) return snapshot;

        long version;
        lock (_lock) {
            snapshot = _snapshot;
            if (snapshot is not null && !IsExpired(snapshot)) return snapshot;
            version = _version;
        }

        // Load outside the lock so a slow database doesn't block "Clear". Concurrent callers may load at the same
        // time, which is harmless as the table is small and the last result wins
        snapshot = Load();

        lock (_lock) {
            // Only store the snapshot if the cache wasn't cleared while loading, as the snapshot may then be stale
            if (_version == version) _snapshot = snapshot;
        }

        return snapshot;

    }

    private bool IsExpired(Snapshot snapshot) {
        TimeSpan maxAge = _settings.CurrentValue.Cache.MaxAge;
        return maxAge > TimeSpan.Zero && Stopwatch.GetElapsedTime(snapshot.LoadedTimestamp) > maxAge;
    }

    private Snapshot Load() {

        long started = Stopwatch.GetTimestamp();

        List<RedirectDto> dtos;

        using (IScope scope = _scopeProvider.CreateScope()) {
            var sql = scope.SqlContext.Sql()
                .Select<RedirectDto>()
                .From<RedirectDto>();
            dtos = scope.Database.Fetch<RedirectDto>(sql);
            scope.Complete();
        }

        // Group by path. Within each group, keep the database order by ID so results are deterministic
        Dictionary<string, RedirectDto[]> byPath = dtos
            .Where(x => x.Path is not null)
            .GroupBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.Id).ToArray(), StringComparer.OrdinalIgnoreCase);

        _logger.LogDebug("Loaded {Count} redirects into the lookup cache in {Elapsed} ms.", dtos.Count, Stopwatch.GetElapsedTime(started).TotalMilliseconds);

        return new Snapshot(byPath, Stopwatch.GetTimestamp());

    }

    #endregion

    private sealed record Snapshot(Dictionary<string, RedirectDto[]> ByPath, long LoadedTimestamp);

}
