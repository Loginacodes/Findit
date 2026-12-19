using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Findit.Data;
using Findit.Helpers;

namespace Findit.Pages.Admin
{
    // Screen 25 - Item Reports: all lost and found reports with type, category, location, date, status
    public class ItemReportsModel : PageModel
    {
        private readonly AdminData data;

        // Come from the URL (?search=...&type=Lost) - same idea as ssn in the Update video
        [BindProperty(SupportsGet = true)]
        public string? search { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? type { get; set; }

        public DataTable reports { get; set; } = new DataTable();
        public string err_msg { get; set; } = "";

        public ItemReportsModel(DB db)
        {
            data = new AdminData(db);
        }

        public IActionResult OnGet()
        {
            var guard = Access.RequireRole(this, Access.RoleAdministrator);
            if (guard != null) return guard;

            type = AdminData.CleanType(type);
            search = (search ?? "").Trim();
            if (search.Length > 100) search = search.Substring(0, 100);   // same limit as maxlength in the page

            string query = "SELECT * FROM (" + AdminData.AllReports + @") AS r
                            WHERE (@type = '' OR r.type = @type)
                              AND (@search = '' OR r.item_name LIKE '%' + @search + '%'
                                                OR r.category  LIKE '%' + @search + '%'
                                                OR r.location  LIKE '%' + @search + '%'
                                                OR r.room      LIKE '%' + @search + '%')
                            ORDER BY r.report_date DESC, r.report_id DESC";

            reports = data.Read(query, AdminData.P("@type", type), AdminData.P("@search", search));
            err_msg = data.LastError;
            return Page();
        }
    }
}
