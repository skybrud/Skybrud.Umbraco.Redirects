using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Web;
using Humanizer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NPoco;
using Skybrud.Umbraco.Redirects.Caching;
using Skybrud.Essentials.Collections.Enumerables.Extensions;
using Skybrud.Essentials.Common;
using Skybrud.Essentials.Strings.Extensions;
using Skybrud.Umbraco.Redirects.Exceptions;
using Skybrud.Umbraco.Redirects.Extensions;
using Skybrud.Umbraco.Redirects.Models;
using Skybrud.Umbraco.Redirects.Models.Dtos;
using Skybrud.Umbraco.Redirects.Notifications;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Infrastructure.Scoping;
using Umbraco.Extensions;

namespace Skybrud.Umbraco.Redirects.Services;

/// <summary>
/// Default implementation of the <see cref="IRedirectsService"/> interface.
/// </summary>
public class RedirectsService : IRedirectsService {

    private readonly IEventAggregator _eventAggregator;
    private readonly IScopeProvider _scopeProvider;
    private readonly IDomainService _domains;
    private readonly IContentService _contentService;
    private readonly IUmbracoContextAccessor _umbracoContextAccessor;
    private readonly RedirectsLookupCache _lookupCache;
    private readonly DistributedCache _distributedCache;
    private readonly ILogger<RedirectsService> _logger;

    #region Constructors

    /// <summary>
    /// Initializes a new instance based on the specified <paramref name="dependencies"/>.
    /// </summary>
    /// <param name="dependencies">An instance of <see cref="RedirectsServiceDependencies"/>.</param>
    public RedirectsService(RedirectsServiceDependencies dependencies) {
        _eventAggregator = dependencies.EventAggregator;
        _scopeProvider = dependencies.ScopeProvider;
        _domains = dependencies.Domains;
        _contentService = dependencies.ContentService;
        _umbracoContextAccessor = dependencies.UmbracoContextAccessor;
        _lookupCache = dependencies.LookupCache;
        _distributedCache = dependencies.DistributedCache;
        _logger = dependencies.Logger;
    }

    #endregion

    #region Redirect CRUD methods

    /// <summary>
    /// Adds a new redirect with the specified <paramref name="options"/>.
    /// </summary>
    /// <param name="options">The options describing the redirect.</param>
    /// <returns>An instance of <see cref="IRedirect"/> representing the created redirect.</returns>
    public IRedirect AddRedirect(AddRedirectOptions options) {

        // Input validation
        ArgumentNullException.ThrowIfNull(options);

        // Initialize a new redirect DTO
        RedirectDto dto = new() {
            Key = Guid.NewGuid(),
            DestinationType = nameof(RedirectDestinationType.Url),
            CreateDate = DateTime.UtcNow,
            UpdateDate = DateTime.UtcNow
        };

        // For content nodes, we should try to get the current URL of the content item (e.g. following the selected culture)
        if (options.Destination.Type is RedirectDestinationType.Content && _umbracoContextAccessor.TryGetUmbracoContext(out IUmbracoContext? umbracoContext)) {
            IPublishedContent? content = umbracoContext.Content.GetById(options.Destination.Key);
            if (content is not null) {
                options.Destination.Name = content.Name(culture: options.Destination.Culture);
                options.Destination.Url = content.Url(culture: options.Destination.Culture);
            }
        }

        // Initialize a new redirect
        Redirect redirect = new(dto) {
            RootKey = options.RootNodeKey,
            Url = options.OriginalUrl,
            Type = options.Type,
            ForwardQueryString = options.ForwardQueryString,
            Destination = new RedirectDestination {
                Key = options.Destination.Key,
                Name = options.Destination.Name,
                Url = options.Destination.Url,
                Query = options.Destination.Query.NullIfWhiteSpace(),
                Fragment = options.Destination.Fragment.NullIfWhiteSpace(),
                Type = options.Destination.Type,
                Culture = options.Destination.Culture.NullIfWhiteSpace()
            }
        };

        // Validate the original URL. The URL must be a relative URL starting with a forward slash ("/"). If the URL is invalid, we throw an exception
        if (string.IsNullOrWhiteSpace(redirect.Url) || !redirect.Url.StartsWith('/')) {
            throw new RedirectsInvalidUrlException(redirect);
        }

        // Does a matching redirect already exist? (checked against the database rather than the lookup cache)
        if (GetRedirectByPathAndQuery(options.RootNodeKey, redirect.Path, redirect.QueryString, useCache: false) != null) {
            throw new RedirectAlreadyExistsException(redirect);
        }

        // Create a new scope
        using (IScope scope = _scopeProvider.CreateScope()) {

            // Insert the new DTO in the database
            try {
                scope.Database.Insert(redirect.Dto);
            } catch (Exception ex) {
                throw new RedirectsException("Unable to insert redirect into the database.", ex);
            }

            // Persist the redirect to the database
            scope.Complete();

        }

        // Clear the lookup cache now that the change has been committed
        ClearLookupCache();

        // Get the created redirect again
        IRedirect? result = GetRedirectById(redirect.Id);
        if (result is null) throw new RedirectsException("Failed creating redirect.");

        // Broadcast the notification that a redirect was created
        _eventAggregator.Publish(new RedirectAddedNotification(redirect));

        // Return the redirect
        return redirect;

    }

