using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using Newtonsoft.Json;
using Umbraco.Cms.Core.Models;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace Skybrud.Umbraco.Redirects.Models.Api;

public class ApiRootNode {

    #region Properties

    [JsonProperty("id")]
    [JsonPropertyName("id")]
    public required int Id { get; set; }

    [JsonProperty("key")]
    [JsonPropertyName("key")]
    public required Guid Key { get; set; }

    [JsonProperty("name")]
    [JsonPropertyName("name")]
    public required string? Name { get; set; }

    [JsonProperty("icon")]
    [JsonPropertyName("icon")]
    public required string? Icon { get; set; }

    [JsonProperty("backOfficeUrl")]
    [JsonPropertyName("backOfficeUrl")]
    public required string? BackOfficeUrl { get; set; }

    [JsonProperty("domains")]
    [JsonPropertyName("domains")]
    public required IReadOnlyList<string> Domains { get; set; }

    #endregion

    #region Constructors

    public ApiRootNode() { }

    [SetsRequiredMembers]
    public ApiRootNode(IRedirect redirect, IContent? content, string[]? domains) {
        Id = content?.Id ?? 0;
        Key = content?.Key ?? redirect.RootKey;
        Name = content?.Name;
        Icon = content?.ContentType.Icon;
        Domains = domains ?? [];
        BackOfficeUrl = $"/umbraco/section/content/workspace/document/edit/{Key}";
    }

    [SetsRequiredMembers]
    public ApiRootNode(RedirectRootNode rootNode) {
        Id = rootNode.Id;
        Key = rootNode.Key;
        Name = rootNode.Name;
        Icon = rootNode.Icon;
        Domains = rootNode.Domains;
        BackOfficeUrl = $"/umbraco/section/content/workspace/document/edit/{Key}";
    }

    [SetsRequiredMembers]
    public ApiRootNode(ApiRootNode existing) {
        Id = existing.Id;
        Key = existing.Key;
        Name = existing.Name;
        Icon = existing.Icon;
        Domains = existing.Domains;
        BackOfficeUrl = existing.BackOfficeUrl;
    }

    #endregion

}