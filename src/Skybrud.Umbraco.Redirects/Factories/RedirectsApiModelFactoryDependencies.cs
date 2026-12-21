using Microsoft.Extensions.Options;
using Skybrud.Umbraco.Redirects.Models.Settings;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services;

namespace Skybrud.Umbraco.Redirects.Factories;

/// <summary>
/// Class representing the dependencies for the <see cref="RedirectsApiModelFactory"/> class.
/// </summary>
public class RedirectsApiModelFactoryDependencies {

    private readonly IOptions<RedirectsSettings> _redirectsSettings;

    #region Properties

    /// <summary>
    /// Gets a reference to the options for the redirects page.
    /// </summary>
    public RedirectsSettings RedirectsSettings => _redirectsSettings.Value;

    /// <summary>
    /// Gets a reference to the current <see cref="IDocumentUrlService"/>.
    /// </summary>
    public IDocumentUrlService DocumentUrlService { get; }

    /// <summary>
    /// Gets the reference to the current <see cref="IContentService"/>.
    /// </summary>
    public IContentService ContentService { get; }

    /// <summary>
    /// Gets the reference to the current <see cref="IMediaService"/>.
    /// </summary>
    public IMediaService MediaService { get; }

    /// <summary>
    /// Gets a reference to the current <see cref="ILanguageService"/>.
    /// </summary>
    public ILanguageService LanguageService { get; }

    /// <summary>
    /// Gets the reference to the current <see cref="ILocalizedTextService"/>.
    /// </summary>
    public ILocalizedTextService TextService { get; }

    /// <summary>
    /// Gets a reference to the current <see cref="IPublishedContentCache"/>.
    /// </summary>
    public IPublishedContentCache ContentCache { get; }

    /// <summary>
    /// Gets a reference to the current <see cref="IPublishedMediaCache"/>.
    /// </summary>
    public IPublishedMediaCache MediaCache { get; }

    /// <summary>
    /// Gets a reference to the current <see cref="DomainCacheService"/>.
    /// </summary>
    public IDomainCacheService DomainCacheService { get; }

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance based on the specified dependencies.
    /// </summary>
    /// <param name="redirectsSettings"></param>
    /// <param name="languageService"></param>
    /// <param name="textService"></param>
    /// <param name="contentCache"></param>
    /// <param name="mediaCache"></param>
    /// <param name="documentUrlService"></param>
    /// <param name="contentService"></param>
    /// <param name="mediaService"></param>
    /// <param name="domainCacheService"></param>
    public RedirectsApiModelFactoryDependencies(IOptions<RedirectsSettings> redirectsSettings, IDocumentUrlService documentUrlService, IContentService contentService, IMediaService mediaService, ILanguageService languageService, ILocalizedTextService textService, IPublishedContentCache contentCache, IPublishedMediaCache mediaCache, IDomainCacheService domainCacheService) {
        _redirectsSettings = redirectsSettings;
        DocumentUrlService = documentUrlService;
        ContentService = contentService;
        MediaService = mediaService;
        LanguageService = languageService;
        TextService = textService;
        ContentCache = contentCache;
        MediaCache = mediaCache;
        DomainCacheService = domainCacheService;
    }

    #endregion

}