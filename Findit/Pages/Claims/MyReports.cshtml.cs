using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Findit.Pages.Claims
{
    public class MyReportsModel : PageModel
    {
        private readonly IConfiguration _config;

        public MyReportsModel(IConfiguration config)
        {
            _config = config;
        }

        [BindProperty(SupportsGet = true)]
        public string Tab { get; set; } = "lost"; // lost | found | claims

        [BindProperty(SupportsGet = true)]
        public string? Search { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? StatusFilter { get; set; }

        public List<ReportRow> Rows { get; set; } = new();
        public List<string> StatusOptions { get; set; } = new();

        public IActionResult OnGet()
        {
            var guard = Access.RequireRole(this, Access.RoleRegisteredUser);
            if (guard != null) return guard;

            if (Tab != "found" && Tab != "claims") Tab = "lost";

            SetStatusOptions();
            LoadRows();
            return Page();
        }

        // cancel lel report aw el claim
        public IActionResult OnPostCancel(string tab, int id)
        {
            var guard = Access.RequireRole(this, Access.RoleRegisteredUser);
            if (guard != null) return guard;

            int userId = Access.GetUserId(HttpContext)!.Value;
            string connStr = _config.GetConnectionString("DefaultConnection")!;

            using var conn = new SqlConnection(connStr);
            conn.Open();

            string sql;
            if (tab == "found")
            {
                sql = "UPDATE found_report SET report_status = 'cancelled' WHERE found_id = @id AND user_id = @uid AND report_status NOT IN ('returned', 'archived', 'cancelled')";
            }
            else if (tab == "claims")
            {
                sql = "UPDATE claim SET claim_status = 'cancelled' WHERE claim_id = @id AND claimant_user_id = @uid AND claim_status NOT IN ('approved', 'rejected', 'cancelled')";
            }
            else
            {
                sql = "UPDATE lost_report SET report_status = 'cancelled' WHERE lost_id = @id AND user_id = @uid AND report_status NOT IN ('resolved', 'cancelled')";
            }

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@uid", userId);
            cmd.ExecuteNonQuery();

            TempData["SuccessMessage"] = "Record cancelled.";
            return RedirectToPage(new { tab });
        }

        // ta3deel baseet lel description aw claim_details
        public IActionResult OnPostEdit(string tab, int id, string newText)
        {
            var guard = Access.RequireRole(this, Access.RoleRegisteredUser);
            if (guard != null) return guard;

            if (string.IsNullOrWhiteSpace(newText))
                return RedirectToPage(new { tab });

            int userId = Access.GetUserId(HttpContext)!.Value;
            string connStr = _config.GetConnectionString("DefaultConnection")!;

            using var conn = new SqlConnection(connStr);
            conn.Open();

            string sql;
            if (tab == "found")
            {
                sql = "UPDATE found_report SET description = @txt WHERE found_id = @id AND user_id = @uid AND report_status NOT IN ('returned', 'archived', 'cancelled')";
            }
            else if (tab == "claims")
            {
                sql = "UPDATE claim SET claim_details = @txt WHERE claim_id = @id AND claimant_user_id = @uid AND claim_status NOT IN ('approved', 'rejected', 'cancelled')";
            }
            else
            {
                sql = "UPDATE lost_report SET description = @txt WHERE lost_id = @id AND user_id = @uid AND report_status NOT IN ('resolved', 'cancelled')";
            }

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@txt", newText.Trim());
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@uid", userId);
            cmd.ExecuteNonQuery();

            TempData["SuccessMessage"] = "Changes saved.";
            return RedirectToPage(new { tab });
        }

        private void SetStatusOptions()
        {
            if (Tab == "found")
            {
                StatusOptions = new() { "pending_review", "approved", "in_storage", "claimed", "returned", "rejected", "archived", "cancelled" };
            }
            else if (Tab == "claims")
            {
                StatusOptions = new() { "pending", "under_review", "escalated", "approved", "rejected", "cancelled" };
            }
            else
            {
                StatusOptions = new() { "pending_review", "approved", "matched", "resolved", "rejected", "cancelled" };
            }
        }

        private void LoadRows()
        {
            int userId = Access.GetUserId(HttpContext)!.Value;
            string connStr = _config.GetConnectionString("DefaultConnection")!;

            using var conn = new SqlConnection(connStr);
            conn.Open();

            string sql;
            if (Tab == "found")
            {
                sql = @"
                    SELECT f.found_id AS id, f.item_name, c.name AS category_name,
                           l.building + ' - ' + ISNULL(l.room, '') AS location_name,
                           f.date_found AS item_date, f.report_status AS status,
                           ISNULL(f.description, '') AS details, f.found_id AS found_ref
                    FROM found_report f
                    JOIN category c ON f.category_id = c.category_id
                    JOIN location l ON f.location_id = l.location_id
                    WHERE f.user_id = @uid";
                if (!string.IsNullOrWhiteSpace(Search))
                    sql += " AND (f.item_name LIKE @q OR CAST(f.found_id AS VARCHAR) LIKE @q)";
                if (!string.IsNullOrWhiteSpace(StatusFilter))
                    sql += " AND f.report_status = @st";
                sql += " ORDER BY f.date_found DESC";
            }
            else if (Tab == "claims")
            {
                sql = @"
                    SELECT cl.claim_id AS id, f.item_name, c.name AS category_name,
                           l.building + ' - ' + ISNULL(l.room, '') AS location_name,
                           cl.claim_date AS item_date, cl.claim_status AS status,
                           cl.claim_details AS details, cl.found_id AS found_ref
                    FROM claim cl
                    JOIN found_report f ON cl.found_id = f.found_id
                    JOIN category c ON f.category_id = c.category_id
                    JOIN location l ON f.location_id = l.location_id
                    WHERE cl.claimant_user_id = @uid";
                if (!string.IsNullOrWhiteSpace(Search))
                    sql += " AND (f.item_name LIKE @q OR CAST(cl.claim_id AS VARCHAR) LIKE @q)";
                if (!string.IsNullOrWhiteSpace(StatusFilter))
                    sql += " AND cl.claim_status = @st";
                sql += " ORDER BY cl.claim_date DESC";
            }
            else
            {
                sql = @"
                    SELECT lr.lost_id AS id, lr.item_name, c.name AS category_name,
                           l.building + ' - ' + ISNULL(l.room, '') AS location_name,
                           lr.date_lost AS item_date, lr.report_status AS status,
                           ISNULL(lr.description, '') AS details, 0 AS found_ref
                    FROM lost_report lr
                    JOIN category c ON lr.category_id = c.category_id
                    JOIN location l ON lr.location_id = l.location_id
                    WHERE lr.user_id = @uid";
                if (!string.IsNullOrWhiteSpace(Search))
                    sql += " AND (lr.item_name LIKE @q OR CAST(lr.lost_id AS VARCHAR) LIKE @q)";
                if (!string.IsNullOrWhiteSpace(StatusFilter))
                    sql += " AND lr.report_status = @st";
                sql += " ORDER BY lr.date_lost DESC";
            }

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@uid", userId);
            if (!string.IsNullOrWhiteSpace(Search))
                cmd.Parameters.AddWithValue("@q", "%" + Search.Trim() + "%");
            if (!string.IsNullOrWhiteSpace(StatusFilter))
                cmd.Parameters.AddWithValue("@st", StatusFilter);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string st = reader["status"].ToString() ?? "";
                bool canModify = st != "resolved" && st != "returned" && st != "cancelled" && st != "archived" && st != "approved" && st != "rejected";
                if (Tab != "claims" && (st == "approved" || st == "matched" || st == "in_storage"))
                    canModify = true;

                Rows.Add(new ReportRow
                {
                    Id = Convert.ToInt32(reader["id"]),
                    ItemName = reader["item_name"].ToString() ?? "",
                    Category = reader["category_name"].ToString() ?? "",
                    Location = reader["location_name"].ToString() ?? "",
                    DateText = Convert.ToDateTime(reader["item_date"]).ToString("dd MMM yyyy"),
                    Status = st,
                    Details = reader["details"].ToString() ?? "",
                    FoundRefId = Convert.ToInt32(reader["found_ref"]),
                    CanModify = canModify
                });
            }
        }

        public class ReportRow
        {
            public int Id { get; set; }
            public string ItemName { get; set; } = "";
            public string Category { get; set; } = "";
            public string Location { get; set; } = "";
            public string DateText { get; set; } = "";
            public string Status { get; set; } = "";
            public string Details { get; set; } = "";
            public int FoundRefId { get; set; }
            public bool CanModify { get; set; }
        }
    }
}
