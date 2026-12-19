using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Findit.Pages.User
{
    public class BrowseModel : PageModel
    {
        private readonly IConfiguration _config;

        public BrowseModel(IConfiguration config)
        {
            _config = config;
        }

        // filters (they come from the query string, so the URL can be shared / refreshed)
        [BindProperty(SupportsGet = true)]
        public string? Search { get; set; }

        [BindProperty(Name = "type", SupportsGet = true)]
        public string? ReportType { get; set; }        // Lost | Found | empty = both

        [BindProperty(SupportsGet = true)]
        public int? CategoryId { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? Building { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? DatePeriod { get; set; }        // today | 7 | 30 | 90 | empty = any time

        // data for the dropdowns and the results list
        public List<CategoryRow> Categories { get; set; } = new();
        public List<string> Buildings { get; set; } = new();
        public List<ReportCard> Results { get; set; } = new();

        public IActionResult OnGet()
        {
            // any signed-in role may browse (user, staff, admin)
            var guard = Access.RequireRole(this, Access.RoleRegisteredUser, Access.RoleStaffMember, Access.RoleAdministrator);
            if (guard != null) return guard;

            using var conn = ReportHelpers.Connect(_config);

            Categories = ReportHelpers.LoadCategories(conn);
            Buildings = ReportHelpers.LoadLocations(conn).Select(l => l.Building).Distinct().ToList();

            // start from the public-only union query and add one AND per filter that was filled in
            string sql = "SELECT * FROM (" + ReportHelpers.PublicReportsSql + ") AS reports WHERE 1 = 1";

            bool hasSearch = !string.IsNullOrWhiteSpace(Search);
            bool hasType = ReportType == "Lost" || ReportType == "Found";
            bool hasCategory = CategoryId.HasValue && CategoryId.Value > 0;
            bool hasBuilding = !string.IsNullOrWhiteSpace(Building);
            int? days = ParseDays(DatePeriod);

            if (hasSearch) sql += " AND (item_name LIKE @q OR description LIKE @q)";
            if (hasType) sql += " AND report_type = @type";
            if (hasCategory) sql += " AND category_id = @cat";
            if (hasBuilding) sql += " AND building = @bld";
            if (days.HasValue) sql += " AND item_date >= @since";
            sql += " ORDER BY item_date DESC, id DESC";

            using var cmd = new SqlCommand(sql, conn);
            if (hasSearch) cmd.Parameters.AddWithValue("@q", "%" + Search!.Trim() + "%");
            if (hasType) cmd.Parameters.AddWithValue("@type", ReportType!);
            if (hasCategory) cmd.Parameters.AddWithValue("@cat", CategoryId!.Value);
            if (hasBuilding) cmd.Parameters.AddWithValue("@bld", Building!);
            if (days.HasValue) cmd.Parameters.AddWithValue("@since", DateTime.Today.AddDays(-days.Value));

            using var reader = cmd.ExecuteReader();
            Results = ReportHelpers.ReadCards(reader);

            return Page();
        }

        // "today" -> 0 days back, "7" -> 7 days back, anything else -> no date filter
        private static int? ParseDays(string? period)
        {
            if (period == "today") return 0;
            if (int.TryParse(period, out int d) && d > 0) return d;
            return null;
        }
    }
}
