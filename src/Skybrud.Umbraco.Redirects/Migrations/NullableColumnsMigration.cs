using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using NPoco;
using Skybrud.Umbraco.Redirects.Models.Dtos;
using Umbraco.Cms.Infrastructure.Migrations;

namespace Skybrud.Umbraco.Redirects.Migrations;

internal class NullableColumnsMigration : AsyncMigrationBase {

    private readonly IWebHostEnvironment _webHostEnvironment;

    public NullableColumnsMigration(IMigrationContext context, IWebHostEnvironment webHostEnvironment) : base(context) {
        _webHostEnvironment = webHostEnvironment;
    }

    protected override Task MigrateAsync() {

        try {
            // Save a backup of all redirects
            RedirectsUtils.SaveBackup(_webHostEnvironment, Database);

            string quotedTableName = SqlSyntax.GetQuotedTableName(RedirectDto.TableName);

            if (DatabaseType == DatabaseType.SQLite) {
                const string oldTableName = $"{RedirectDto.TableName}Old";
                string quotedOldTableName = SqlSyntax.GetQuotedTableName(oldTableName);
                Rename.Table(RedirectDto.TableName).To(oldTableName).Do();
                Create.Table<RedirectDto>().Do();
                Database.Execute($"INSERT INTO {quotedTableName} SELECT * FROM {quotedOldTableName};");
                Delete.Table(oldTableName).Do();
            } else {
                Alter
                    .Table(RedirectDto.TableName)
                    .AlterColumn(nameof(RedirectDto.QueryString)).AsString().Nullable()
                    .AlterColumn(nameof(RedirectDto.DestinationQuery)).AsString().Nullable()
                    .AlterColumn(nameof(RedirectDto.DestinationFragment)).AsString().Nullable()
                    .AlterColumn(nameof(RedirectDto.DestinationCulture)).AsString().Nullable()
                    .Do();
            }

            string queryStringColumn = SqlSyntax.GetQuotedColumnName(nameof(RedirectDto.QueryString));
            string destinationQueryColumn = SqlSyntax.GetQuotedColumnName(nameof(RedirectDto.DestinationQuery));
            string destinationFragmentColumn = SqlSyntax.GetQuotedColumnName(nameof(RedirectDto.DestinationFragment));
            string destinationCultureColumn = SqlSyntax.GetQuotedColumnName(nameof(RedirectDto.DestinationCulture));

            Database.Execute($"UPDATE {quotedTableName} SET {queryStringColumn} = NULL WHERE {queryStringColumn} = '';");
            Database.Execute($"UPDATE {quotedTableName} SET {destinationQueryColumn} = NULL WHERE {destinationQueryColumn} = '';");
            Database.Execute($"UPDATE {quotedTableName} SET {destinationFragmentColumn} = NULL WHERE {destinationFragmentColumn} = '';");
            Database.Execute($"UPDATE {quotedTableName} SET {destinationCultureColumn} = NULL WHERE {destinationCultureColumn} = '';");

            return Task.CompletedTask;

        } catch (Exception ex) {

            throw new Exception("Failed migration for Skybrud.Umbraco.Redirects. See the Umbraco log for more information.", ex);

        }

    }

}