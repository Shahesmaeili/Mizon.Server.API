using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Mizon.Database;

internal static class MigrationFixture
{
    // The early migration history assumes an existing schema. Start the isolated
    // database from the preceding model, round-trip the migrations under test,
    // then advance to the current model used by the operation diagnostics.
    internal static async Task CreateAndExerciseAsync(MizonDatabaseContext database, string[] migrationNames,
        CancellationToken cancellationToken)
    {
        var assembly = database.GetService<IMigrationsAssembly>();
        var migrations = assembly.Migrations.OrderBy(entry => entry.Key, StringComparer.Ordinal).ToArray();
        var exercisedIds = migrationNames.Select(name =>
            migrations.Single(entry => entry.Key.EndsWith("_" + name, StringComparison.Ordinal)).Key).ToArray();
        var first = Array.FindIndex(migrations, entry => entry.Key == exercisedIds[0]);
        var provider = database.Database.ProviderName!;
        var initializer = database.GetService<IModelRuntimeInitializer>();
        var generator = database.GetService<IMigrationsSqlGenerator>();
        var executor = database.GetService<IMigrationCommandExecutor>();
        var connection = database.GetService<IRelationalConnection>();

        var before = assembly.CreateMigration(migrations[first - 1].Value, provider);
        var model = initializer.Initialize(before.TargetModel, designTime: true);
        var baseline = database.GetService<IMigrationsModelDiffer>().GetDifferences(null, model.GetRelationalModel());
        await database.GetService<IRelationalDatabaseCreator>().CreateAsync(cancellationToken);
        await ApplyAsync(baseline, model);

        foreach (var entry in migrations.Skip(first))
        {
            var migration = assembly.CreateMigration(entry.Value, provider);
            var next = initializer.Initialize(migration.TargetModel, designTime: true);
            await ApplyAsync(migration.UpOperations, next);
            if (exercisedIds.Contains(entry.Key))
            {
                await ApplyAsync(migration.DownOperations, model);
                await ApplyAsync(migration.UpOperations, next);
            }
            model = next;
        }

        Task ApplyAsync(IReadOnlyList<Microsoft.EntityFrameworkCore.Migrations.Operations.MigrationOperation> operations,
            IModel target) => executor.ExecuteNonQueryAsync(generator.Generate(operations, target), connection,
                new MigrationExecutionState(), commitTransaction: true, isolationLevel: null,
                cancellationToken: cancellationToken);
    }
}
