using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using Findit.Pages.Models;

namespace Findit.Pages.Staff;

public class ItemMatchesModel : PageModel
{
    private readonly string _connectionString;

    public ItemMatchesModel(DB db)
    {
        _connectionString = db.con.ConnectionString;
    }

    public string LoggedInStaff { get; set; } = "Staff Member";
    public int StaffUserId { get; set; } = 1;

    public List<ReportOption> LostReports { get; set; } = new();
    public List<ReportOption> FoundReports { get; set; } = new();
    public List<MatchRecord> Matches { get; set; } = new();

    [BindProperty]
    public int SelectedLostId { get; set; }

    [BindProperty]
    public int SelectedFoundId { get; set; }

    [BindProperty]
    public DateTime MatchDate { get; set; } = DateTime.Today;

    public string? StatusMessage { get; set; }
    public string? ErrorMessage { get; set; }

    public void OnGet()
    {
        LoadPageData();
        if (SelectedLostId == 0 && LostReports.Count > 0) SelectedLostId = LostReports[0].Id;
        if (SelectedFoundId == 0 && FoundReports.Count > 0) SelectedFoundId = FoundReports[0].Id;
    }

    public IActionResult OnPostCreate()
    {
        try
        {
            using var con = new SqlConnection(_connectionString);
            con.Open();

            if (!IsActiveStaff(con, StaffUserId))
            {
                ErrorMessage = "Only an active Staff Member can create matches.";
                LoadPageData();
                return Page();
            }

            if (SelectedLostId <= 0 || SelectedFoundId <= 0)
            {
                ErrorMessage = "Please select both a lost report and a found report.";
                LoadPageData();
                return Page();
            }

            const string existsSql = @"
                SELECT COUNT(1)
                FROM dbo.matches
                WHERE lost_id = @lost_id AND found_id = @found_id;";

            using (var existsCmd = new SqlCommand(existsSql, con))
            {
                existsCmd.Parameters.Add("@lost_id", System.Data.SqlDbType.Int).Value = SelectedLostId;
                existsCmd.Parameters.Add("@found_id", System.Data.SqlDbType.Int).Value = SelectedFoundId;

                if (Convert.ToInt32(existsCmd.ExecuteScalar()) > 0)
                {
                    ErrorMessage = $"A match between lost report #{SelectedLostId} and found report #{SelectedFoundId} already exists.";
                    LoadPageData();
                    return Page();
                }
            }

            const string insertSql = @"
                INSERT INTO dbo.matches (lost_id, found_id, match_date, match_status)
                VALUES (@lost_id, @found_id, @match_date, 'suggested');";

            using (var insertCmd = new SqlCommand(insertSql, con))
            {
                insertCmd.Parameters.Add("@lost_id", System.Data.SqlDbType.Int).Value = SelectedLostId;
                insertCmd.Parameters.Add("@found_id", System.Data.SqlDbType.Int).Value = SelectedFoundId;
                insertCmd.Parameters.Add("@match_date", System.Data.SqlDbType.Date).Value = MatchDate.Date;
                insertCmd.ExecuteNonQuery();
            }

            StatusMessage = $"Suggested match created between lost report #{SelectedLostId} and found report #{SelectedFoundId}.";
        }
        catch (SqlException ex)
        {
            ErrorMessage = $"Database error: {ex.Message}";
        }

        LoadPageData();
        return Page();
    }

    public IActionResult OnPostUpdateStatus(int lostId, int foundId, string newStatus)
    {
        if (newStatus != "confirmed" && newStatus != "rejected" && newStatus != "suggested")
        {
            ErrorMessage = "Invalid match status.";
            LoadPageData();
            return Page();
        }

        try
        {
            using var con = new SqlConnection(_connectionString);
            con.Open();

            if (!IsActiveStaff(con, StaffUserId))
            {
                ErrorMessage = "Only an active Staff Member can update match statuses.";
                LoadPageData();
                return Page();
            }

            using var tx = con.BeginTransaction();

            const string updateMatchSql = @"
                UPDATE dbo.matches
                SET match_status = @match_status
                WHERE lost_id = @lost_id AND found_id = @found_id;";

            int rowsAffected;
            using (var cmd = new SqlCommand(updateMatchSql, con, tx))
            {
                cmd.Parameters.Add("@match_status", System.Data.SqlDbType.VarChar, 20).Value = newStatus;
                cmd.Parameters.Add("@lost_id", System.Data.SqlDbType.Int).Value = lostId;
                cmd.Parameters.Add("@found_id", System.Data.SqlDbType.Int).Value = foundId;
                rowsAffected = cmd.ExecuteNonQuery();
            }

            if (rowsAffected == 0)
            {
                tx.Rollback();
                ErrorMessage = $"Match #{lostId} / #{foundId} was not found.";
                LoadPageData();
                return Page();
            }

            if (newStatus == "confirmed")
            {
                const string updateLostSql = @"
                    UPDATE dbo.lost_report
                    SET report_status = 'matched'
                    WHERE lost_id = @lost_id AND report_status = 'approved';";

                using var lostCmd = new SqlCommand(updateLostSql, con, tx);
                lostCmd.Parameters.Add("@lost_id", System.Data.SqlDbType.Int).Value = lostId;
                lostCmd.ExecuteNonQuery();
            }

            tx.Commit();
            StatusMessage = $"Match #{lostId} / #{foundId} updated to {newStatus}.";
        }
        catch (SqlException ex)
        {
            ErrorMessage = $"Database error: {ex.Message}";
        }

        LoadPageData();
        return Page();
    }

