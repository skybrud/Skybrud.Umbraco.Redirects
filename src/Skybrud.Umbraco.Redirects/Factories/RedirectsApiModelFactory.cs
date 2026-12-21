using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Skybrud.Essentials.Collections.Enumerables.Extensions;
using Skybrud.Essentials.Strings.Extensions;
using Skybrud.Umbraco.Redirects.Controllers.Api.BackOffice;
using Skybrud.Umbraco.Redirects.Models;
using Skybrud.Umbraco.Redirects.Models.Api;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;

namespace Skybrud.Umbraco.Redirects.Factories;

/// <summary>
/// Model factory for <see cref="RedirectsController"/>.
/// </summary>
public class RedirectsApiModelFactory {

    #region Properties

    /// <summary>
    /// Gets a reference to the dependencies of this instance.
    /// </summary>
    public RedirectsApiModelFactoryDependencies Dependencies { get; }

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance based on the specified <paramref name="dependencies"/>.
    /// </summary>
    /// <param name="dependencies">An instance of <see cref="RedirectsApiModelFactoryDependencies"/>.</param>
    public RedirectsApiModelFactory(RedirectsApiModelFactoryDependencies dependencies) {
        Dependencies = dependencies;
    }

    #endregion

    #region Member methods

    /// <summary>
    /// Returns the localized value for the key with the specified <paramref name="alias"/> within the <c>redirects</c> area.
    /// </summary>
    /// <param name="alias">The alias of the key.</param>
    /// <returns>The localized value.</returns>
    public string Localize(string alias) {
        return Localize(alias, "redirects");
    }

    /// <summary>
    /// Returns the localized value for the key with the specified <paramref name="alias"/> and <paramref name="area"/>.
    /// </summary>
    /// <param name="alias">The alias of the key.</param>
    /// <param name="area">The area in which the key is located.</param>
    /// <returns>The localized value.</returns>
    public string Localize(string alias, string area) {
        return Dependencies.TextService.Localize(area, alias);
    }

    #endregion


    #region CreateRootNodeList(...) + CreateRootNode(...)

    /// <summary>
    /// Maps the specified <paramref name="rootNodes"/> to an instance of <see cref="ApiRootNodeList"/> to be returned in the API.
    /// </summary>
    /// <param name="rootNodes">The list of root nodes to map.</param>
    /// <returns>An instance of <see cref="ApiRootNodeList"/>.</returns>
    public virtual ApiRootNodeList CreateRootNodeList(IReadOnlyList<RedirectRootNode> rootNodes) {
        return new ApiRootNodeList(rootNodes.Select(CreateRootNode));
    }

    /// <summary>
    /// Maps the specified <paramref name="rootNode"/> to an instance of <see cref="ApiRootNode"/>.
    /// </summary>
    /// <param name="rootNode">The root node to map.</param>
    /// <returns>An instance of <see cref="ApiRootNode"/>.</returns>
    public virtual ApiRootNode CreateRootNode(RedirectRootNode rootNode) {
        return new ApiRootNode(rootNode);
    }

    private ApiRootNode CreateRootNode(IRedirect redirect, IContent? content) {

        // A bit hacky to first initialize a "RedirectRootNode" instance here, and then convert it to
        // "RedirectRootNodeModel" right away, but this ensures that we call the "CreateRootNode" method here
        // as well
        RedirectRootNode rn;
        if (content is null) {

            rn = new RedirectRootNode(0, redirect.RootKey, "Not found", "icon-alert color-red", null);

        } else {

            // Get the domains for the root node
            IEnumerable<string> domains = Dependencies.DomainCacheService
                .GetAssigned(content.Id)
                .Select(x => x.Name);

            // Initialize a new root node instance
            rn = new RedirectRootNode(content, domains);

        }

        // Call the virtual method that others can override
        return CreateRootNode(rn);

    }

    #endregion

    #region CreateSearchResult(...)

    /// <summary>
    /// Maps the specified <paramref name="result"/> to a corresponding object to be returned in the API.
    /// </summary>
    /// <param name="result">The search result to be mapped.</param>
    /// <returns>An instance of <see cref="ApiRedirectList"/>.</returns>
    public virtual ApiSearchResult CreateSearchResult(RedirectsSearchResult result) {

        Dictionary<Guid, ApiRootNode> rootNodeLookup = [];
        Dictionary<Guid, IContent> contentLookup = [];
        Dictionary<Guid, IMedia> mediaLookup = [];
        Dictionary<string, ILanguage> languageLookup = [];

        ApiRedirectListPagination pagination = new(result.Pagination);

        IEnumerable<ApiRedirect> items = result.Items
            .Select(redirect => CreateRedirectItem(redirect, rootNodeLookup, contentLookup, mediaLookup, languageLookup));

        return new ApiSearchResult(pagination, items);

    }

