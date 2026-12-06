using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Pages.Admin
{
    // Screen 24 - Administration Workspace: links to every admin function (no database work here)
    public class WorkspaceModel : PageModel
    {
        public class AdminLink
        {
            public string Title { get; set; } = "";
            public string Text { get; set; } = "";
            public string Url { get; set; } = "";
        }

        // TODO: the pages marked "owner: ..." belong to other students.
        // Check their final page names with them and fix the Url if needed.
        public List<AdminLink> links { get; set; } = new List<AdminLink>
        {
            new AdminLink { Title = "All Reports",      Text = "Every lost and found report",            Url = "/Admin/ItemReports" },
            new AdminLink { Title = "Report Review",    Text = "Approve, reject or flag new reports",    Url = "/Admin/ReportReviewQueue" },
            new AdminLink { Title = "Users",            Text = "Accounts, roles and account status",     Url = "/Account/Users" },              // owner: A (screen 28)
            new AdminLink { Title = "Escalated Claims", Text = "Final decision on escalated claims",     Url = "/Staff/EscalatedClaims" },      // owner: D (screen 30)
            new AdminLink { Title = "Matches",          Text = "Lost and found matches",                 Url = "/Claims/Matches" },             // owner: C (screen 17/31)
            new AdminLink { Title = "Categories",       Text = "Item categories",                        Url = "/User/CategoriesLocations" },   // owner: B (screen 29)
            new AdminLink { Title = "Locations",        Text = "Campus buildings, floors and rooms",     Url = "/User/CategoriesLocations" },   // owner: B (screen 29)
            new AdminLink { Title = "Statistics",       Text = "Totals by month and category",           Url = "/Admin/Statistics" },
        };

        public void OnGet()
        {
        }
    }
}