    /// <summary>
    /// Returns the redirect with the specified numeric <paramref name="id"/>, or <see langword="null"/> if not found.
    /// </summary>
    /// <param name="id">The numeric ID of the redirect.</param>
    /// <returns>An instance of <see cref="IRedirect"/>, or <see langword="null"/> if not found.</returns>
    public IRedirect? GetRedirectById(int id) {

        // Validate the input
        if (id == 0) throw new ArgumentException("Parameter 'id' must have a value.", nameof(id));

        RedirectDto? dto;

        using (IScope scope = _scopeProvider.CreateScope()) {

            // Generate the SQL for the query
            var sql = scope.SqlContext.Sql()
                .Select<RedirectDto>()
                .From<RedirectDto>()
                .Where<RedirectDto>(x => x.Id == id);

            // Make the call to the database
            dto = scope.Database.FirstOrDefault<RedirectDto>(sql);
            scope.Complete();

        }

        // Wrap the database row
        return dto == null ? null : new Redirect(dto);

    }

    /// <summary>
    /// Returns the redirect matching the specified GUID <paramref name="key"/>, or <see langword="null"/> if not found.
    /// </summary>
    /// <param name="key">The GUID key of the redirect.</param>
    /// <returns>An instance of <see cref="IRedirect"/>, or <see langword="null"/> if not found.</returns>
    public IRedirect? GetRedirectByKey(Guid key) {

        // Validate the input
        if (key == Guid.Empty) throw new ArgumentException("Parameter 'key' must have a value.", nameof(key));

        RedirectDto? dto;

        using (IScope scope = _scopeProvider.CreateScope()) {

            // Generate the SQL for the query
            var sql = scope.SqlContext.Sql()
                .Select<RedirectDto>()
                .From<RedirectDto>()
                .Where<RedirectDto>(x => x.Key == key);

            // Make the call to the database
            dto = scope.Database.FirstOrDefault<RedirectDto>(sql);
            scope.Complete();

        }

        // Wrap the database row
        return dto == null ? null : new Redirect(dto);

    }

    /// <summary>
    /// Gets the redirect matching the specified <paramref name="path"/> and <paramref name="query"/>, or <see langword="null"/> if not found.
    /// </summary>
    /// <param name="rootNodeKey">The key of the root node. Use <see cref="Guid.Empty"/> for a global redirect.</param>
    /// <param name="path">The path of the redirect.</param>
    /// <param name="query">The query string of the redirect.</param>
    /// <returns>An instance of <see cref="Redirect"/>, or <see langword="null"/> if not found.</returns>
    public virtual IRedirect? GetRedirectByPathAndQuery(Guid rootNodeKey, string path, string? query) {
        return GetRedirectByPathAndQuery(rootNodeKey, path, query, useCache: true);
    }

    /// <summary>
    /// Returns a list of redirects matching the specified <paramref name="path"/> and <paramref name="query"/>, or <see langword="null"/> if not found.
    /// </summary>
    /// <param name="rootNodeKey">The key of the root node. Use <see cref="Guid.Empty"/> for a global redirect.</param>
    /// <param name="path">The path of the redirect.</param>
    /// <param name="query">The query string of the redirect.</param>
    /// <returns>An instance of <see cref="Redirect"/>, or <see langword="null"/> if not found.</returns>
    public virtual IReadOnlyList<IRedirect> GetRedirectsByPathAndQuery(Guid rootNodeKey, string path, string? query) {

        // Some input validation
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentNullException(nameof(path));

        path = path.Trim().TrimEnd('/');
        query = query.NullIfWhiteSpace();

        IReadOnlyList<RedirectDto> dtos = GetCandidateDtos(rootNodeKey, path, query, useCache: true);

        // Return an empty list if we haven't found any redirects at this point
        if (dtos.Count == 0) return [];

        // Filter and wrap the DTOs
        return dtos
            .Where(x => MatchesQueryString(x, query))
            .Select(x => new Redirect(x))
            .ToList();

    }

