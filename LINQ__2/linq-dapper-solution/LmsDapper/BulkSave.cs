using Microsoft.Data.SqlClient;
using RepoDb;

namespace LmsDapper;

public static class BulkSave
{
    public static void Setup() => GlobalConfiguration.Setup().UseSqlServer();

    public static async Task<int> UpdateStudentsAsync(SqlConnection connection, IEnumerable<StudentUpdate> updates)
    {
        using var transaction = connection.BeginTransaction();
        int updated = await connection.BulkUpdateAsync(
            "[identity].[StudentProfiles]",
            updates,
            qualifiers: Field.From("StudentNumber"),
            bulkCopyTimeout: 600,
            transaction: transaction);
        transaction.Commit();
        return updated;
    }
}
