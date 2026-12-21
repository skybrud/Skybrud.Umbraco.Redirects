using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Skybrud.Umbraco.Redirects.Models.Api;

#pragma warning disable CS1591

public class ApiSearchResult {

    [JsonPropertyName("pagination")]
    public ApiRedirectListPagination Pagination { get; }

    [JsonPropertyName("items")]
    public IEnumerable<ApiRedirect> Items { get; }

    public ApiSearchResult(ApiRedirectListPagination pagination, IEnumerable<ApiRedirect> items) {
        Pagination = pagination;
        Items = items;
    }

}