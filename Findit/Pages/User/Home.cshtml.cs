using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Findit.Pages.User
{
    public class HomeModel : PageModel
    {
        private readonly IConfiguration _config;

        public HomeModel(IConfiguration config)
        {
            _config = config;
        }

        // the latest reports shown under "Recently reported"
        public List<ReportCard> Recent { get; set; } = new();

        public IActionResult OnGet()
        {
            // only a signed-in Registered User may open this page
            var guard = Access.RequireRole(this, Access.RoleRegisteredUser);
            if (guard != null) return guard;

            using var conn = ReportHelpers.Connect(_config);

            // newest 6 reports, public statuses only (the filter lives inside PublicReportsSql)
            string sql = "SELECT TOP 6 * FROM (" + ReportHelpers.PublicReportsSql + ") AS reports " +
                         "ORDER BY item_date DESC, id DESC";

            using var cmd = new SqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();
            Recent = ReportHelpers.ReadCards(reader);

            return Page();
        }
    }
}
