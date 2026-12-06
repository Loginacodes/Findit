using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Findit.Pages.Claims
{
    public class SubmitClaimModel : PageModel
    {
        private readonly IConfiguration _config;

        public SubmitClaimModel(IConfiguration config)
        {
            _config = config;
        }

        [BindProperty(SupportsGet = true)]
        public int FoundId { get; set; }

        [BindProperty]
        public string ClaimDetails { get; set; } = "";

        public string ItemName { get; set; } = "";
        public string CategoryName { get; set; } = "";
        public string LocationText { get; set; } = "";
        public string DateFound { get; set; } = "";
        public string ReportStatus { get; set; } = "";
        public string? ImageUrl { get; set; }

        public bool ItemExists { get; set; }
        public string? ErrorMessage { get; set; }

        public IActionResult OnGet()
        {
            var guard = Access.RequireRole(this, Access.RoleRegisteredUser);
            if (guard != null) return guard;

            if (FoundId <= 0) FoundId = 201; // default lw mfish id fel url

            LoadFoundItem();
            return Page();
        }

        public IActionResult OnPost()
        {
            var guard = Access.RequireRole(this, Access.RoleRegisteredUser);
            if (guard != null) return guard;

            LoadFoundItem();

            if (!ItemExists)
            {
                ErrorMessage = "Found item not found.";
                return Page();
            }

            if (string.IsNullOrWhiteSpace(ClaimDetails))
            {
                ErrorMessage = "Please enter identifying details for the item.";
                return Page();
            }

            int userId = Access.GetUserId(HttpContext)!.Value;
            string connStr = _config.GetConnectionString("DefaultConnection")!;

            using var conn = new SqlConnection(connStr);
            conn.Open();

            // bnt2aked en el user ma 3malsh claim abl keda 3la nafs el found_id
            using (var checkCmd = new SqlCommand(
                "SELECT COUNT(*) FROM claim WHERE found_id = @fid AND claimant_user_id = @uid", conn))
            {
                checkCmd.Parameters.AddWithValue("@fid", FoundId);
                checkCmd.Parameters.AddWithValue("@uid", userId);
                int existing = (int)checkCmd.ExecuteScalar()!;
                if (existing > 0)
                {
                    ErrorMessage = "You already submitted a claim for this item.";
                    return Page();
                }
            }

            // bengeeb awel staff member 3shan yetwaza3 3leh el claim
            int? staffId = null;
            using (var staffCmd = new SqlCommand(
                "SELECT TOP 1 u.user_id FROM users u JOIN role r ON u.role_id = r.role_id WHERE r.role_name = 'Staff Member' AND u.account_status = 'active'", conn))
            {
                var res = staffCmd.ExecuteScalar();
                if (res != null && res != DBNull.Value)
                    staffId = Convert.ToInt32(res);
            }

            // bn7seb el claim_id el gedid
            int nextId;
            using (var idCmd = new SqlCommand("SELECT ISNULL(MAX(claim_id), 300) + 1 FROM claim", conn))
            {
                nextId = Convert.ToInt32(idCmd.ExecuteScalar());
            }

            // bnsagel el claim fel database
            using (var insertCmd = new SqlCommand(@"
                INSERT INTO claim (claim_id, claim_date, claim_details, claim_status, found_id, claimant_user_id, assigned_staff_id)
                VALUES (@id, CAST(GETDATE() AS DATE), @details, 'pending', @fid, @uid, @sid)", conn))
            {
                insertCmd.Parameters.AddWithValue("@id", nextId);
                insertCmd.Parameters.AddWithValue("@details", ClaimDetails.Trim());
                insertCmd.Parameters.AddWithValue("@fid", FoundId);
                insertCmd.Parameters.AddWithValue("@uid", userId);
                insertCmd.Parameters.AddWithValue("@sid", (object?)staffId ?? DBNull.Value);
                insertCmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = $"Ownership claim #{nextId} submitted successfully.";
            return RedirectToPage("/Claims/MyReports", new { tab = "claims" });
        }

        private void LoadFoundItem()
        {
            string connStr = _config.GetConnectionString("DefaultConnection")!;
            using var conn = new SqlConnection(connStr);
            conn.Open();

            // bengeeb bayanat el found report w el category w el location
            using var cmd = new SqlCommand(@"
                SELECT f.item_name, c.name AS cat_name, l.building, l.floor, l.room,
                       f.date_found, f.report_status,
                       (SELECT TOP 1 image_url FROM found_item_image i WHERE i.found_id = f.found_id ORDER BY i.image_no) AS img
                FROM found_report f
                JOIN category c ON f.category_id = c.category_id
                JOIN location l ON f.location_id = l.location_id
                WHERE f.found_id = @fid", conn);

            cmd.Parameters.AddWithValue("@fid", FoundId);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                ItemExists = true;
                ItemName = reader["item_name"].ToString() ?? "";
                CategoryName = reader["cat_name"].ToString() ?? "";
                string building = reader["building"].ToString() ?? "";
                string floor = reader["floor"]?.ToString() ?? "";
                string room = reader["room"]?.ToString() ?? "";
                LocationText = $"{building} - {floor}, {room}".Trim(' ', '-', ',');
                DateFound = Convert.ToDateTime(reader["date_found"]).ToString("dd MMM yyyy");
                ReportStatus = reader["report_status"].ToString() ?? "";
                ImageUrl = reader["img"] == DBNull.Value ? null : reader["img"].ToString();
            }
        }
    }
}