    private bool IsActiveStaff(SqlConnection con, int userId)
    {
        const string sql = @"
            SELECT u.name
            FROM dbo.users u
            INNER JOIN dbo.role r ON u.role_id = r.role_id
            WHERE u.user_id = @user_id
              AND u.account_status = 'active'
              AND r.role_name = 'Staff Member';";

        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@user_id", System.Data.SqlDbType.Int).Value = userId;
        var name = cmd.ExecuteScalar()?.ToString();

        if (!string.IsNullOrWhiteSpace(name))
        {
            LoggedInStaff = name;
            return true;
        }

        return false;
    }

    private void LoadPageData()
    {
        LostReports.Clear();
        FoundReports.Clear();
        Matches.Clear();

        using var con = new SqlConnection(_connectionString);
        con.Open();

        IsActiveStaff(con, StaffUserId);

        const string lostSql = @"
            SELECT lost_id, item_name, color
            FROM dbo.lost_report
            WHERE report_status IN ('approved', 'matched')
            ORDER BY lost_id;";

        using (var cmd = new SqlCommand(lostSql, con))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                var id = Convert.ToInt32(reader["lost_id"]);
                var name = reader["item_name"]?.ToString() ?? "";
                var color = reader["color"]?.ToString();
                var label = string.IsNullOrWhiteSpace(color) ? name : $"{name} ({color})";
                LostReports.Add(new ReportOption(id, label));
            }
        }

        const string foundSql = @"
            SELECT found_id, item_name, color, report_status
            FROM dbo.found_report
            WHERE report_status IN ('approved', 'in_storage')
            ORDER BY found_id;";

        using (var cmd = new SqlCommand(foundSql, con))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                var id = Convert.ToInt32(reader["found_id"]);
                var name = reader["item_name"]?.ToString() ?? "";
                var color = reader["color"]?.ToString();
                var label = string.IsNullOrWhiteSpace(color) ? name : $"{name} ({color})";
                FoundReports.Add(new ReportOption(id, label));
            }
        }

        const string matchesSql = @"
            SELECT
                m.lost_id,
                lr.item_name AS lost_item,
                m.found_id,
                fr.item_name AS found_item,
                m.match_date,
                m.match_status
            FROM dbo.matches m
            INNER JOIN dbo.lost_report lr ON m.lost_id = lr.lost_id
            INNER JOIN dbo.found_report fr ON m.found_id = fr.found_id
            ORDER BY m.match_date DESC, m.lost_id, m.found_id;";

        using (var cmd = new SqlCommand(matchesSql, con))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                Matches.Add(new MatchRecord
                {
                    LostId = Convert.ToInt32(reader["lost_id"]),
                    LostItem = reader["lost_item"]?.ToString() ?? "",
                    FoundId = Convert.ToInt32(reader["found_id"]),
                    FoundItem = reader["found_item"]?.ToString() ?? "",
                    MatchDate = reader["match_date"] is DateTime dt
                        ? dt.ToString("dd MMM yyyy")
                        : reader["match_date"]?.ToString() ?? "",
                    Status = reader["match_status"]?.ToString() ?? "suggested"
                });
            }
        }
    }

    public record ReportOption(int Id, string Item);

    public class MatchRecord
    {
        public int LostId { get; set; }
        public string LostItem { get; set; } = string.Empty;
        public int FoundId { get; set; }
        public string FoundItem { get; set; } = string.Empty;
        public string MatchDate { get; set; } = string.Empty;
        public string Status { get; set; } = "suggested";
    }
}