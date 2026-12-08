using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using Findit.Pages.Models;

namespace Findit.Pages.Staff;

public class VerifyClaimModel : PageModel
{
    private readonly string _connectionString;

    public VerifyClaimModel(DB db)
    {
        _connectionString = db.con.ConnectionString;
    }

    public string LoggedInStaff { get; set; } = "Staff Member";
    public int StaffUserId { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int ClaimId { get; set; }

    public string ClaimantName { get; set; } = string.Empty;
    public string ClaimantEmail { get; set; } = string.Empty;
    public string ClaimDateFormatted { get; set; } = string.Empty;
    public string ClaimStatus { get; set; } = "pending";
    public string ClaimDetails { get; set; } = string.Empty;

    public int FoundId { get; set; }
    public string FoundItemName { get; set; } = string.Empty;
    public string StorageLocation { get; set; } = "Not in storage";

    [BindProperty]
    public string SelectedResult { get; set; } = "approved";

    [BindProperty]
    public string Notes { get; set; } = string.Empty;

    public List<VerificationHistoryRow> VerificationHistory { get; set; } = new();

    public string? StatusMessage { get; set; }
    public string? ErrorMessage { get; set; }
    public bool ClaimFound { get; set; }

    public void OnGet()
    {
        LoadClaimDetails();
        SelectedResult = ClaimStatus switch
        {
            "approved" => "approved",
            "rejected" => "rejected",
            "escalated" => "escalated",
            "more_info_needed" => "more_info_needed",
            _ => "approved"
        };
    }

    public IActionResult OnPostSaveVerification()
    {
        var validResults = new[] { "approved", "rejected", "escalated", "more_info_needed" };
        if (ClaimId <= 0 || !validResults.Contains(SelectedResult))
        {
            ErrorMessage = "Please choose a valid verification result.";
            LoadClaimDetails();
            return Page();
        }

        try
        {
            using var con = new SqlConnection(_connectionString);
            con.Open();

            if (!IsActiveStaff(con, StaffUserId))
            {
                ErrorMessage = "Only an active Staff Member can record verifications.";
                LoadClaimDetails();
                return Page();
            }

            using var tx = con.BeginTransaction();

            const string lookupSql = @"
                SELECT c.found_id
                FROM dbo.claim c
                WHERE c.claim_id = @claim_id;";

            int foundId;
            using (var lookupCmd = new SqlCommand(lookupSql, con, tx))
            {
                lookupCmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = ClaimId;
                var obj = lookupCmd.ExecuteScalar();
                if (obj == null || obj == DBNull.Value)
                {
                    tx.Rollback();
                    ErrorMessage = $"Claim #{ClaimId} was not found.";
                    LoadClaimDetails();
                    return Page();
                }

                foundId = Convert.ToInt32(obj);
            }

            var nextClaimStatus = SelectedResult == "more_info_needed"
                ? "under_review"
                : SelectedResult;

            const string updateClaimSql = @"
                UPDATE dbo.claim
                SET claim_status = @claim_status,
                    assigned_staff_id = COALESCE(assigned_staff_id, @staff_user_id)
                WHERE claim_id = @claim_id;";

            using (var updateClaimCmd = new SqlCommand(updateClaimSql, con, tx))
            {
                updateClaimCmd.Parameters.Add("@claim_status", System.Data.SqlDbType.VarChar, 30).Value = nextClaimStatus;
                updateClaimCmd.Parameters.Add("@staff_user_id", System.Data.SqlDbType.Int).Value = StaffUserId;
                updateClaimCmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = ClaimId;
                updateClaimCmd.ExecuteNonQuery();
            }

            var cleanNotes = string.IsNullOrWhiteSpace(Notes)
                ? $"Verification recorded as '{SelectedResult}'."
                : Notes.Trim();

            const string insertVerificationSql = @"
                INSERT INTO dbo.verification_record (verification_id, result, notes, claim_id, staff_user_id)
                VALUES (
                    (SELECT ISNULL(MAX(verification_id), 0) + 1 FROM dbo.verification_record WITH (UPDLOCK, HOLDLOCK)),
                    @result,
                    @notes,
                    @claim_id,
                    @staff_user_id
                );";

            using (var verifyCmd = new SqlCommand(insertVerificationSql, con, tx))
            {
                verifyCmd.Parameters.Add("@result", System.Data.SqlDbType.VarChar, 30).Value = SelectedResult;
                verifyCmd.Parameters.Add("@notes", System.Data.SqlDbType.VarChar, 500).Value = cleanNotes;
                verifyCmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = ClaimId;
                verifyCmd.Parameters.Add("@staff_user_id", System.Data.SqlDbType.Int).Value = StaffUserId;
                verifyCmd.ExecuteNonQuery();
            }

            if (SelectedResult == "approved")
            {
                const string updateFoundSql = @"
                    UPDATE dbo.found_report
                    SET report_status = 'claimed'
                    WHERE found_id = @found_id;";

                using var foundCmd = new SqlCommand(updateFoundSql, con, tx);
                foundCmd.Parameters.Add("@found_id", System.Data.SqlDbType.Int).Value = foundId;
                foundCmd.ExecuteNonQuery();
            }

            tx.Commit();
            Notes = string.Empty;
            StatusMessage = $"Verification saved ({SelectedResult}). Claim #{ClaimId} is now '{nextClaimStatus}'.";
        }
        catch (SqlException ex)
        {
            ErrorMessage = $"Database error: {ex.Message}";
        }

        LoadClaimDetails();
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

    private void LoadClaimDetails()
    {
        ClaimFound = false;
        VerificationHistory.Clear();

        using var con = new SqlConnection(_connectionString);
        con.Open();

        IsActiveStaff(con, StaffUserId);

        if (ClaimId <= 0)
        {
            ErrorMessage = "No claim ID was specified.";
            return;
        }

        const string claimSql = @"
            SELECT TOP 1
                c.claim_id,
                c.claim_date,
                c.claim_details,
                c.claim_status,
                u.name AS claimant_name,
                u.email AS claimant_email,
                fr.found_id,
                fr.item_name AS found_item,
                sr.building,
                sr.floor,
                sr.room
            FROM dbo.claim c
            INNER JOIN dbo.users u ON c.claimant_user_id = u.user_id
            INNER JOIN dbo.found_report fr ON c.found_id = fr.found_id
            OUTER APPLY (
                SELECT TOP 1
                    l.building,
                    l.floor,
                    l.room
                FROM dbo.storage_record s
                INNER JOIN dbo.location l ON s.location_id = l.location_id
                WHERE s.found_id = fr.found_id
                ORDER BY s.stored_on DESC, s.storage_id DESC
            ) sr
            WHERE c.claim_id = @claim_id;";

        using (var cmd = new SqlCommand(claimSql, con))
        {
            cmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = ClaimId;
            using var reader = cmd.ExecuteReader();

            if (!reader.Read())
            {
                ErrorMessage = $"Claim #{ClaimId} could not be found.";
                return;
            }

            ClaimFound = true;
            ClaimantName = reader["claimant_name"]?.ToString() ?? "";
            ClaimantEmail = reader["claimant_email"]?.ToString() ?? "";
            ClaimDateFormatted = reader["claim_date"] is DateTime dt
                ? dt.ToString("dd MMM yyyy")
                : reader["claim_date"]?.ToString() ?? "";
            ClaimStatus = reader["claim_status"]?.ToString() ?? "pending";
            ClaimDetails = reader["claim_details"]?.ToString() ?? "";
            FoundId = Convert.ToInt32(reader["found_id"]);
            FoundItemName = reader["found_item"]?.ToString() ?? "";

            var building = reader["building"]?.ToString();
            var floor = reader["floor"]?.ToString();
            var room = reader["room"]?.ToString();

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(building)) parts.Add(building);
            if (!string.IsNullOrWhiteSpace(floor)) parts.Add($"Floor {floor}");
            if (!string.IsNullOrWhiteSpace(room)) parts.Add($"Room {room}");

            StorageLocation = parts.Count > 0 ? string.Join(" - ", parts) : "Not in storage";
        }

        const string historySql = @"
            SELECT
                vr.verification_id,
                u.name AS staff_name,
                vr.result,
                vr.notes
            FROM dbo.verification_record vr
            INNER JOIN dbo.users u ON vr.staff_user_id = u.user_id
            WHERE vr.claim_id = @claim_id
            ORDER BY vr.verification_id DESC;";

        using (var histCmd = new SqlCommand(historySql, con))
        {
            histCmd.Parameters.Add("@claim_id", System.Data.SqlDbType.Int).Value = ClaimId;
            using var histReader = histCmd.ExecuteReader();

            while (histReader.Read())
            {
                VerificationHistory.Add(new VerificationHistoryRow
                {
                    VerificationId = Convert.ToInt32(histReader["verification_id"]),
                    StaffName = histReader["staff_name"]?.ToString() ?? "",
                    Result = histReader["result"]?.ToString() ?? "",
                    Notes = histReader["notes"]?.ToString() ?? ""
                });
            }
        }
    }

    public class VerificationHistoryRow
    {
        public int VerificationId { get; set; }
        public string StaffName { get; set; } = string.Empty;
        public string Result { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }
}