    private IRedirect? GetRedirectByPathAndQuery(Guid rootNodeKey, string path, string? query, bool useCache) {

        // Some input validation
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentNullException(nameof(path));

        path = path.Trim().TrimEnd('/');
        query = query.NullIfWhiteSpace();

        IReadOnlyList<RedirectDto> dtos = GetCandidateDtos(rootNodeKey, path, query, useCache);

        // Return null if we haven't found any redirects at this point
        if (dtos.Count == 0) return null;

        // Find the first redirect matching the query string
        RedirectDto? dto = dtos.FirstOrDefault(x => MatchesQueryString(x, query));

        // Wrap the DTO
        return dto == null ? null : new Redirect(dto);

    }

    /// <summary>
    /// To support query string forwarding, we should only return a redirect that match either of the two criteria listed below:
    /// - query string forwarding isn't enabled and the query string is an exact match
    /// - query string forwarding is enabled and the query string is part of the query string of the inbound URI
    /// </summary>
    private static bool MatchesQueryString(RedirectDto x, string? query) {
        string query1 = query is null ? string.Empty : $"&{query}&";
        return (!x.ForwardQueryString && query.InvariantEquals(x.QueryString)) || (x.QueryString is null || x.QueryString.Length == 0 || query1.InvariantContains($"&{x.QueryString}&") && x.ForwardQueryString);
    }

    /// <summary>
    /// Returns the redirects matching <paramref name="rootNodeKey"/>, <paramref name="path"/> and
    /// <paramref name="query"/>, with site specific redirects before global redirects. The query string is
    /// matched further by <see cref="MatchesQueryString"/>.
    /// </summary>
    private IReadOnlyList<RedirectDto> GetCandidateDtos(Guid rootNodeKey, string path, string? query, bool useCache) {

        if (useCache && _lookupCache.IsEnabled) {

            // Same filter as the SQL below, evaluated against the in-memory cache. Path and query string comparisons
            // are case-insensitive like the default SQL Server collation
            IEnumerable<RedirectDto> matches = _lookupCache.GetByPath(path)
                .Where(x => x.RootKey == Guid.Empty || (rootNodeKey != Guid.Empty && x.RootKey == rootNodeKey))
                .Where(x => query is null
                    ? x.QueryString is null || x.ForwardQueryString
                    : string.Equals(x.QueryString, query, StringComparison.OrdinalIgnoreCase) || x.ForwardQueryString);

            // Site specific redirects first, then global redirects (equivalent of "ORDER BY RootKey DESC")
            if (rootNodeKey != Guid.Empty) matches = matches.OrderBy(x => x.RootKey == Guid.Empty ? 1 : 0);

            // Return copies, so callers modifying a returned redirect don't modify the cache
            return matches.Select(x => x.Clone()).ToList();

        }

        using IScope scope = _scopeProvider.CreateScope();

        // Generate the base of the SQL for the query
        var sql = scope.SqlContext.Sql()
            .Select<RedirectDto>()
            .From<RedirectDto>();

        // If a specific root node isn't specified, the WHERE clause can be simplified a bit. On the other
        // hand, if a specific root node is specified, the WHERE clause should be looking for both site
        // specific redirects and global redirects. In case there is a match for both a site specific redirect
        // and a global redirect, the ORDER BY clause is used to ensure that we're looking at site specific
        // redirects first, then global redirects second
        if (rootNodeKey == Guid.Empty) {
            if (query is null) {
                sql = sql
                    .Where<RedirectDto>(x => x.RootKey == Guid.Empty && x.Path == path && (x.QueryString == null || x.ForwardQueryString));
            } else {
                sql = sql
                    .Where<RedirectDto>(x => x.RootKey == Guid.Empty && x.Path == path && (x.QueryString == query || x.ForwardQueryString));
            }
        } else {
            if (query is null) {
                sql = sql
                    .Where<RedirectDto>(x => (x.RootKey == rootNodeKey || x.RootKey == Guid.Empty) && x.Path == path && (x.QueryString == null || x.ForwardQueryString))
                    .OrderByDescending<RedirectDto>(x => x.RootKey);
            } else {
                sql = sql
                    .Where<RedirectDto>(x => (x.RootKey == rootNodeKey || x.RootKey == Guid.Empty) && x.Path == path && (x.QueryString == query || x.ForwardQueryString))
                    .OrderByDescending<RedirectDto>(x => x.RootKey);
            }
        }

        // Make the call to the database
        List<RedirectDto> dtos = scope.Database.Fetch<RedirectDto>(sql);

        // Finish the scope
        scope.Complete();

        return dtos;

    }

