using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using Findit.Pages.Models;

namespace Findit.Pages.Staff;

public class StaffHomeModel : PageModel
{
    private readonly string _connectionString;

    public StaffHomeModel(DB db)
    {
        _connectionString = db.con.ConnectionString;
    }

    public string LoggedInStaff { get; set; } = "Staff Member";
    public int StaffUserId { get; set; } = 1;

    public int ItemsToStoreCount { get; set; }
    public int AssignedClaimsCount { get; set; }
    public int ReturnsScheduledCount { get; set; }
    public int UnclaimedItemsCount { get; set; }

    public List<AssignedClaimRow> AssignedClaims { get; set; } = new();
    public List<PendingStorageRow> ItemsWaitingForStorage { get; set; } = new();

    public string? ErrorMessage { get; set; }

    public void OnGet()
    {
        try
        {
            using var con = new SqlConnection(_connectionString);
            con.Open();

            LoadStaffName(con, StaffUserId);
            LoadKpis(con, StaffUserId);
            LoadAssignedClaims(con, StaffUserId);
            LoadItemsWaitingForStorage(con);
        }
        catch (SqlException ex)
        {
            ErrorMessage = $"Database error loading dashboard: {ex.Message}";
        }
    }

    private void LoadStaffName(SqlConnection con, int staffUserId)
    {
        const string sql = @"
            SELECT u.name
            FROM dbo.users u
            INNER JOIN dbo.role r ON u.role_id = r.role_id
            WHERE u.user_id = @staff_user_id
              AND u.account_status = 'active'
              AND r.role_name = 'Staff Member';";

        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@staff_user_id", System.Data.SqlDbType.Int).Value = staffUserId;
        var name = cmd.ExecuteScalar()?.ToString();
        if (!string.IsNullOrWhiteSpace(name))
        {
            LoggedInStaff = name;
        }
    }

    private void LoadKpis(SqlConnection con, int staffUserId)
    {
        const string kpiSql = @"
            SELECT
                (SELECT COUNT(*)
                 FROM dbo.found_report fr
                 WHERE fr.report_status = 'approved'
                   AND NOT EXISTS (SELECT 1 FROM dbo.storage_record sr WHERE sr.found_id = fr.found_id)) AS items_to_store,

                (SELECT COUNT(*)
                 FROM dbo.claim c
                 WHERE c.assigned_staff_id = @staff_user_id
                   AND c.claim_status IN ('pending', 'under_review', 'escalated')) AS assigned_claims,

                (SELECT COUNT(*)
                 FROM dbo.item_return ir
                 WHERE ir.staff_user_id = @staff_user_id
                   AND ir.return_date IS NULL) AS returns_scheduled,

                (SELECT COUNT(*)
                 FROM dbo.found_report fr
                 WHERE fr.report_status = 'in_storage'
                   AND NOT EXISTS (
                       SELECT 1
                       FROM dbo.claim cl
                       WHERE cl.found_id = fr.found_id
                         AND cl.claim_status IN ('pending', 'under_review', 'escalated', 'approved')
                   )) AS unclaimed_items;";

        using var cmd = new SqlCommand(kpiSql, con);
        cmd.Parameters.Add("@staff_user_id", System.Data.SqlDbType.Int).Value = staffUserId;

        using var reader = cmd.ExecuteReader();
        if (reader.Read())
        {
            ItemsToStoreCount = Convert.ToInt32(reader["items_to_store"]);
            AssignedClaimsCount = Convert.ToInt32(reader["assigned_claims"]);
            ReturnsScheduledCount = Convert.ToInt32(reader["returns_scheduled"]);
            UnclaimedItemsCount = Convert.ToInt32(reader["unclaimed_items"]);
        }
    }

    private void LoadAssignedClaims(SqlConnection con, int staffUserId)
    {
        const string sql = @"
            SELECT TOP 10
                c.claim_id,
                fr.item_name,
                u.name AS claimant_name,
                c.claim_date,
                c.claim_status
            FROM dbo.claim c
            INNER JOIN dbo.found_report fr ON c.found_id = fr.found_id
            INNER JOIN dbo.users u ON c.claimant_user_id = u.user_id
            WHERE c.assigned_staff_id = @staff_user_id
            ORDER BY c.claim_date DESC, c.claim_id DESC;";

        using var cmd = new SqlCommand(sql, con);
        cmd.Parameters.Add("@staff_user_id", System.Data.SqlDbType.Int).Value = staffUserId;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var claimId = Convert.ToInt32(reader["claim_id"]);
            AssignedClaims.Add(new AssignedClaimRow(
                ClaimId: claimId,
                ClaimCode: $"CL-{claimId:D4}",
                ItemName: reader["item_name"]?.ToString() ?? "",
                ClaimantName: reader["claimant_name"]?.ToString() ?? "",
                ClaimDate: reader["claim_date"] is DateTime d ? d : DateTime.MinValue,
                Status: reader["claim_status"]?.ToString() ?? "pending"
            ));
        }
    }

    private void LoadItemsWaitingForStorage(SqlConnection con)
    {
        const string sql = @"
            SELECT
                fr.found_id,
                fr.item_name,
                fr.date_found,
                fr.report_status,
                l.building,
                l.room,
                (SELECT TOP 1 img.image_url
                 FROM dbo.found_item_image img
                 WHERE img.found_id = fr.found_id
                 ORDER BY img.image_no ASC) AS image_url
            FROM dbo.found_report fr
            INNER JOIN dbo.location l ON fr.location_id = l.location_id
            WHERE fr.report_status = 'approved'
              AND NOT EXISTS (SELECT 1 FROM dbo.storage_record sr WHERE sr.found_id = fr.found_id)
            ORDER BY fr.date_found DESC, fr.found_id DESC;";

        using var cmd = new SqlCommand(sql, con);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var building = reader["building"]?.ToString() ?? "";
            var room = reader["room"]?.ToString() ?? "";
            var locText = string.IsNullOrWhiteSpace(room) ? building : $"{building} · {room}";

            ItemsWaitingForStorage.Add(new PendingStorageRow(
                FoundId: Convert.ToInt32(reader["found_id"]),
                ItemName: reader["item_name"]?.ToString() ?? "",
                LocationText: locText,
                DateFound: reader["date_found"] is DateTime df ? df : DateTime.MinValue,
                Status: reader["report_status"]?.ToString() ?? "approved",
                ImageUrl: reader["image_url"]?.ToString()
            ));
        }
    }

    public record AssignedClaimRow(
        int ClaimId,
        string ClaimCode,
        string ItemName,
        string ClaimantName,
        DateTime ClaimDate,
        string Status
    );

    public record PendingStorageRow(
        int FoundId,
        string ItemName,
        string LocationText,
        DateTime DateFound,
        string Status,
        string? ImageUrl
    );
}