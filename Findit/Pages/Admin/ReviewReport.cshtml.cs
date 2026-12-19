using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Findit.Data;
using Findit.Helpers;

namespace Findit.Pages.Admin
{
    // Screen 27 - Review Report: approve / reject / flag a report and save a Report Review with notes.
    // Same pattern as EditEmployee in the Update video: id from the URL (SupportsGet),
    // form values with [BindProperty], OnPost saves then RedirectToPage.
    public class ReviewReportModel : PageModel
    {
        private readonly AdminData data;

        // ?type=Lost&id=3  or  ?type=Found&id=7
        [BindProperty(SupportsGet = true)]
        public string? type { get; set; }

        [BindProperty(SupportsGet = true)]
        public int id { get; set; }

        // ?duplicates=true when the "View potential duplicates" button is pressed
        [BindProperty(SupportsGet = true)]
        public bool duplicates { get; set; }

        // From the form
        [BindProperty]
        public string decision { get; set; } = "approved";

        [BindProperty]
        public string? notes { get; set; }

        public DataTable report { get; set; } = new DataTable();
        public DataTable images { get; set; } = new DataTable();
        public DataTable history { get; set; } = new DataTable();
        public DataTable possibleDuplicates { get; set; } = new DataTable();
        public string err_msg { get; set; } = "";

        public ReviewReportModel(DB db)
        {
            data = new AdminData(db);
        }

        public IActionResult OnGet()
        {
            var guard = Access.RequireRole(this, Access.RoleAdministrator);
            if (guard != null) return guard;

            LoadReport();
            return Page();
        }

        public IActionResult OnPost()
        {
            var guard = Access.RequireRole(this, Access.RoleAdministrator);
            if (guard != null) return guard;

            // Wrong type, wrong id or report not found: LoadReport sets the message
            LoadReport();
            if (report.Rows.Count == 0) return Page();

            if (decision != "approved" && decision != "rejected" && decision != "flagged")
            {
                err_msg = "Choose Approve, Reject or Flag.";
                return Page();
            }

            // The browser sends a new line as 2 characters (\r\n) but maxlength counts it as 1
            notes = (notes ?? "").Replace("\r\n", "\n").Trim();
            if (notes.Length > 500)
            {
                err_msg = "Notes can not be more than 500 characters.";
                return Page();
            }

            // RequireRole above already checked that the user is signed in
            int adminId = Access.GetUserId(HttpContext)!.Value;

            if (data.SaveReview(type!, id, decision, notes, adminId))
            {
                return RedirectToPage("/Admin/ReportReviewQueue");
            }

            err_msg = "The review was not saved: " + data.LastError;
            return Page();
        }

        private void LoadReport()
        {
            type = AdminData.CleanType(type);
            if (type == "")
            {
                err_msg = "Report type is missing (use ?type=Lost or ?type=Found).";
                return;
            }

            if (id <= 0)
            {
                err_msg = "Report ID is not valid.";
                return;
            }

            string location = "loc.building AS location, loc.floor, loc.room";

            if (type == "Lost")
            {
                report = data.Read(@"SELECT l.lost_id AS report_id, l.item_name, l.description, l.color,
                                            l.date_lost AS report_date, l.report_status,
                                            l.category_id, c.name AS category, " + location + @", u.name AS reported_by
                                     FROM lost_report l
                                     JOIN category c   ON c.category_id = l.category_id
                                     JOIN location loc ON loc.location_id = l.location_id
                                     JOIN users u      ON u.user_id = l.user_id
                                     WHERE l.lost_id = @id", AdminData.P("@id", id));

                history = data.Read(@"SELECT rr.review_id, u.name AS admin_name, rr.decision, rr.review_date, rr.notes
                                      FROM report_review rr
                                      JOIN users u ON u.user_id = rr.admin_user_id
                                      WHERE rr.lost_id = @id
                                      ORDER BY rr.review_date DESC", AdminData.P("@id", id));
            }
            else
            {
                report = data.Read(@"SELECT f.found_id AS report_id, f.item_name, f.description, f.color,
                                            f.date_found AS report_date, f.report_status,
                                            f.category_id, c.name AS category, " + location + @", u.name AS reported_by
                                     FROM found_report f
                                     JOIN category c   ON c.category_id = f.category_id
                                     JOIN location loc ON loc.location_id = f.location_id
                                     JOIN users u      ON u.user_id = f.user_id
                                     WHERE f.found_id = @id", AdminData.P("@id", id));

                images = data.Read("SELECT image_url FROM found_item_image WHERE found_id = @id ORDER BY image_no",
                                   AdminData.P("@id", id));

                history = data.Read(@"SELECT rr.review_id, u.name AS admin_name, rr.decision, rr.review_date, rr.notes
                                      FROM report_review rr
                                      JOIN users u ON u.user_id = rr.admin_user_id
                                      WHERE rr.found_id = @id
                                      ORDER BY rr.review_date DESC", AdminData.P("@id", id));
            }

            if (report.Rows.Count == 0 && err_msg == "")
                err_msg = data.LastError != "" ? data.LastError : "Report not found.";

            if (duplicates && report.Rows.Count > 0)
                LoadDuplicates(Convert.ToInt32(report.Rows[0]["category_id"]), report.Rows[0]["item_name"].ToString() ?? "");
        }

        // Screen 27 - "View potential duplicates" (also in queries.sql).
        // Other reports of the same type, in the same category, with a similar name
        // (one name contains the other), without the report that is open now.
        private void LoadDuplicates(int catId, string keyword)
        {
            string query = type == "Lost"
                ? @"SELECT l.lost_id AS report_id, l.item_name, l.date_lost AS report_date, l.report_status, u.name AS reported_by
                    FROM lost_report l
                    JOIN users u ON u.user_id = l.user_id
                    WHERE l.category_id = @catId
                      AND l.lost_id <> @id
                      AND (l.item_name LIKE '%' + @keyword + '%' OR @keyword LIKE '%' + l.item_name + '%')
                    ORDER BY l.date_lost DESC"
                : @"SELECT f.found_id AS report_id, f.item_name, f.date_found AS report_date, f.report_status, u.name AS reported_by
                    FROM found_report f
                    JOIN users u ON u.user_id = f.user_id
                    WHERE f.category_id = @catId
                      AND f.found_id <> @id
                      AND (f.item_name LIKE '%' + @keyword + '%' OR @keyword LIKE '%' + f.item_name + '%')
                    ORDER BY f.date_found DESC";

            possibleDuplicates = data.Read(query,
                AdminData.P("@catId", catId),
                AdminData.P("@id", id),
                AdminData.P("@keyword", keyword));
        }
    }
}