    /// <summary>
    /// Clears the in-memory lookup cache on all servers (via Umbraco's distributed cache).
    /// </summary>
    protected virtual void ClearLookupCache() {

        // Clear the local cache right away, so the current server never serves a stale redirect
        _lookupCache.Clear();

        // Notify the other servers in a load balanced setup (and the local server, which is harmless)
        try {
            _distributedCache.RefreshAll(RedirectsCacheRefresher.UniqueId);
        } catch (Exception ex) {
            _logger.LogError(ex, "Failed notifying other servers to clear the redirects lookup cache.");
        }

    }

    /// <summary>
    /// Returns the first redirect matching the specified <paramref name="request"/>, or <see langword="null"/> if the request does not match any redirects.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>An instance of <see cref="IRedirect"/>, or <see langword="null"/> if no matching redirects were found.</returns>
    public IRedirect? GetRedirectByRequest(HttpRequest request) {

        // Get the URI from the request
        Uri uri = request.GetUriForRedirects();

        // Look for redirects by the URI
        return GetRedirectByUri(uri);

    }

    /// <summary>
    /// Returns the first redirect matching the specified <paramref name="uri"/>, or <see langword="null"/> if the URI does not match any redirects.
    /// </summary>
    /// <param name="uri">The URI of the request.</param>
    /// <returns>An instance of <see cref="IRedirect"/>, or <see langword="null"/> if no matching redirects were found.</returns>
    public IRedirect? GetRedirectByUri(Uri uri) {

        // Get the decoded path
        string path = HttpUtility.UrlDecode(uri.AbsolutePath);

        // Get the query string
        string? query = uri.PathAndQuery.Split('?').Skip(1).FirstOrDefault();

        // Get the current Umbraco context
        _umbracoContextAccessor.TryGetUmbracoContext(out IUmbracoContext? umbracoContext);

        // Determine the root node via domain of the request
        Guid rootKey = Guid.Empty;
        if (TryGetDomain(uri, out Domain? domain)) {
            IPublishedContent? root = umbracoContext?.Content.GetById(domain.ContentId);
            if (root != null) rootKey = root.Key;
        }

        // Look for a matching redirect
        return GetRedirectByPathAndQuery(rootKey, path, query);

    }

    /// <summary>
    /// Gets the redirect matching the specified <paramref name="url"/>.
    /// </summary>
    /// <param name="rootNodeKey">The GUID of the root/side node. Use <see cref="Guid.Empty"/> for a global redirect.</param>
    /// <param name="url">The URL of the redirect.</param>
    /// <returns>An instance of <see cref="IRedirect"/>, or <see langword="null"/> if not found.</returns>
    public virtual IRedirect? GetRedirectByUrl(Guid rootNodeKey, string url) {
        url.Split('?', out string path, out string? query);
        return GetRedirectByPathAndQuery(rootNodeKey, path, query);
    }

    /// <summary>
    /// Returns a redirect matching the specified <paramref name="url"/>, optionally limited to the specified root node.
    /// </summary>
    /// <param name="url">The URL of the redirect.</param>
    /// <param name="rootNodeKey"> The key of the root node to match, or <see langword="null"/> to match redirects across all root nodes.</param>
    /// <returns>An instance of <see cref="IRedirect"/>, or <see langword="null"/> if no matching redirect is found.</returns>
    public virtual IReadOnlyList<IRedirect> GetRedirectsByUrl(string url, Guid? rootNodeKey = null) {

        if (string.IsNullOrWhiteSpace(url)) throw new ArgumentNullException(nameof(url));

        url.Split('#')[0].Split('?', out string path, out string? query);

        return GetRedirectsByPathAndQuery(rootNodeKey ?? Guid.Empty, path, query);

    }

