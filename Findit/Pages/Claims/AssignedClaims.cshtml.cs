using System.Data;
using Findit.Data;
using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Findit.Pages.Claims
{
    // Screen 18 - Assigned Claims (Staff Member)
    public class AssignedClaimsModel : PageModel
    {
        private readonly ClaimsData data;

        public AssignedClaimsModel(DB db)
        {
            data = new ClaimsData(db);
        }

        [BindProperty(SupportsGet = true)]
        public string? Search { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? StatusFilter { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? ClaimDateFilter { get; set; }

        public List<ClaimRow> Claims { get; set; } = new List<ClaimRow>();

        public IActionResult OnGet()
        {
            IActionResult? guard = Access.RequireRole(this, Access.RoleStaffMember);
            if (guard != null) return guard;

            LoadAssignedClaims();
            return Page();
        }

        private void LoadAssignedClaims()
        {
            int staffId = Access.GetUserId(HttpContext)!.Value;

            // Retrieve claims assigned to the signed-in staff member (or unassigned)
            string sql = @"
                SELECT cl.claim_id, f.item_name AS found_item, u.name AS claimant_name,
                       cl.claim_date, cl.claim_status
                FROM claim cl
                JOIN found_report f ON cl.found_id = f.found_id
                JOIN users u ON cl.claimant_user_id = u.user_id
                WHERE (cl.assigned_staff_id = @sid OR cl.assigned_staff_id IS NULL)";

            List<SqlParameter> parameters = new List<SqlParameter>();
            parameters.Add(ClaimsData.P("@sid", staffId));

            if (!string.IsNullOrWhiteSpace(Search))
            {
                string trimmedSearch = Search.Trim();
                if (trimmedSearch.Length > 100)
                {
                    trimmedSearch = trimmedSearch.Substring(0, 100);
                    Search = trimmedSearch;
                }
                sql += " AND (CAST(cl.claim_id AS VARCHAR) LIKE @q OR f.item_name LIKE @q OR u.name LIKE @q)";
                parameters.Add(ClaimsData.P("@q", "%" + trimmedSearch + "%"));
            }
            if (!string.IsNullOrWhiteSpace(StatusFilter))
            {
                sql += " AND cl.claim_status = @st";
                parameters.Add(ClaimsData.P("@st", StatusFilter));
            }
            if (ClaimDateFilter.HasValue)
            {
                sql += " AND cl.claim_date = @dt";
                parameters.Add(ClaimsData.P("@dt", ClaimDateFilter.Value.Date));
            }

            sql += " ORDER BY cl.claim_date DESC, cl.claim_id DESC";

            DataTable dt = data.Read(sql, parameters.ToArray());

            for (int i = 0; i < dt.Rows.Count; i++)
            {
                DataRow r = dt.Rows[i];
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