    #endregion

    #region CreateRedirectItems(...) + CreateRedirectItem(...)

    /// <summary>
    /// Maps the specified list of <paramref name="redirects"/> to a corresponding object to be returned in the API.
    /// </summary>
    /// <param name="redirects">The list of redirects.</param>
    /// <returns>An instance of <see cref="ApiRedirectList"/>.</returns>
    public virtual ApiRedirectList CreateRedirectList(IReadOnlyList<IRedirect> redirects) {

        Dictionary<Guid, ApiRootNode> rootNodeLookup = [];
        Dictionary<Guid, IContent> contentLookup = [];
        Dictionary<Guid, IMedia> mediaLookup = [];
        Dictionary<string, ILanguage> languageLookup = [];

        IEnumerable<ApiRedirect> items = redirects.Select(redirect => CreateRedirectItem(redirect, rootNodeLookup, contentLookup, mediaLookup, languageLookup));

        return new ApiRedirectList(redirects.Count, items);

    }

    /// <summary>
    /// Maps the specified collection of <paramref name="redirects"/> to a corresponding collection of <see cref="ApiRedirect"/> to be returned in the API.
    /// </summary>
    /// <param name="redirects">The collection of redirects to be mapped.</param>
    /// <returns>A collection of <see cref="ApiRedirect"/>.</returns>
    public virtual IEnumerable<ApiRedirect> CreateRedirectItems(IEnumerable<IRedirect> redirects) {
        Dictionary<Guid, ApiRootNode> rootNodeLookup = new();
        Dictionary<Guid, IContent> contentLookup = new();
        Dictionary<Guid, IMedia> mediaLookup = new();
        Dictionary<string, ILanguage> languageLookup = new();
        return redirects.Select(redirect => CreateRedirectItem(redirect, rootNodeLookup, contentLookup, mediaLookup, languageLookup));
    }

    /// <summary>
    /// Maps the specified <paramref name="redirect"/> to a corresponding <see cref="ApiRedirect"/> to be returned in the API.
    /// </summary>
    /// <param name="redirect">The redirect to be mapped.</param>
    /// <returns>An instance of <see cref="ApiRedirect"/>.</returns>
    public virtual ApiRedirect CreateRedirect(IRedirect redirect) {
        Dictionary<Guid, ApiRootNode> rootNodeLookup = new();
        Dictionary<Guid, IContent> contentLookup = new();
        Dictionary<Guid, IMedia> mediaLookup = new();
        Dictionary<string, ILanguage> languageLookup = new();
        return CreateRedirectItem(redirect, rootNodeLookup, contentLookup, mediaLookup, languageLookup);
    }