    /// <summary>
    /// Returns redirects matching the specified <paramref name="url"/>, optionally limited to the specified root node.
    /// </summary>
    /// <param name="url">The URL of the redirects.</param>
    /// <param name="rootNodeKey"> The key of the root node to match, or <see langword="null"/> to match redirects across all root nodes.</param>
    /// <returns>A list of matching redirects.</returns>
    public virtual IRedirect? GetRedirectByUrl(string url, Guid? rootNodeKey = null) {
        if (string.IsNullOrWhiteSpace(url)) throw new ArgumentNullException(nameof(url));
        url.Split('#')[0].Split('?', out string path, out string? query);
        return GetRedirectByPathAndQuery(rootNodeKey ?? Guid.Empty, path, query);
    }



















    /// <summary>
    /// Returns a list of all redirects.
    /// </summary>
    /// <returns>A list of <see cref="IRedirect"/>.</returns>
    public IReadOnlyList<IRedirect> GetRedirects() {

        // Create a new scope
        using IScope scope = _scopeProvider.CreateScope();

        // Generate the SQL for the query
        Sql<ISqlContext> sql = scope.SqlContext
            .Sql()
            .Select<RedirectDto>()
            .From<RedirectDto>();

        // Make the call to the database
        IReadOnlyList<IRedirect> redirects = scope.Database
            .Fetch<RedirectDto>(sql)
            .SelectList(Redirect.CreateFromDto);

        scope.Complete();

        return redirects;

    }

    /// <summary>
    /// Returns a paginated list of redirects matching the specified <paramref name="options"/>.
    /// </summary>
    /// <param name="options">The options the returned redirects should match.</param>
    /// <returns>An instance of <see cref="RedirectsSearchResult"/>.</returns>
    public RedirectsSearchResult GetRedirects(RedirectsSearchOptions options) {

        if (options == null) throw new ArgumentNullException(nameof(options));

        // Create a new scope
        using IScope scope = _scopeProvider.CreateScope();

        // Generate the SQL for the query
        var sql = scope.SqlContext.Sql().Select<RedirectDto>().From<RedirectDto>();

        // Search by the root node
        if (options.RootNodeKey != null) {
            sql = sql.Where<RedirectDto>(x => x.RootKey == options.RootNodeKey.Value);
        }

        // Search by the type
        if (options.Type is { Count: > 0 }) {
            // TODO: Support multiple types
            string type = options.Type.ToPascalCase();
            sql = sql.Where<RedirectDto>(x => x.DestinationType == type);
        }

        // Search by the text
        if (string.IsNullOrWhiteSpace(options.Text) == false) {

            string[] parts = options.Text.Split('?');

            if (parts.Length == 1) {
                if (int.TryParse(options.Text, out int redirectId)) {
                    sql = sql.Where<RedirectDto>(x => x.Id == redirectId || x.Path.Contains(options.Text) || x.QueryString!.Contains(options.Text));
                } else if (Guid.TryParse(options.Text, out Guid redirectKey)) {
                    sql = sql.Where<RedirectDto>(x => x.Key == redirectKey || x.Path.Contains(options.Text) || x.QueryString!.Contains(options.Text));
                } else {
                    string[] words = options.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    foreach (string word in words) {
                        string value = word;
                        sql = sql.Where<RedirectDto>(x =>
                            x.Path.Contains(value) ||
                            x.QueryString!.Contains(value) ||
                            x.DestinationName!.Contains(value) ||
                            x.DestinationUrl!.Contains(value)
                        );
                    }
                }
            } else {
                string url = parts[0];
                string query = parts[1];
                sql = sql.Where<RedirectDto>(x => (
                    x.Path.Contains(options.Text)
                    ||
                    (x.Path.Contains(url) && x.QueryString!.Contains(query))
                ));
            }
        }

        // Order the redirects
        sql = sql.OrderByDescending<RedirectDto>(x => x.UpdateDate);

        // Make the call to the database
        List<RedirectDto> all = scope.Database.Fetch<RedirectDto>(sql);

        // Calculate variables used for the pagination
        int limit = options.Limit;
        int pages = (int) Math.Ceiling(all.Count / (double) limit);
        int page = Math.Max(1, Math.Min(options.Page, pages));
        int offset = (page * limit) - limit;

        // Apply pagination and wrap the database rows
        IReadOnlyList<IRedirect> items = all
            .Skip(offset)
            .Take(limit)
            .SelectList(x => (IRedirect) Redirect.CreateFromDto(x));

        // Wrap the search result
        RedirectsSearchResult result = new(all.Count, limit, offset, page, pages, items);

        // Complete the scope
        scope.Complete();

        // Return the result
        return result;

    }

