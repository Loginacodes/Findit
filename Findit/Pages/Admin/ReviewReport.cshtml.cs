using System.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Findit.Data;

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

        // From the form
        [BindProperty]
        public string decision { get; set; } = "approved";

        [BindProperty]
        public string? notes { get; set; }

        public DataTable report { get; set; } = new DataTable();
        public DataTable images { get; set; } = new DataTable();
        public DataTable history { get; set; } = new DataTable();
        public string err_msg { get; set; } = "";

        public ReviewReportModel(DB db)
        {
            data = new AdminData(db);
        }

        public void OnGet()
        {
            LoadReport();
        }

        public IActionResult OnPost()
        {
            type = AdminData.CleanType(type);

            if (type == "")
            {
                LoadReport();   // sets the "type is missing" message
                return Page();
            }

            if (decision != "approved" && decision != "rejected" && decision != "flagged")
            {
                err_msg = "Choose Approve, Reject or Flag.";
                LoadReport();
                return Page();
            }

            int? adminId = GetSignedInUserId();
            if (adminId == null)
            {
                err_msg = "You need to sign in as an administrator first.";
                LoadReport();
                return Page();
            }

            if (data.SaveReview(type, id, decision, notes ?? "", adminId.Value))
            {
                return RedirectToPage("/Admin/ReportReviewQueue");
            }

            err_msg = "The review was not saved: " + data.LastError;
            LoadReport();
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

            string location = "loc.building + ISNULL(' / ' + loc.floor, '') + ISNULL(' / ' + loc.room, '') AS location";

            if (type == "Lost")
            {
                report = data.Read(@"SELECT l.lost_id AS report_id, l.item_name, l.description, l.color,
                                            l.date_lost AS report_date, l.report_status,
                                            c.name AS category, " + location + @", u.name AS reported_by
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
                                            c.name AS category, " + location + @", u.name AS reported_by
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
        }

        // ASSUMPTION: Student A saves the signed-in user's id in the session as "UserId".
        // If A used another key, change it here.
        private int? GetSignedInUserId()
        {
            try
            {
                return HttpContext.Session.GetInt32("UserId");
            }
            catch (InvalidOperationException)
            {
                // Session is not turned on in Program.cs yet
                return null;
            }
        }
    }
}
