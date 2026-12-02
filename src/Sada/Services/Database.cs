using Microsoft.Data.Sqlite;

namespace Sada.Services;

/// <summary>
/// Local SQLite storage (%LOCALAPPDATA%\Sada\sada.db).
///
/// Schema (v1):
///   meta(key, value)                       – schema version etc.
///   settings(key, value)                   – "app" => AppSettings JSON
///   profiles(id, name, sort, data, updated_utc) – one row per profile, data = Profile JSON
///
/// Each profile is stored as a JSON document so that new fields can be added
/// without database migrations; the relational part keeps ordering and fast lookup.
/// </summary>
public sealed class Database
{
    public const int SchemaVersion = 1;
    private readonly string _connectionString;

    public string FilePath { get; }

    public Database(string path)
    {
        FilePath = path;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = true,
        }.ToString();
        Initialize();
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(_connectionString);
        c.Open();
        return c;
    }

    private static void Exec(SqliteConnection c, string sql, SqliteTransaction? tx = null)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private void Initialize()
    {
        using var c = Open();
        Exec(c, "PRAGMA journal_mode=WAL;");
        Exec(c, "PRAGMA synchronous=NORMAL;");
        Exec(c, "CREATE TABLE IF NOT EXISTS meta(key TEXT PRIMARY KEY, value TEXT);");
        Exec(c, "CREATE TABLE IF NOT EXISTS settings(key TEXT PRIMARY KEY, value TEXT NOT NULL);");
        Exec(c, @"CREATE TABLE IF NOT EXISTS profiles(
                    id TEXT PRIMARY KEY,
                    name TEXT NOT NULL,
                    sort INTEGER NOT NULL DEFAULT 0,
                    data TEXT NOT NULL,
                    updated_utc TEXT NOT NULL);");
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT OR REPLACE INTO meta(key, value) VALUES('schema_version', $v);";
        cmd.Parameters.AddWithValue("$v", SchemaVersion.ToString());
        cmd.ExecuteNonQuery();
    }

    public string? GetSetting(string key)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT value FROM settings WHERE key = $k;";
        cmd.Parameters.AddWithValue("$k", key);
        return cmd.ExecuteScalar() as string;
    }

    public void SetSetting(string key, string value)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO settings(key, value) VALUES($k, $v) ON CONFLICT(key) DO UPDATE SET value = excluded.value;";
        cmd.Parameters.AddWithValue("$k", key);
        cmd.Parameters.AddWithValue("$v", value);
        cmd.ExecuteNonQuery();
    }

    public List<string> LoadProfileJson()
    {
        var list = new List<string>();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT data FROM profiles ORDER BY sort, name;";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    public void SaveProfiles(IEnumerable<(string id, string name, int sort, string json)> rows)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var (id, name, sort, json) in rows)
        {
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO profiles(id, name, sort, data, updated_utc) VALUES($id, $n, $s, $d, $u)
                                ON CONFLICT(id) DO UPDATE SET name = excluded.name, sort = excluded.sort,
                                data = excluded.data, updated_utc = excluded.updated_utc;";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$n", name);
            cmd.Parameters.AddWithValue("$s", sort);
            cmd.Parameters.AddWithValue("$d", json);
            cmd.Parameters.AddWithValue("$u", DateTime.UtcNow.ToString("o"));
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public void DeleteProfile(string id)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM profiles WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Replace everything (used by "import backup" and "reset to defaults").</summary>
    public void ReplaceAll(string settingsJson, IEnumerable<(string id, string name, int sort, string json)> rows)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        Exec(c, "DELETE FROM profiles;", tx);
        Exec(c, "DELETE FROM settings;", tx);
        using (var cmd = c.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO settings(key, value) VALUES('app', $v);";
            cmd.Parameters.AddWithValue("$v", settingsJson);
            cmd.ExecuteNonQuery();
        }
        foreach (var (id, name, sort, json) in rows)
        {
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO profiles(id, name, sort, data, updated_utc) VALUES($id, $n, $s, $d, $u);";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$n", name);
            cmd.Parameters.AddWithValue("$s", sort);
            cmd.Parameters.AddWithValue("$d", json);
            cmd.Parameters.AddWithValue("$u", DateTime.UtcNow.ToString("o"));
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
}