    /// <summary>
    /// Returns a list of redirects where the destination matches the specified <paramref name="nodeType"/> and <paramref name="nodeId"/>.
    /// </summary>
    /// <param name="nodeType">The type of the destination node.</param>
    /// <param name="nodeId">The numeric ID of the destination node.</param>
    /// <returns>A list of <see cref="IRedirect"/>.</returns>
    public virtual IReadOnlyList<IRedirect> GetRedirectsByNodeId(RedirectDestinationType nodeType, int nodeId) {
        if (nodeType == RedirectDestinationType.Url) throw new RedirectsException($"Unsupported node type: {nodeType}");
        return GetRedirectsByNodeId(nodeType.ToString(), nodeId);
    }

    /// <summary>
    /// Returns a list of redirects where the destination matches the specified <paramref name="nodeType"/>, <paramref name="nodeId"/> and <paramref name="culture"/>.
    /// </summary>
    /// <param name="nodeType">The type of the destination node.</param>
    /// <param name="nodeId">The numeric ID of the destination node.</param>
    /// <param name="culture">The culture the returned redirects should match.</param>
    /// <returns>A list of <see cref="IRedirect"/>.</returns>
    public IReadOnlyList<IRedirect> GetRedirectsByNodeId(RedirectDestinationType nodeType, int nodeId, string? culture) {
        IReadOnlyList<IRedirect> redirects = GetRedirectsByNodeId(nodeType, nodeId);
        return string.IsNullOrWhiteSpace(culture) ? redirects : redirects.Where(x => culture.InvariantEquals(x.Destination.Culture)).ToArray();
    }

    /// <summary>
    /// Returns a list of redirects where the destination matches the specified <paramref name="nodeType"/> and <paramref name="nodeKey"/>.
    /// </summary>
    /// <param name="nodeType">The type of the destination node.</param>
    /// <param name="nodeKey">The key (GUID) of the destination node.</param>
    /// <returns>A list of <see cref="IRedirect"/>.</returns>
    public virtual IReadOnlyList<IRedirect> GetRedirectsByNodeKey(RedirectDestinationType nodeType, Guid nodeKey) {
        if (nodeType == RedirectDestinationType.Url) throw new RedirectsException($"Unsupported node type: {nodeType}");
        return GetRedirectsByNodeKey(nodeType.ToString(), nodeKey);
    }

    /// <summary>
    /// Returns a list of redirects where the destination matches the specified <paramref name="nodeType"/>, <paramref name="nodeKey"/> and <paramref name="culture"/>.
    /// </summary>
    /// <param name="nodeType">The type of the destination node.</param>
    /// <param name="nodeKey">The key (GUID) of the destination node.</param>
    /// <param name="culture">The culture the returned redirects should match.</param>
    /// <returns>A list of <see cref="IRedirect"/>.</returns>
    public IReadOnlyList<IRedirect> GetRedirectsByNodeKey(RedirectDestinationType nodeType, Guid nodeKey, string? culture) {
        var redirects = GetRedirectsByNodeKey(nodeType, nodeKey);
        return string.IsNullOrWhiteSpace(culture) ? redirects : redirects.Where(x => culture.InvariantEquals(x.Destination.Culture)).ToArray();
    }

    /// <summary>
    /// Returns a list of redirects where the destination matches the specified <paramref name="nodeType"/> and <paramref name="nodeId"/>.
    /// </summary>
    /// <param name="nodeType">The type of the destination node.</param>
    /// <param name="nodeId">The numeric ID of the destination node.</param>
    /// <returns>A list of <see cref="IRedirect"/>.</returns>
    protected virtual IReadOnlyList<IRedirect> GetRedirectsByNodeId(string nodeType, int nodeId) {

        // Create a new scope
        using var scope = _scopeProvider.CreateScope();

        // Generate the SQL for the query
        Sql<ISqlContext> sql = scope.SqlContext
            .Sql()
            .Select<RedirectDto>()
            .From<RedirectDto>()
            .Where<RedirectDto>(x => x.DestinationType == nodeType && x.DestinationId == nodeId);

        // Make the call to the database
        var rows = scope.Database
            .Fetch<RedirectDto>(sql)
            .Select(x => (IRedirect) Redirect.CreateFromDto(x))
            .ToArray();

        // Complete the scope
        scope.Complete();

        return rows;

    }


