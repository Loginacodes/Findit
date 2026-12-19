using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Findit.Data;
using Findit.Helpers;

namespace Findit.Pages.Admin
{
    // Screen 26 - Report Review Queue: tabs pending / flagged / reviewed
    //   pending  = status pending_review and its last review is not "flagged" (or no review yet)
    //   flagged  = its last review decision is "flagged"
    //   reviewed = its last review decision is "approved" or "rejected"
    public class ReportReviewQueueModel : PageModel
    {
        private readonly AdminData data;

        [BindProperty(SupportsGet = true)]
        public string? tab { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? type { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? sort { get; set; }

        public DataTable reports { get; set; } = new DataTable();
        public string err_msg { get; set; } = "";

        public ReportReviewQueueModel(DB db)
        {
            data = new AdminData(db);
        }

        public IActionResult OnGet()
        {
            var guard = Access.RequireRole(this, Access.RoleAdministrator);
            if (guard != null) return guard;

            // Default values when the link does not send them
            if (tab != "flagged" && tab != "reviewed") tab = "pending";
            if (sort != "oldest") sort = "newest";
            type = AdminData.CleanType(type);

            string tabCondition;
            if (tab == "flagged")
                tabCondition = "q.last_decision = 'flagged'";
            else if (tab == "reviewed")
                tabCondition = "q.last_decision IN ('approved', 'rejected')";
            else
                tabCondition = "q.report_status = 'pending_review' AND (q.last_decision IS NULL OR q.last_decision <> 'flagged')";

            string order = sort == "oldest" ? "ASC" : "DESC";

            // Correlated subquery: the decision of the latest review of each report (NULL if no review)
            string query = @"SELECT *
                             FROM (SELECT r.*,
                                          (SELECT TOP 1 rr.decision
                                           FROM report_review AS rr
                                           WHERE (r.type = 'Lost'  AND rr.lost_id  = r.report_id)
                                              OR (r.type = 'Found' AND rr.found_id = r.report_id)
                                           ORDER BY rr.review_date DESC, rr.review_id DESC) AS last_decision
                                   FROM (" + AdminData.AllReports + @") AS r) AS q
                             WHERE " + tabCondition + @"
                               AND (@type = '' OR q.type = @type)
                             ORDER BY q.report_date " + order + ", q.report_id " + order;

            reports = data.Read(query, AdminData.P("@type", type));
            err_msg = data.LastError;
            return Page();
        }
    }
}
