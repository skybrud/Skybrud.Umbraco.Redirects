using Microsoft.Extensions.Logging;
using Skybrud.Umbraco.Redirects.Caching;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Infrastructure.Scoping;

namespace Skybrud.Umbraco.Redirects.Services;

/// <summary>
/// Class representing the dependencies for the <see cref="RedirectsService"/> class.
/// </summary>
public class RedirectsServiceDependencies {

    #region Properties

    /// <summary>
    /// Gets the reference to the current <see cref="ILogger{RedirectsService}"/>.
    /// </summary>
    internal ILogger<RedirectsService> Logger { get; }

    /// <summary>
    /// Gets the reference to the current <see cref="IEventAggregator"/>.
    /// </summary>
    public IEventAggregator EventAggregator { get; }

    /// <summary>
    /// Gets the reference to the current <see cref="IScopeProvider"/>.
    /// </summary>
    public IScopeProvider ScopeProvider { get; }

    /// <summary>
    /// Gets the reference to the current <see cref="IDomainService"/>.
    /// </summary>
    public IDomainService Domains { get; }

    /// <summary>
    /// Gets the reference to the current <see cref="IContentService"/>.
    /// </summary>
    public IContentService ContentService { get; }

    /// <summary>
    /// Gets the reference to the current <see cref="IUmbracoContextAccessor"/>.
    /// </summary>
    public IUmbracoContextAccessor UmbracoContextAccessor { get; }

    /// <summary>
    /// Gets the reference to the current <see cref="RedirectsLookupCache"/>.
    /// </summary>
    public RedirectsLookupCache LookupCache { get; }

    /// <summary>
    /// Gets the reference to the current <see cref="Umbraco.Cms.Core.Cache.DistributedCache"/>.
    /// </summary>
    public DistributedCache DistributedCache { get; }

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance based on the specified dependencies.
    /// </summary>
    /// <param name="logger"></param>
    /// <param name="eventAggregator"></param>
    /// <param name="scopeProvider"></param>
    /// <param name="domains"></param>
    /// <param name="contentService"></param>
    /// <param name="umbracoContextAccessor"></param>
    /// <param name="lookupCache"></param>
    /// <param name="distributedCache"></param>
    public RedirectsServiceDependencies(ILogger<RedirectsService> logger, IEventAggregator eventAggregator, IScopeProvider scopeProvider, IDomainService domains, IContentService contentService, IUmbracoContextAccessor umbracoContextAccessor, RedirectsLookupCache lookupCache, DistributedCache distributedCache) {
        Logger = logger;
        EventAggregator = eventAggregator;
        ScopeProvider = scopeProvider;
        Domains = domains;
        ContentService = contentService;
        UmbracoContextAccessor = umbracoContextAccessor;
        LookupCache = lookupCache;
        DistributedCache = distributedCache;
    }

    #endregion

}