    /// <summary>
    /// Returns a list of redirects where the destination matches the specified <paramref name="nodeType"/> and <paramref name="nodeKey"/>.
    /// </summary>
    /// <param name="nodeType">The type of the destination node.</param>
    /// <param name="nodeKey">The key (GUID) of the destination node.</param>
    /// <returns>A list of <see cref="IRedirect"/>.</returns>
    protected virtual IRedirect[] GetRedirectsByNodeKey(string nodeType, Guid nodeKey) {

        // Create a new scope
        using var scope = _scopeProvider.CreateScope();

        // Generate the SQL for the query
        Sql<ISqlContext> sql = scope.SqlContext
            .Sql()
            .Select<RedirectDto>().From<RedirectDto>()
            .Where<RedirectDto>(x => x.DestinationType == nodeType && x.DestinationKey == nodeKey);

        // Make the call to the database
        var rows = scope.Database
            .Fetch<RedirectDto>(sql)
            .Select(x => (IRedirect) Redirect.CreateFromDto(x))
            .ToArray();

        // Complete the scope
        scope.Complete();

        return rows;

    }

    /// <summary>
    /// Saves the specified <paramref name="redirect"/>.
    /// </summary>
    /// <param name="redirect">The redirected to be saved.</param>
    /// <returns>The saved <paramref name="redirect"/>.</returns>
    public IRedirect SaveRedirect(IRedirect redirect) {

        // Some input validation
        if (redirect == null) throw new ArgumentNullException(nameof(redirect));

        // This implementation only supports the "Redirect class"
        if (redirect is not Redirect r) throw new ArgumentException($"Redirect type is not supported: {redirect.GetType()}", nameof(redirect));

        // Check whether another redirect matches the new URL and query string (checked against the database rather than the lookup cache)
        IRedirect? existing = GetRedirectByPathAndQuery(redirect.RootKey, redirect.Path, redirect.QueryString, useCache: false);
        if (existing != null && existing.Id != redirect.Id) {
            throw new RedirectAlreadyExistsException(redirect);
        }

        // Update the timestamp for when the redirect was modified
        redirect.UpdateDate = DateTime.UtcNow;

        // Create a new scope
        using (IScope scope = _scopeProvider.CreateScope()) {

            // Update the redirect in the database
            try {
                scope.Database.Update(r.Dto);
            } catch (Exception ex) {
                throw new RedirectsException($"Failed updating redirect with key '{redirect.Key}'.", ex);
            }

            // Complete the scope
            scope.Complete();

        }

        // Clear the lookup cache now that the change has been committed
        ClearLookupCache();

        // Broadcast the notification that a redirect was saved
        _eventAggregator.Publish(new RedirectSavedNotification(redirect));

        // Return the redirect
        return redirect;

    }

    /// <summary>
    /// Deletes the specified <paramref name="redirect"/>.
    /// </summary>
    /// <param name="redirect">The redirect to be deleted.</param>
    public virtual void DeleteRedirect(IRedirect redirect) {

        // Some input validation
        if (redirect == null) throw new ArgumentNullException(nameof(redirect));

        // This implementation only supports the "Redirect class"
        if (redirect is not Redirect r) throw new ArgumentException($"Redirect type is not supported: {redirect.GetType()}", nameof(redirect));

        // Create a new scope
        using (IScope scope = _scopeProvider.CreateScope()) {

            // Remove the redirect from the database
            try {
                scope.Database.Delete(r.Dto);
            } catch (Exception ex) {
                throw new RedirectsException($"Failed deleting redirect with key '{redirect.Key}.", ex);
            }

            // Complete the scope
            scope.Complete();

        }

        // Clear the lookup cache now that the change has been committed
        ClearLookupCache();

        // Broadcast the notification that a redirect was deleted
        _eventAggregator.Publish(new RedirectDeletedNotification(redirect));

    }

    #endregion

    #region Redirect destination URL

    /// <summary>
    /// Returns the calculated destination URL for the specified <paramref name="redirect"/>.
    /// </summary>
    /// <param name="redirect">The redirect.</param>
    /// <returns>The destination URL.</returns>
    public virtual string GetDestinationUrl(IRedirectBase redirect) {
        return GetDestinationUrl(redirect, null);
    }

