using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Skybrud.Essentials.Strings.Extensions;
using Skybrud.Umbraco.Redirects.Exceptions;
using Skybrud.Umbraco.Redirects.Models.Api;
using Skybrud.Umbraco.Redirects.Models.Settings;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace Skybrud.Umbraco.Redirects.Helpers;

/// <summary>
/// Backoffice helper class for the redirects package.
/// </summary>
public class RedirectsBackOfficeHelper {

    #region Properties

    /// <summary>
    /// Gets a reference to the dependencies of this instance.
    /// </summary>
    protected RedirectsBackOfficeHelperDependencies Dependencies { get; }

    /// <summary>
    /// Gets a reference to the current backoffice user.
    /// </summary>
    public IUser? CurrentUser => Dependencies.BackOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;

    /// <summary>
    /// Gets a reference to the redirects settings.
    /// </summary>
    public RedirectsSettings Settings => Dependencies.RedirectsSettings.Value;

    /// <summary>
    /// Gets the current <see cref="CultureInfo"/>.
    /// </summary>
    public CultureInfo CurrentCulture {
        get {
            try {
                if (CurrentUser is { } user && user.Language.HasValue(out string? language)) {
                    return CultureInfo.GetCultureInfo(language);
                }
            } catch {
                // Hello there!
            }
            return CultureInfo.CurrentCulture;
        }
    }

    #endregion

    #region Constructors

    /// <summary>
    /// Initializes a new instance based on the specified <paramref name="dependencies"/>.
    /// </summary>
    /// <param name="dependencies">An instance of <see cref="RedirectsBackOfficeHelperDependencies"/>.</param>
    public RedirectsBackOfficeHelper(RedirectsBackOfficeHelperDependencies dependencies) {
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

    /// <summary>
    /// Attempts to get the <see cref="IPublishedContent"/> with the specified <paramref name="id"/>.
    /// </summary>
    /// <param name="id">The numeric ID.</param>
    /// <param name="result">When this method returns, holds the <see cref="IPublishedContent"/> if successful; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if successful; otherwise, <see langword="false"/>.</returns>
    public virtual bool TryGetContent(int id, [NotNullWhen(true)] out IPublishedContent? result) {

        if (Dependencies.UmbracoContextAccessor.TryGetUmbracoContext(out IUmbracoContext? context)) {
            result = context.Content.GetById(id);
            return result is not null;
        }

        result = null;
        return false;

    }

    /// <summary>
    /// Attempts to get the <see cref="IPublishedContent"/> with the specified <paramref name="key"/>.
    /// </summary>
    /// <param name="key">The GUID key.</param>
    /// <param name="result">When this method returns, holds the <see cref="IPublishedContent"/> if successful; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if successful; otherwise, <see langword="false"/>.</returns>
    public virtual bool TryGetContent(Guid key, [NotNullWhen(true)] out IPublishedContent? result) {

        if (Dependencies.UmbracoContextAccessor.TryGetUmbracoContext(out IUmbracoContext? context)) {
            result = context.Content.GetById(key);
            return result is not null;
        }

        result = null;
        return false;

    }

    /// <summary>
    /// Attempts to get the media with the specified <paramref name="id"/>.
    /// </summary>
    /// <param name="id">The numeric ID of the media.</param>
    /// <param name="result">When this method returns, holds the <see cref="IPublishedContent"/> representing the media if successful; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if successful; otherwise, <see langword="false"/>.</returns>
    public virtual bool TryGetMedia(int id, [NotNullWhen(true)] out IPublishedContent? result) {

        if (Dependencies.UmbracoContextAccessor.TryGetUmbracoContext(out IUmbracoContext? context)) {
            result = context.Media.GetById(id);
            return result is not null;
        }

        result = null;
        return false;

    }

    /// <summary>
    /// Returns a list of the aliases of the user groups of the current backoffice user.
    /// </summary>
    /// <returns>A list of user group aliases.</returns>
    public IReadOnlyList<string> GetUserGroups() {
        return CurrentUser?.Groups.Select(x => x.Alias).ToArray() ?? [];
    }

    /// <summary>
    /// Returns the culture keys available for the specified <paramref name="content"/>. If the content is not culture variant, an empty list is returned.
    /// </summary>
    /// <param name="content">The published content.</param>
    /// <returns>A list of culture keys.</returns>
    public virtual IReadOnlyList<string> GetCultureKeys(IPublishedContent content) {
        string[] cultures = content.Cultures.Keys.ToArray();
        return cultures is [""] ? [] : cultures;
    }

    /// <summary>
    /// Returns a list of <see cref="ApiCulture"/> for the specified <paramref name="content"/>. If the content is not culture variant, an empty list is returned.
    /// </summary>
    /// <param name="content">The published content.</param>
    /// <returns>A list of culture items.</returns>
    public virtual async Task<IReadOnlyList<ApiCulture>> GetCultureItems(IPublishedContent content) {
        List<ApiCulture> temp = [];
        foreach (string cultureKey in GetCultureKeys(content)) {
            ILanguage? language = await Dependencies.LanguageService.GetAsync(cultureKey);
            temp.Add(new ApiCulture {
                Alias = cultureKey,
                Name = language?.CultureName,
                NodeName = content.Name(culture: cultureKey),
                Url = content.Url(culture: cultureKey)
            });
        }
        return temp;
    }

    /// <summary>
    /// Returns a list of <see cref="ApiCulture"/> for the specified <paramref name="content"/>. If the content is not culture variant, an empty list is returned.
    /// </summary>
    /// <param name="content">The published content.</param>
    /// <returns>A list of culture items.</returns>
    public virtual async Task<IReadOnlyList<ApiCulture>> GetCultureItems(IContent content) {
        List<ApiCulture> temp = [];
        foreach (string cultureKey in content.PublishedCultures) {
            ILanguage? language = await Dependencies.LanguageService.GetAsync(cultureKey);
            TryGetContent(content.Key, out IPublishedContent? published);
            temp.Add(new ApiCulture {
                Alias = cultureKey,
                Name = language?.CultureName,
                NodeName = content.GetPublishName(cultureKey),
                Url = published?.Url(culture: cultureKey)
            });
        }
        return temp;
    }

    /// <summary>
    /// Returns the localized message of <paramref name="exception"/>.
    /// </summary>
    /// <param name="exception">The exception to get the localized message for.</param>
    /// <returns>The localized message.</returns>
    public string Localize(RedirectsUserException exception) {
        return Localize(exception, CurrentCulture);
    }

    /// <summary>
    /// Returns the localized message of <paramref name="exception"/>.
    /// </summary>
    /// <param name="exception">The exception to get the localized message for.</param>
    /// <param name="culture">The culture to use for localization.</param>
    /// <returns>The localized message.</returns>
    public virtual string Localize(RedirectsUserException exception, CultureInfo culture) {

        int pos = exception.UserMessageKey.IndexOf('_');

        string area = pos == -1 ? "skybrud" : exception.UserMessageKey[..pos];
        string alias = pos == -1 ? exception.UserMessageKey : exception.UserMessageKey[(pos + 1)..];

        string[] tokens = [.. exception.UserMessageArgs.Select(x => string.Format(culture, "{0}", x))];

        return Dependencies.TextService.Localize(area, alias, culture, tokens);

    }

    #endregion

}