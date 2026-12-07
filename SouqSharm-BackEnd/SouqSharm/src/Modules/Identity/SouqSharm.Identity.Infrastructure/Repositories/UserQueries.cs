using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.Identity.Infrastructure.Repositories;

/// <summary>
/// Team account lists in plain SQL over the TPT tables (users + individuals/merchants): the search spans the email,
/// the phone and the name, which live in different tables and behind value converters. The SQL text is constant;
/// every filter is a typed parameter that switches itself off when null.
/// </summary>
internal sealed class UserQueries(AccountsDbContext context) : IUserQueries
{
    private const string From = """
         FROM identity.users u
         LEFT JOIN identity.individuals i ON i.id = u.id
         LEFT JOIN identity.merchants m ON m.id = u.id
         WHERE u.is_deleted = false
           AND u.account_type IN ('Individual', 'Merchant')
           AND (@type IS NULL OR u.account_type = @type)
           AND (@status IS NULL OR u.status = @status)
           AND (@pattern IS NULL
                OR u.email ILIKE @pattern ESCAPE '\'
                OR u.phone_number LIKE @pattern ESCAPE '\'
                OR (COALESCE(i.first_name, m.first_name, '') || ' ' || COALESCE(i.last_name, m.last_name, '')) ILIKE @pattern ESCAPE '\')
           AND NOT (u.id = ANY(@excluded))
        """;

    private const string CountSql = "SELECT COUNT(*)" + From;

    private const string ListSql = """
        SELECT u.id, u.account_type, u.status,
               TRIM(COALESCE(i.first_name, m.first_name, '') || ' ' || COALESCE(i.last_name, m.last_name, '')) AS display_name,
               u.email::text AS email, u.phone_number, u.email_confirmed, u.phone_confirmed, u.created_at_utc, u.last_login_at_utc
        """ + From + """

         ORDER BY u.created_at_utc DESC, u.id
         LIMIT @take OFFSET @skip
        """;

    public async Task<PagedList<UserRow>> ListAsync(
        AccountType? type,
        UserStatus? status,
        string? search,
        IReadOnlyCollection<Guid> excludeUserIds,
        PageRequest page,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(excludeUserIds);
        ArgumentNullException.ThrowIfNull(page);

        var connection = context.Database.GetDbConnection();
        var opened = connection.State != ConnectionState.Open;
        if (opened)
        {
            await context.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        }

        try
        {
            var total = Convert.ToInt32(
                await ScalarAsync(connection, CountSql, type, status, search, excludeUserIds, page, cancellationToken).ConfigureAwait(false),
                System.Globalization.CultureInfo.InvariantCulture);
            if (total == 0)
            {
                return new PagedList<UserRow>([], page, 0);
            }

            var rows = new List<UserRow>(page.PageSize);
            using var command = Command(connection, ListSql, type, status, search, excludeUserIds, page);
            using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                rows.Add(new UserRow(
                    reader.GetGuid(0),
                    Enum.Parse<AccountType>(reader.GetString(1)),
                    Enum.Parse<UserStatus>(reader.GetString(2)),
                    reader.GetString(3),
                    reader.IsDBNull(4) ? null : reader.GetString(4),
                    reader.IsDBNull(5) ? null : reader.GetString(5),
                    reader.GetBoolean(6),
                    reader.GetBoolean(7),
                    reader.GetFieldValue<DateTimeOffset>(8),
                    reader.IsDBNull(9) ? null : reader.GetFieldValue<DateTimeOffset>(9)));
            }

            return new PagedList<UserRow>(rows, page, total);
        }
        finally
        {
            if (opened)
            {
                await context.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }

    private static async Task<object?> ScalarAsync(
        DbConnection connection, string sql, AccountType? type, UserStatus? status, string? search,
        IReadOnlyCollection<Guid> excluded, PageRequest page, CancellationToken cancellationToken)
    {
        using var command = Command(connection, sql, type, status, search, excluded, page);
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
    }

    private static DbCommand Command(
        DbConnection connection, string sql, AccountType? type, UserStatus? status, string? search,
        IReadOnlyCollection<Guid> excluded, PageRequest page)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add(new NpgsqlParameter("type", NpgsqlDbType.Text) { Value = (object?)type?.ToString() ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("status", NpgsqlDbType.Text) { Value = (object?)status?.ToString() ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("pattern", NpgsqlDbType.Text) { Value = (object?)Pattern(search) ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("excluded", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = excluded.ToArray() });
        command.Parameters.Add(new NpgsqlParameter("take", NpgsqlDbType.Integer) { Value = page.PageSize });
        command.Parameters.Add(new NpgsqlParameter("skip", NpgsqlDbType.Integer) { Value = page.Skip });
        return command;
    }

    /// <summary>"%text%" with the LIKE wildcards in the text escaped, so they match literally.</summary>
    private static string? Pattern(string? search) =>
        string.IsNullOrEmpty(search)
            ? null
            : "%" + search.Replace(@"\", @"\\", StringComparison.Ordinal)
                .Replace("%", @"\%", StringComparison.Ordinal)
                .Replace("_", @"\_", StringComparison.Ordinal) + "%";
}
