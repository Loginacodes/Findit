using System.Data;
using Microsoft.Data.SqlClient;
using Findit.Data;   // DB.cs from Student A (Data/DB.cs) - change if A used another namespace

namespace Findit.Pages.Admin
{
    // Helper used only by the Admin pages (Student E).
    // It reuses the connection of Student A's DB class (db.con), like Lab 9 Part 2,
    // and always sends values as Parameters (Lab 9 Part 1, 23:00) - no SQL Injection.
    public class AdminData
    {
        private readonly DB db;
        public string LastError { get; set; } = "";

        public AdminData(DB db)
        {
            this.db = db;
        }

        // Every lost + found report in one list (same columns for both).
        // Pages wrap it like: SELECT ... FROM ( AllReports ) AS r WHERE ...
        public const string AllReports = @"
            SELECT 'Lost' AS type, l.lost_id AS report_id, l.item_name, c.name AS category,
                   loc.building + ISNULL(' / ' + loc.floor, '') + ISNULL(' / ' + loc.room, '') AS location,
                   l.date_lost AS report_date, l.report_status, u.name AS reported_by,
                   CAST(NULL AS VARCHAR(500)) AS image_url
            FROM lost_report l
            JOIN category c   ON c.category_id = l.category_id
            JOIN location loc ON loc.location_id = l.location_id
            JOIN users u      ON u.user_id = l.user_id
            UNION ALL
            SELECT 'Found', f.found_id, f.item_name, c.name,
                   loc.building + ISNULL(' / ' + loc.floor, '') + ISNULL(' / ' + loc.room, ''),
                   f.date_found, f.report_status, u.name,
                   (SELECT TOP 1 i.image_url FROM found_item_image i
                    WHERE i.found_id = f.found_id ORDER BY i.image_no)
            FROM found_report f
            JOIN category c   ON c.category_id = f.category_id
            JOIN location loc ON loc.location_id = f.location_id
            JOIN users u      ON u.user_id = f.user_id";

        // Like ReadTable in Lab 9 Part 2, but for any query with parameters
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

        // ExecuteScalar from Lab 9 Part 1 (17:10)
        public int Count(string query, params SqlParameter[] parameters)
        {
            int count = 0;
            try
            {
                db.con.Open();
                SqlCommand cmd = new SqlCommand(query, db.con);
                cmd.Parameters.AddRange(parameters);
                count = Convert.ToInt32(cmd.ExecuteScalar());
            }
            catch (SqlException ex)
            {
                LastError = ex.Message;
            }
            finally
            {
                db.con.Close();
            }
            return count;
        }

        // Screen 27: insert a Report Review and update the report status, together.
        // review_id is not IDENTITY in schema.sql, so it takes MAX + 1.
        public bool SaveReview(string type, int id, string decision, string notes, int adminId)
        {
            string insert = @"INSERT INTO report_review (review_id, decision, review_date, notes, admin_user_id, lost_id, found_id)
                              SELECT ISNULL(MAX(review_id), 0) + 1, @decision, GETDATE(), @notes, @admin, @lost, @found
                              FROM report_review";

            // approved / rejected change the report status. flagged keeps it as it is.
            // Only touch reports that are still in the review stage (not matched, in_storage, ...).
            string update = type == "Lost"
                ? "UPDATE lost_report SET report_status = @decision WHERE lost_id = @id AND report_status IN ('pending_review', 'approved', 'rejected')"
                : "UPDATE found_report SET report_status = @decision WHERE found_id = @id AND report_status IN ('pending_review', 'approved', 'rejected')";

            SqlTransaction? tr = null;
            try
            {
                db.con.Open();
                tr = db.con.BeginTransaction();

                SqlCommand cmd = new SqlCommand(insert, db.con, tr);
                cmd.Parameters.AddWithValue("@decision", decision);
                cmd.Parameters.AddWithValue("@notes", string.IsNullOrWhiteSpace(notes) ? DBNull.Value : (object)notes);
                cmd.Parameters.AddWithValue("@admin", adminId);
                cmd.Parameters.AddWithValue("@lost", type == "Lost" ? (object)id : DBNull.Value);
                cmd.Parameters.AddWithValue("@found", type == "Found" ? (object)id : DBNull.Value);
                cmd.ExecuteNonQuery();

                if (decision != "flagged")
                {
                    SqlCommand up = new SqlCommand(update, db.con, tr);
                    up.Parameters.AddWithValue("@decision", decision);
                    up.Parameters.AddWithValue("@id", id);
                    up.ExecuteNonQuery();
                }

                tr.Commit();
                return true;
            }
            catch (SqlException ex)
            {
                LastError = ex.Message;
                tr?.Rollback();
                return false;
            }
            finally
            {
                db.con.Close();
            }
        }

        // Small helpers for the .cshtml files
        public static SqlParameter P(string name, object? value)
        {
            return new SqlParameter(name, value ?? DBNull.Value);
        }

        public static string ShowDate(object value)
        {
            if (value is DateTime d) return d.ToString("yyyy-MM-dd");
            return value?.ToString() ?? "";
        }

        // "Lost" / "Found" only - anything else becomes ""
        public static string CleanType(string? type)
        {
            if (string.Equals(type, "lost", StringComparison.OrdinalIgnoreCase)) return "Lost";
            if (string.Equals(type, "found", StringComparison.OrdinalIgnoreCase)) return "Found";
            return "";
        }
    }
}