    private ApiRedirect CreateRedirectItem(IRedirect redirect, Dictionary<Guid, ApiRootNode> rootNodeLookup, Dictionary<Guid, IContent> contentLookup, Dictionary<Guid, IMedia> mediaLookup, Dictionary<string, ILanguage> languageLookup) {

        ApiRootNode? rootNode = null;
        if (redirect.RootKey != Guid.Empty) {
            if (!rootNodeLookup.TryGetValue(redirect.RootKey, out rootNode)) {
                if (!contentLookup.TryGetValue(redirect.RootKey, out IContent? content)) {
                    content = Dependencies.ContentService.GetById(redirect.RootKey);
                    if (content != null) contentLookup.Add(content.Key, content);
                }
                rootNode = CreateRootNode(redirect, content);
                rootNodeLookup.Add(rootNode.Key, rootNode);
            }
        }

        string? urlWarning = null;
        if (redirect.Url.StartsWith("/media/")) {
            IMedia? media = Dependencies.MediaService.GetMediaByPath(redirect.Url);
            if (media is not null) urlWarning = "mediaExistsAtUrl";
        } else {
            Guid? key;
            if (rootNode is not null) {
                key = Dependencies.DocumentUrlService.GetDocumentKeyByRoute(redirect.Url, null, rootNode.Id, false);
            } else {
                key = Dependencies.DocumentUrlService.GetDocumentKeyByRoute(redirect.Url, null, null, false);
            }
            if (key is not null && Dependencies.ContentCache.GetById(key.Value) is not null) urlWarning = "pageExistsAtUrl";
        }

        ApiRedirectDestination destination;
        if (redirect.Destination.Type == RedirectDestinationType.Content) {

            if (!contentLookup.TryGetValue(redirect.Destination.Key, out IContent? content)) {
                content = Dependencies.ContentService.GetById(redirect.Destination.Key);
                if (content != null) contentLookup.Add(content.Key, content);
            }

            // Initialize a new destination object
            destination = new ApiRedirectDestination(redirect, content);

            // If the destination refers to a specific culture, we fetch some additional information about the culture
            if (redirect.Destination.Culture.HasValue(out string? culture)) {
                destination.Culture = culture;
                if (languageLookup.TryGetValue(culture, out ILanguage? language)) {
                    destination.CultureName = language.CultureName;
                } else {
                    language = Dependencies.LanguageService.GetAsync(culture).Result;
                    if (language is not null) {
                        languageLookup.Add(culture, language);
                        destination.CultureName = language.CultureName;
                    }
                }
            }

            // Look up the current URL and name of the destination (with respect for the selected culture)
            if (TryGetContent(redirect.Destination.Key, out IPublishedContent? published)) {

                string url = published.Url(destination.Culture);
                if (!string.IsNullOrEmpty(url)) destination.Url = url;

                string name = published.Name(destination.Culture);
                if (!string.IsNullOrEmpty(name)) destination.Name = name;

            }

            // Set the backoffice URL of the page
            destination.BackOfficeUrl = $"/umbraco/section/content/workspace/document/edit/{redirect.Destination.Key}";

        } else if (redirect.Destination.Type == RedirectDestinationType.Media) {

            if (!mediaLookup.TryGetValue(redirect.Destination.Key, out IMedia? media)) {
                media = Dependencies.MediaService.GetById(redirect.Destination.Key);
                if (media != null) mediaLookup.Add(media.Key, media);
            }

            // Initialize a new destination object
            destination = new ApiRedirectDestination(redirect, media);

            // Look up the current URL of the destination
            if (TryGetMedia(redirect.Destination.Key, out IPublishedContent? published)) {
                string url = published.Url();
                if (!string.IsNullOrEmpty(url)) destination.Url = url;
            }

            // Set the backoffice URL of the media
            destination.BackOfficeUrl = $"/umbraco/section/content/workspace/document/edit/{redirect.Destination.Key}";

        } else {

            destination = new ApiRedirectDestination(redirect);

        }

        // Determine the Umbraco base URL, if any
        string? inboundBaseUrl;
        if (redirect.RootKey != Guid.Empty) {
            inboundBaseUrl = Dependencies.ContentCache.GetById(redirect.RootKey)?.Url(mode: UrlMode.Absolute).TrimEnd('/');
        } else if (!string.IsNullOrWhiteSpace(Dependencies.RedirectsSettings.FrontendUrl)) {
            inboundBaseUrl = Dependencies.RedirectsSettings.FrontendUrl.TrimEnd('/');
        } else {
            inboundBaseUrl = null;
        }

        // Initialize and return a new API model for the redirect
        return new ApiRedirect(redirect, rootNode, destination) {
            FullUrl = inboundBaseUrl + redirect.Url,
            UrlWarning = urlWarning
        };

    }

    /// <summary>
    /// Creates and returns a new <see cref="ApiUser"/> instance based on the specified <paramref name="user"/>.
    /// </summary>
    /// <param name="user">An instance of <see cref="IUser"/> representing the Umbraco user.</param>
    /// <returns>An instance of <see cref="ApiUser"/>.</returns>
    public virtual ApiUser CreateUser(IUser user) {
        return new ApiUser {
            Id = user.Id,
            Key = user.Key,
            Groups = user.Groups.SelectList(x => x.Alias)
        };
    }

    /// <summary>
    /// Attempts to get the content with the specified <paramref name="key"/>.
    /// </summary>
    /// <param name="key">The GUID key of the content.</param>
    /// <param name="result">When this method returns, holds the <see cref="IPublishedContent"/> representing the content if successful; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if successful; otherwise, <see langword="false"/>.</returns>
    protected virtual bool TryGetContent(Guid key, [NotNullWhen(true)] out IPublishedContent? result) {
        result = Dependencies.ContentCache.GetById(key);
        return result is not null;

    }

    /// <summary>
    /// Attempts to get the media with the specified <paramref name="key"/>.
    /// </summary>
    /// <param name="key">The GUID key of the media.</param>
    /// <param name="result">When this method returns, holds the <see cref="IPublishedContent"/> representing the media if successful; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if successful; otherwise, <see langword="false"/>.</returns>
    protected virtual bool TryGetMedia(Guid key, [NotNullWhen(true)] out IPublishedContent? result) {
        result = Dependencies.MediaCache.GetById(key);
        return result is not null;
    }

    #endregion

}