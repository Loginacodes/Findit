using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Findit.Data;
using Findit.Helpers;

namespace Findit.Pages.Admin
{
    // Screen 23 - Admin Home: latest activity across lost and found reports
    public class AdminHomeModel : PageModel
    {
        private readonly AdminData data;

        public DataTable latest { get; set; } = new DataTable();
        public int pendingCount { get; set; }
        public int lostCount { get; set; }
        public int foundCount { get; set; }
        public string err_msg { get; set; } = "";

        public AdminHomeModel(DB db)
        {
            data = new AdminData(db);
        }

        public IActionResult OnGet()
        {
            var guard = Access.RequireRole(this, Access.RoleAdministrator);
            if (guard != null) return guard;

            // Counters - ExecuteScalar 
            pendingCount = data.Count(@"SELECT (SELECT COUNT(*) FROM lost_report  WHERE report_status = 'pending_review')
                                             + (SELECT COUNT(*) FROM found_report WHERE report_status = 'pending_review')");
            lostCount = data.Count("SELECT COUNT(*) FROM lost_report");
            foundCount = data.Count("SELECT COUNT(*) FROM found_report");

            // Latest 8 reports (lost + found), newest first
            latest = data.Read("SELECT TOP 8 * FROM (" + AdminData.AllReports + ") AS r ORDER BY r.report_date DESC, r.report_id DESC");

            err_msg = data.LastError;
            return Page();
        }
    }
}
