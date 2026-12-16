using BlackLaceResin.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;

namespace BlackLaceResin.Infrastructure;

public sealed class UserRepository(IWebHostEnvironment environment, IPasswordHasher<SiteUser> hasher)
{
    private readonly string dummyHash = hasher.HashPassword(new SiteUser(0, "", "", false), Guid.NewGuid().ToString());

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(environment.ContentRootPath, "App_Data", "catalog.db"),
            ForeignKeys = true,
            DefaultTimeout = 30
        }.ToString());
        connection.Open();
        return connection;
    }

    public void Initialize()
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS SiteUsers (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Username TEXT NOT NULL,
                NormalizedUsername TEXT NOT NULL UNIQUE,
                PasswordHash TEXT NOT NULL,
                IsAdmin INTEGER NOT NULL CHECK (IsAdmin IN (0, 1))
            );
            """;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public SiteUser? Register(string username, string password)
    {
        username = username.Trim();
        var normalized = username.ToUpperInvariant();
        var candidate = new SiteUser(0, username, "", false);
        var hash = hasher.HashPassword(candidate, password);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO SiteUsers (Username, NormalizedUsername, PasswordHash, IsAdmin)
            SELECT $name, $normalized, $hash, CASE WHEN EXISTS (SELECT 1 FROM SiteUsers) THEN 0 ELSE 1 END
            WHERE NOT EXISTS (SELECT 1 FROM SiteUsers WHERE NormalizedUsername = $normalized)
            RETURNING Id, Username, PasswordHash, IsAdmin;
            """;
        command.Parameters.AddWithValue("$name", username);
        command.Parameters.AddWithValue("$normalized", normalized);
        command.Parameters.AddWithValue("$hash", hash);
        SiteUser? user;
        using (var reader = command.ExecuteReader()) user = reader.Read() ? Read(reader) : null;
        transaction.Commit();
        return user;
    }

    public SiteUser? Authenticate(string username, string password)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Username, PasswordHash, IsAdmin FROM SiteUsers WHERE NormalizedUsername = $name";
        command.Parameters.AddWithValue("$name", username.Trim().ToUpperInvariant());
        SiteUser? user;
        using (var reader = command.ExecuteReader()) user = reader.Read() ? Read(reader) : null;
        var result = hasher.VerifyHashedPassword(user ?? new SiteUser(0, "", "", false), user?.PasswordHash ?? dummyHash, password);
        if (user is null || result == PasswordVerificationResult.Failed) return null;
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            using var update = connection.CreateCommand();
            update.CommandText = "UPDATE SiteUsers SET PasswordHash=$new WHERE Id=$id AND PasswordHash=$old";
            update.Parameters.AddWithValue("$new", hasher.HashPassword(user, password));
            update.Parameters.AddWithValue("$id", user.Id);
            update.Parameters.AddWithValue("$old", user.PasswordHash);
            update.ExecuteNonQuery();
        }
        return user;
    }

    public SiteUser? Get(long id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Username, PasswordHash, IsAdmin FROM SiteUsers WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }

    public IReadOnlyList<SiteUser> GetAll()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Username, PasswordHash, IsAdmin FROM SiteUsers ORDER BY Username COLLATE NOCASE";
        using var reader = command.ExecuteReader();
        var users = new List<SiteUser>();
        while (reader.Read()) users.Add(Read(reader));
        return users;
    }

    public bool Promote(long id)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE SiteUsers SET IsAdmin=1 WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    private static SiteUser Read(SqliteDataReader reader) => new(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3) == 1);
}
