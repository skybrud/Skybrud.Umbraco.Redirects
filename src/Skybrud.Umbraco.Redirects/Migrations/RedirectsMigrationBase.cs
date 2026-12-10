using Umbraco.Cms.Infrastructure.Migrations;

#pragma warning disable 1591

namespace Skybrud.Umbraco.Redirects.Migrations;

public abstract class RedirectsMigrationBase : AsyncMigrationBase {

    protected RedirectsMigrationBase(IMigrationContext context) : base(context) { }

    protected void DropColumn(string tableName, string columnName) {
        Delete.Column(columnName).FromTable(tableName).Do();
    }

    protected void DropColumnIfExists(string tableName, string columnName) {
        if (ColumnExists(tableName, columnName)) DropColumn(tableName, columnName);
    }

}