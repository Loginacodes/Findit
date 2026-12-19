using System.Data;
using Microsoft.Data.SqlClient;
using Findit.Data;

namespace Findit.Pages.Claims
{
    // Helper class for the Claims & Matches pages.
    // Reuses the shared DB connection (db.con) with parameterized queries.
    public class ClaimsData
    {
        private readonly DB db;
        public string LastError { get; set; } = "";

        public ClaimsData(DB db)
        {
            this.db = db;
        }

        // Read rows into a DataTable
        public DataTable Read(string query, params SqlParameter[] parameters)
        {
            DataTable dt = new DataTable();
            try
            {
                db.con.Open();
                SqlCommand cmd = new SqlCommand(query, db.con);
                cmd.Parameters.AddRange(parameters);
                dt.Load(cmd.ExecuteReader());
            }
            catch (SqlException ex)
            {
                LastError = ex.Message;
            }
            finally
            {
                db.con.Close();
            }
            return dt;
        }

        // ExecuteScalar returning an integer (COUNT, MAX + 1, etc.)
        public int Count(string query, params SqlParameter[] parameters)
        {
            int result = 0;
            try
            {
                db.con.Open();
                SqlCommand cmd = new SqlCommand(query, db.con);
                cmd.Parameters.AddRange(parameters);
                object? val = cmd.ExecuteScalar();
                if (val != null && val != DBNull.Value)
                {
                    result = Convert.ToInt32(val);
                }
            }
            catch (SqlException ex)
            {
                LastError = ex.Message;
            }
            finally
            {
                db.con.Close();
            }
            return result;
        }

        // ExecuteScalar returning a nullable object (e.g., looking up a single value)
        public object? Scalar(string query, params SqlParameter[] parameters)
        {
            object? val = null;
            try
            {
                db.con.Open();
                SqlCommand cmd = new SqlCommand(query, db.con);
                cmd.Parameters.AddRange(parameters);
                val = cmd.ExecuteScalar();
            }
            catch (SqlException ex)
            {
                LastError = ex.Message;
            }
            finally
            {
                db.con.Close();
            }
            return val;
        }

        // ExecuteNonQuery for INSERT / UPDATE / DELETE
        public int Execute(string query, params SqlParameter[] parameters)
        {
            int rows = 0;
            LastError = "";
            try
            {
                db.con.Open();
                SqlCommand cmd = new SqlCommand(query, db.con);
                cmd.Parameters.AddRange(parameters);
                rows = cmd.ExecuteNonQuery();
            }
            catch (SqlException ex)
            {
                LastError = ex.Message;
            }
            finally
            {
                db.con.Close();
            }
            return rows;
        }

        // Build a SqlParameter safely (converts null to DBNull.Value)
        public static SqlParameter P(string name, object? value)
        {
            return new SqlParameter(name, value ?? DBNull.Value);
        }
    }
}