    /// <summary>
    /// Returns the calculated destination URL for the specified <paramref name="redirect"/>.
    /// </summary>
    /// <param name="redirect">The redirect.</param>
    /// <param name="uri">The inbound URL.</param>
    /// <returns>The destination URL.</returns>
    public virtual string GetDestinationUrl(IRedirectBase redirect, Uri? uri) {

        // Ideally a redirect should always have a destination URL. If it doesn't, it indicates a malformed redirect
        if (string.IsNullOrWhiteSpace(redirect.Destination.Url)) throw new PropertyNotSetException(nameof(redirect.Destination.Url), "Redirect does not specify a destination URL.");

        // Get the query string (if any)
        string? query = redirect.Destination.Query;

        // Get the fragment (if any)
        string? fragment = redirect.Destination.Fragment;

        // Merge the existing query string with the query string of "uri" (e.g. from the inbound request)
        if (uri != null && uri.Query.HasValue() && redirect.ForwardQueryString) query = MergeQueryString(query, uri.Query);

        // For content and media, we need to look up the most recent URL
        IPublishedContent? content = null;
        switch (redirect.Destination.Type) {

            case RedirectDestinationType.Content:
                if (_umbracoContextAccessor.TryGetUmbracoContext(out IUmbracoContext? context)) {
                    content = context.Content.GetById(redirect.Destination.Key);
                }
                break;

            case RedirectDestinationType.Media:
                if (_umbracoContextAccessor.TryGetUmbracoContext(out context)) {
                    content = context.Media.GetById(redirect.Destination.Key);
                }
                break;

        }

        // For legacy reasons, the package saves empty values as empty strings instead of null values, but for
        // variants, specifying an empty string or null when calling the "Url" method gives you different results,
        // so we need to account for that
        string? culture = redirect.Destination.Culture.NullIfWhiteSpace();

        // If the destination is a published content or media item, we try to get the current URL of that item
        // instead of the saved URL, as the item's URL may have changed. Content that vary by culture are a bit
        // tricky, as the extension "Url()" extension method will return "#" if supplied an unsupported culture
        string? contentUrl = null;
        if (content is not null) {
            if (string.IsNullOrWhiteSpace(culture)) {
                contentUrl = content.Url();
            } else {
                contentUrl = content.Url(culture);
                if (contentUrl == "#" || string.IsNullOrWhiteSpace(contentUrl)) contentUrl = content.Url();
            }
        }

        // Better be sure
        if (contentUrl == "#") contentUrl = null;

        // Put the destination URL back together
        return RedirectsUtils.ConcatUrl(contentUrl ?? redirect.Destination.Url, query, fragment);

    }

    #endregion

    #region Other public methods

    /// <summary>
    /// Returns a list of all domains (<see cref="RedirectDomain"/>) registered in Umbraco.
    /// </summary>
    /// <returns>A list of <see cref="RedirectDomain"/>.</returns>
    public IReadOnlyList<RedirectDomain> GetDomains() {
        return _domains
            .GetAllAsync(false).Result
            .Select(RedirectDomain.GetFromDomain)
            .ToArray()!;
    }

    /// <summary>
    /// Returns a list of all rode nodes configured in Umbraco.
    /// </summary>
    /// <returns>A list of <see cref="RedirectRootNode"/> representing the root nodes.</returns>
    public IReadOnlyList<RedirectRootNode> GetRootNodes() {

        // Multiple domains may be configured for a single node, so we need to group the domains before proceeding
        IEnumerable<IGrouping<int, RedirectDomain>> domainsByRootNodeId = GetDomains().GroupBy(x => x.RootNodeId);

        return (
            from domainGroup in domainsByRootNodeId
            let content = _contentService.GetById(domainGroup.First().RootNodeId)
            where content is { Trashed: false }
            orderby content.Id
            select RedirectRootNode.GetFromContent(content, domainGroup)
        ).ToArray();

    }

    #endregion

    #region Protected helper methods

    /// <summary>
    /// Returns the combined query string value for <paramref name="query1"/> and <paramref name="query2"/>.
    /// </summary>
    /// <param name="query1">The first query string.</param>
    /// <param name="query2">The second query string.</param>
    /// <returns>The combined query string.</returns>
    protected virtual string MergeQueryString(string? query1, string query2) {
        if (!query1.HasValue()) return query2.TrimStart('?');
        return query1 + "&" + query2.TrimStart('?');
    }

    /// <summary>
    /// Attempts to get the domain matching the specified <paramref name="uri"/>.
    /// </summary>
    /// <param name="uri">The URI to match.</param>
    /// <param name="domain">When this method returns, holds an instance of <see cref="Domain"/> representing the matched domain if successful; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if successful; otherwise, <see langword="false"/>.</returns>
    protected virtual bool TryGetDomain(Uri uri, [NotNullWhen(true)] out Domain? domain) {
        domain = DomainUtils.FindDomainForUri(_domains, uri);
        return domain != null;
    }

    #endregion

}