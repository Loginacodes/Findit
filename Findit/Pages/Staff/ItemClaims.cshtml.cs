using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using Findit.Pages.Models;

namespace Findit.Pages.Staff;

public class ItemClaimsModel : PageModel
{
    private readonly string _connectionString;

    public ItemClaimsModel(DB db)
    {
        _connectionString = db.con.ConnectionString;
    }

    public string LoggedInStaff { get; set; } = "Staff Member";
    public int StaffUserId { get; set; } = 1;

    public List<ClaimItem> Claims { get; set; } = new();

    public string? StatusMessage { get; set; }
    public string? ErrorMessage { get; set; }

    public void OnGet()
    {
        LoadClaimsData();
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

    private void LoadClaimsData()
    {
        Claims.Clear();

        using var con = new SqlConnection(_connectionString);
        con.Open();

        IsActiveStaff(con, StaffUserId);

        const string sql = @"
            SELECT
                c.claim_id,
                fr.item_name AS found_item,
                u.name AS claimant_name,
                c.claim_date,
                c.claim_status,
                c.claim_details
            FROM dbo.claim c
            INNER JOIN dbo.found_report fr ON c.found_id = fr.found_id
            INNER JOIN dbo.users u ON c.claimant_user_id = u.user_id
            ORDER BY c.claim_date DESC, c.claim_id DESC;";

        using var cmd = new SqlCommand(sql, con);
        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            var claimDate = reader["claim_date"] is DateTime dt
                ? dt
                : DateTime.Today;

            Claims.Add(new ClaimItem
            {
                ClaimId = Convert.ToInt32(reader["claim_id"]),
                FoundItem = reader["found_item"]?.ToString() ?? "",
                Claimant = reader["claimant_name"]?.ToString() ?? "",
                ClaimDate = claimDate.ToString("dd MMM yyyy"),
                DateGroup = claimDate.ToString("yyyy-MM"),
                Status = reader["claim_status"]?.ToString() ?? "pending",
                Notes = reader["claim_details"]?.ToString() ?? ""
            });
        }
    }

    public class ClaimItem
    {
        public int ClaimId { get; set; }
        public string FoundItem { get; set; } = string.Empty;
        public string Claimant { get; set; } = string.Empty;
        public string ClaimDate { get; set; } = string.Empty;
        public string DateGroup { get; set; } = string.Empty;
        public string Status { get; set; } = "pending";
        public string Notes { get; set; } = string.Empty;
    }
}