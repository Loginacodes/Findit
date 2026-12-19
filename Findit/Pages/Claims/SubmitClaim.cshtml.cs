using System.Data;
using Findit.Data;
using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Pages.Claims
{
    // Screen 9 - Submit Ownership Claim
    public class SubmitClaimModel : PageModel
    {
        private readonly ClaimsData data;

        public SubmitClaimModel(DB db)
        {
            data = new ClaimsData(db);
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
        public int FinderUserId { get; set; }
        public string? ImageUrl { get; set; }

        public bool ItemExists { get; set; }
        public bool CanSubmitClaim { get; set; }
        public string? ErrorMessage { get; set; }

        public IActionResult OnGet()
        {
            IActionResult? guard = Access.RequireRole(this, Access.RoleRegisteredUser);
            if (guard != null) return guard;

            if (FoundId <= 0)
            {
                ErrorMessage = "No found item was selected.";
                return Page();
            }

            int userId = Access.GetUserId(HttpContext)!.Value;
            LoadFoundItem();
            ValidateClaimEligibility(userId);
            return Page();
        }

        public IActionResult OnPost()
        {
            IActionResult? guard = Access.RequireRole(this, Access.RoleRegisteredUser);
            if (guard != null) return guard;

            if (FoundId <= 0)
            {
                ErrorMessage = "No found item was selected.";
                return Page();
            }

            int userId = Access.GetUserId(HttpContext)!.Value;
            LoadFoundItem();

            if (!ItemExists)
            {
                ErrorMessage = "Found item not found.";
                return Page();
            }

            // Check found report status, finder != claimant, and duplicate claim
            if (!ValidateClaimEligibility(userId))
            {
                return Page();
            }

            if (string.IsNullOrWhiteSpace(ClaimDetails))
            {
                ErrorMessage = "Please enter identifying details for the item.";
                return Page();
            }

            if (ClaimDetails.Trim().Length > 500)
            {
                ErrorMessage = "Claim details cannot exceed 500 characters.";
                return Page();
            }

            // Assign to the active staff member with the fewest open claims
            int? staffId = null;
            string staffSql = @"
                SELECT TOP 1 u.user_id
                FROM users u
                JOIN role r ON u.role_id = r.role_id
                LEFT JOIN claim c ON c.assigned_staff_id = u.user_id
                                 AND c.claim_status IN ('pending', 'under_review')
                WHERE r.role_name = 'Staff Member'
                  AND u.account_status = 'active'
                GROUP BY u.user_id
                ORDER BY COUNT(c.claim_id) ASC, u.user_id ASC";

            object? staffResult = data.Scalar(staffSql);
            if (staffResult != null && staffResult != DBNull.Value)
            {
                staffId = Convert.ToInt32(staffResult);
            }

            // Generate next claim_id
            int nextId = data.Count("SELECT ISNULL(MAX(claim_id), 300) + 1 FROM claim");

            // Insert the new claim
            string insertSql = @"
                INSERT INTO claim (claim_id, claim_date, claim_details, claim_status, found_id, claimant_user_id, assigned_staff_id)
                VALUES (@id, CAST(GETDATE() AS DATE), @details, 'pending', @fid, @uid, @sid)";

            data.Execute(insertSql,
                ClaimsData.P("@id", nextId),
                ClaimsData.P("@details", ClaimDetails.Trim()),
                ClaimsData.P("@fid", FoundId),
                ClaimsData.P("@uid", userId),
                ClaimsData.P("@sid", staffId));

            if (data.LastError != "")
            {
                ErrorMessage = "Could not submit claim: " + data.LastError;
                return Page();
            }

            TempData["SuccessMessage"] = $"Ownership claim #{nextId} submitted successfully.";
            return RedirectToPage("/Claims/MyReports", new { tab = "claims" });
        }

        private bool ValidateClaimEligibility(int userId)
        {
            CanSubmitClaim = false;

            if (!ItemExists)
            {
                return false;
            }

            // 1) Only approved or in_storage found reports can be claimed
            if (ReportStatus != "approved" && ReportStatus != "in_storage")
            {
                ErrorMessage = $"This item cannot be claimed because its status is '{ReportStatus}'.";
                return false;
            }

            // 2) The user who reported finding the item cannot claim it
            if (FinderUserId == userId)
            {
                ErrorMessage = "You cannot submit an ownership claim for an item you reported as found.";
                return false;
            }

            // 3) A user cannot submit more than one claim on the same found item
            int existing = data.Count(
                "SELECT COUNT(*) FROM claim WHERE found_id = @fid AND claimant_user_id = @uid",
                ClaimsData.P("@fid", FoundId),
                ClaimsData.P("@uid", userId));

            if (existing > 0)
            {
                ErrorMessage = "You already submitted a claim for this item.";
                return false;
            }

            CanSubmitClaim = true;
            return true;
        }

        private void LoadFoundItem()
        {
            string sql = @"
                SELECT f.item_name, f.user_id AS finder_user_id, c.name AS cat_name,
                       l.building, l.floor, l.room, f.date_found, f.report_status,
                       (SELECT TOP 1 image_url FROM found_item_image i WHERE i.found_id = f.found_id ORDER BY i.image_no) AS img
                FROM found_report f
                JOIN category c ON f.category_id = c.category_id
                JOIN location l ON f.location_id = l.location_id
                WHERE f.found_id = @fid";

            DataTable dt = data.Read(sql, ClaimsData.P("@fid", FoundId));

            if (dt.Rows.Count > 0)
            {
                DataRow row = dt.Rows[0];
                ItemExists = true;
                ItemName = row["item_name"].ToString() ?? "";
                FinderUserId = Convert.ToInt32(row["finder_user_id"]);
                CategoryName = row["cat_name"].ToString() ?? "";
                string building = row["building"].ToString() ?? "";
                string floor = row["floor"] == DBNull.Value ? "" : row["floor"].ToString() ?? "";
                string room = row["room"] == DBNull.Value ? "" : row["room"].ToString() ?? "";
                LocationText = $"{building} - {floor}, {room}".Trim(' ', '-', ',');
                DateFound = Convert.ToDateTime(row["date_found"]).ToString("dd MMM yyyy");
                ReportStatus = row["report_status"].ToString() ?? "";
                ImageUrl = row["img"] == DBNull.Value ? null : row["img"].ToString();
            }
        }
    }
}
