using System;

namespace Skybrud.Umbraco.Redirects.Models.Settings;

/// <summary>
/// Class representing the settings for the in-memory lookup cache of the redirects package.
/// </summary>
/// <remarks>
/// When enabled, all redirects are loaded into memory once, and inbound lookups (e.g. via
/// <see cref="Services.IRedirectsService.GetRedirectByUrl(Guid, string)"/>) are then served from memory instead of
/// querying the database for each request. The cache is cleared through Umbraco's distributed cache whenever a
/// redirect is added, saved or deleted through the redirects service, so all servers in a load balanced setup stay
/// in sync.
/// </remarks>
public class RedirectsCacheSettings {

    /// <summary>
    /// Gets or sets whether the in-memory lookup cache is enabled. Default is <see langword="true"/>.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum age of the cache before it is reloaded from the database, even if it hasn't been
    /// cleared. This is a safety net for changes made directly in the database (e.g. via SQL). Default is 30 minutes.
    /// </summary>
    public TimeSpan MaxAge { get; set; } = TimeSpan.FromMinutes(30);

}
