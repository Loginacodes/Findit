using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Findit.Pages.Claims
{
    public class AssignedClaimsModel : PageModel
    {
        private readonly IConfiguration _config;

        public AssignedClaimsModel(IConfiguration config)
        {
            _config = config;
        }

        [BindProperty(SupportsGet = true)]
        public string? Search { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? StatusFilter { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? ClaimDateFilter { get; set; }

        public List<ClaimRow> Claims { get; set; } = new();

        public IActionResult OnGet()
        {
            var guard = Access.RequireRole(this, Access.RoleStaffMember);
            if (guard != null) return guard;

            LoadAssignedClaims();
            return Page();
        }

        private void LoadAssignedClaims()
        {
            int staffId = Access.GetUserId(HttpContext)!.Value;
            string connStr = _config.GetConnectionString("DefaultConnection")!;

            using var conn = new SqlConnection(connStr);
            conn.Open();

            // bengeeb el claims elly mtwaza3a 3la el staff member elly da5el
            string sql = @"
                SELECT cl.claim_id, f.item_name AS found_item, u.name AS claimant_name,
                       cl.claim_date, cl.claim_status
                FROM claim cl
                JOIN found_report f ON cl.found_id = f.found_id
                JOIN users u ON cl.claimant_user_id = u.user_id
                WHERE (cl.assigned_staff_id = @sid OR cl.assigned_staff_id IS NULL)";

            if (!string.IsNullOrWhiteSpace(Search))
                sql += " AND (CAST(cl.claim_id AS VARCHAR) LIKE @q OR f.item_name LIKE @q OR u.name LIKE @q)";
            if (!string.IsNullOrWhiteSpace(StatusFilter))
                sql += " AND cl.claim_status = @st";
            if (ClaimDateFilter.HasValue)
                sql += " AND cl.claim_date = @dt";

            sql += " ORDER BY cl.claim_date DESC, cl.claim_id DESC";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@sid", staffId);
            if (!string.IsNullOrWhiteSpace(Search))
                cmd.Parameters.AddWithValue("@q", "%" + Search.Trim() + "%");
            if (!string.IsNullOrWhiteSpace(StatusFilter))
                cmd.Parameters.AddWithValue("@st", StatusFilter);
            if (ClaimDateFilter.HasValue)
                cmd.Parameters.AddWithValue("@dt", ClaimDateFilter.Value.Date);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                Claims.Add(new ClaimRow
                {
                    ClaimId = Convert.ToInt32(r["claim_id"]),
                    FoundItem = r["found_item"].ToString() ?? "",
                    ClaimantName = r["claimant_name"].ToString() ?? "",
                    ClaimDateText = Convert.ToDateTime(r["claim_date"]).ToString("dd MMM yyyy"),
                    Status = r["claim_status"].ToString() ?? ""
                });
            }
        }

        public class ClaimRow
        {
            public int ClaimId { get; set; }
            public string FoundItem { get; set; } = "";
            public string ClaimantName { get; set; } = "";
            public string ClaimDateText { get; set; } = "";
            public string Status { get; set; } = "";
        }
    }
}
