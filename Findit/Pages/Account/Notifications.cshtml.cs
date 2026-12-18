using System.Data;
using Microsoft.Data.SqlClient;
using Findit.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Pages.Account;

public class NotificationsModel : PageModel
{
    private readonly DB _db;
    public NotificationsModel(DB db) => _db = db;

    public DataTable Notifications { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? SelectedType { get; set; }

    public IActionResult OnGet()
    {
        int? userId = HttpContext.Session.GetInt32("UserId");
        if (userId == null) return RedirectToPage("/Account/SignIn");

        string sql = @"
            SELECT notification_id, type, message, sent_on
            FROM notification
            WHERE user_id = @uid
              AND (@type IS NULL OR @type = '' OR type = @type)
            ORDER BY sent_on DESC";

        Notifications = _db.ExecuteQuery(sql,
            new SqlParameter("@uid", userId.Value),
            new SqlParameter("@type", (object?)SelectedType ?? DBNull.Value));

        return Page();
    }
    // Clear all notifications for the user
    public IActionResult OnPostClear()
    {
        int? userId = HttpContext.Session.GetInt32("UserId");
        if (userId == null) return RedirectToPage("/Account/SignIn");

        _db.ExecuteNonQuery("DELETE FROM notification WHERE user_id = @uid",
            new SqlParameter("@uid", userId.Value));

        return RedirectToPage();
    }
}