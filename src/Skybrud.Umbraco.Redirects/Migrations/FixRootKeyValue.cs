using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Skybrud.Umbraco.Redirects.Models.Schemas;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Migrations;

namespace Skybrud.Umbraco.Redirects.Migrations;

internal class FixRootKeyValue : AsyncMigrationBase {

    private readonly IContentService _contentService;
    private readonly ILogger<FixRootKeyValue> _logger;

    public FixRootKeyValue(IMigrationContext context, IContentService contentService, ILogger<FixRootKeyValue> logger) : base(context) {
        _contentService = contentService;
        _logger = logger;
    }

    protected override Task MigrateAsync() {

        if (TableExists(RedirectSchema.TableName) == false) return Task.CompletedTask;

        string tableName = SqlSyntax.GetQuotedTableName(RedirectSchema.TableName);
        string rootIdColumn = SqlSyntax.GetQuotedColumnName(nameof(RedirectSchema.RootId));
        string rootKeyColumn = SqlSyntax.GetQuotedColumnName(nameof(RedirectSchema.RootKey));
        string keyColumn = SqlSyntax.GetQuotedColumnName(nameof(RedirectSchema.Key));

        var rows = Database.Fetch<Row>($"SELECT * FROM {tableName} WHERE {rootIdColumn} > 0 AND {rootKeyColumn} = @0;", Guid.Empty);

        foreach (var row in rows) {

            // Get the content node
            var content = _contentService.GetById(row.RootId);

            // Write to the log if the root node wasn't found
            if (content == null) {
                _logger.LogError("Root node with ID {RootId} could not be found for redirect with key {Key}.", row.RootId, row.Key);
                continue;
            }

            // Update the redirect in the database
            Database.Execute($"UPDATE {tableName} SET {rootKeyColumn} = @0 WHERE {keyColumn} = @1;", content.Key, row.Key);

        }

        return Task.CompletedTask;

    }

    public class Row {

        public Guid Key { get; set; }

        public int RootId { get; set; }

    }

}