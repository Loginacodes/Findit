using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Findit.Data;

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

        public void OnGet()
        {
            // Default values when the link does not send them
            if (tab != "flagged" && tab != "reviewed") tab = "pending";
            if (sort != "oldest") sort = "newest";
            type = AdminData.CleanType(type);

            string tabCondition;
            if (tab == "flagged")
                tabCondition = "lr.decision = 'flagged'";
            else if (tab == "reviewed")
                tabCondition = "lr.decision IN ('approved', 'rejected')";
            else
                tabCondition = "r.report_status = 'pending_review' AND (lr.decision IS NULL OR lr.decision <> 'flagged')";

            string order = sort == "oldest" ? "ASC" : "DESC";

            // OUTER APPLY gets the latest review of each report (if any)
            string query = "SELECT r.*, lr.decision AS last_decision FROM (" + AdminData.AllReports + @") AS r
                            OUTER APPLY (SELECT TOP 1 rr.decision
                                         FROM report_review rr
                                         WHERE (r.type = 'Lost'  AND rr.lost_id  = r.report_id)
                                            OR (r.type = 'Found' AND rr.found_id = r.report_id)
                                         ORDER BY rr.review_date DESC, rr.review_id DESC) AS lr
                            WHERE " + tabCondition + @"
                              AND (@type = '' OR r.type = @type)
                            ORDER BY r.report_date " + order + ", r.report_id " + order;

            reports = data.Read(query, AdminData.P("@type", type));
            err_msg = data.LastError;
        }
    }
}
