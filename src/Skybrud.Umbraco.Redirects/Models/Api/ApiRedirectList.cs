using System.Collections.Generic;
using System.Text.Json.Serialization;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member

namespace Skybrud.Umbraco.Redirects.Models.Api;

public class ApiRedirectList {

    [JsonPropertyName("total")]
    public int Total { get; }

    [JsonPropertyName("items")]
    public IEnumerable<ApiRedirect> Items { get; }

    public ApiRedirectList(int total, IEnumerable<ApiRedirect> items) {
        Total = total;
        Items = items;
    }

}