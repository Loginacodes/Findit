using System.Data;
using Microsoft.Data.SqlClient;
using System.Security.Cryptography;
using System.Text;

namespace Findit.Data;

public class DB
{
    private readonly string _connStr;
    public SqlConnection con { get; }

    public DB(IConfiguration config)
    {
        _connStr = config.GetConnectionString("DefaultConnection")
                   ?? throw new InvalidOperationException("Connection string not found.");
        con = new SqlConnection(_connStr);
    }

    public Microsoft.Data.SqlClient.SqlConnection GetConnection() => new Microsoft.Data.SqlClient.SqlConnection(_connStr);

    public DataTable ExecuteQuery(string sql, params Microsoft.Data.SqlClient.SqlParameter[] parameters)
    {
        using var conn = GetConnection();
        using var cmd = new Microsoft.Data.SqlClient.SqlCommand(sql, conn);
        if (parameters != null) cmd.Parameters.AddRange(parameters);
        using var adapter = new Microsoft.Data.SqlClient.SqlDataAdapter(cmd);
        var dt = new DataTable();
        adapter.Fill(dt);
        return dt;
    }

    public int ExecuteNonQuery(string sql, params Microsoft.Data.SqlClient.SqlParameter[] parameters)
    {
        using var conn = GetConnection();
        using var cmd = new Microsoft.Data.SqlClient.SqlCommand(sql, conn);
        if (parameters != null) cmd.Parameters.AddRange(parameters);
        conn.Open();
        return cmd.ExecuteNonQuery();
    }

    public object? ExecuteScalar(string sql, params Microsoft.Data.SqlClient.SqlParameter[] parameters)
    {
        using var conn = GetConnection();
        using var cmd = new Microsoft.Data.SqlClient.SqlCommand(sql, conn);
        if (parameters != null) cmd.Parameters.AddRange(parameters);
        conn.Open();
        return cmd.ExecuteScalar();
    }

    public int GetNextId(string tableName, string pkColumn)
    {
        var result = ExecuteScalar($"SELECT ISNULL(MAX({pkColumn}), 0) + 1 FROM {tableName}");
        return Convert.ToInt32(result);
    }

    public static string HashPassword(string password)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}