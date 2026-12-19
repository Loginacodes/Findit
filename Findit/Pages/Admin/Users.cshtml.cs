using System.Data;
using Microsoft.Data.SqlClient;
using System.Text.RegularExpressions;
using Findit.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Pages.Admin;

public class UsersModel : PageModel
{
    private static readonly string[] AllowedStatuses = { "active", "suspended", "deactivated" };

    private readonly DB _db;
    public UsersModel(DB db) => _db = db;

    public DataTable UsersList { get; set; } = new();
    public DataTable RolesList { get; set; } = new();

    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public int? RoleFilter { get; set; }
    [BindProperty(SupportsGet = true)] public string? StatusFilter { get; set; }

    public IActionResult OnGet()
    {
        string? role = HttpContext.Session.GetString("RoleName") ?? HttpContext.Session.GetString("UserRole");
        if (role != "Administrator")
            return RedirectToPage("/Account/SignIn");

        RolesList = _db.ExecuteQuery("SELECT role_id, role_name FROM role ORDER BY role_id");

        string sql = @"
            SELECT u.user_id, u.name, u.email, u.phone, u.account_status, u.role_id, r.role_name
            FROM users u
            JOIN role r ON u.role_id = r.role_id
            WHERE (@search IS NULL OR u.name LIKE '%' + @search + '%' OR u.email LIKE '%' + @search + '%')
              AND (@roleId IS NULL OR u.role_id = @roleId)
              AND (@status IS NULL OR @status = '' OR u.account_status = @status)
            ORDER BY u.user_id";

        UsersList = _db.ExecuteQuery(sql,
            new SqlParameter("@search", string.IsNullOrWhiteSpace(Search) ? DBNull.Value : Search.Trim()),
            new SqlParameter("@roleId", (object?)RoleFilter ?? DBNull.Value),
            new SqlParameter("@status", string.IsNullOrWhiteSpace(StatusFilter) ? DBNull.Value : StatusFilter));

        return Page();
    }

    public IActionResult OnPostChangeStatus(int userId, string? newStatus)
    {
        string? role = HttpContext.Session.GetString("RoleName") ?? HttpContext.Session.GetString("UserRole");
        if (role != "Administrator")
            return RedirectToPage("/Account/SignIn");

        // ---------- Validation ----------
        if (string.IsNullOrWhiteSpace(newStatus) || !AllowedStatuses.Contains(newStatus))
        {
            TempData["UsersError"] = "Invalid account status.";
            return RedirectToPage(new { Search, RoleFilter, StatusFilter });
        }

        // The administrator must not lock his own account.
        if (userId == HttpContext.Session.GetInt32("UserId") && newStatus != "active")
        {
            TempData["UsersError"] = "You cannot suspend or deactivate your own account.";
            return RedirectToPage(new { Search, RoleFilter, StatusFilter });
        }
        // --------------------------------

        int changed = _db.ExecuteNonQuery(
            "UPDATE users SET account_status = @status WHERE user_id = @id",
            new SqlParameter("@status", newStatus),
            new SqlParameter("@id", userId));

        if (changed == 0)
            TempData["UsersError"] = "User not found.";
        else
            TempData["UsersOk"] = $"Account status changed to {newStatus}.";

        return RedirectToPage(new { Search, RoleFilter, StatusFilter });
    }

    public IActionResult OnPostUpdateUser(int userId, string? name, string? phone, int roleId)
    {
        string? role = HttpContext.Session.GetString("RoleName") ?? HttpContext.Session.GetString("UserRole");
        if (role != "Administrator")
            return RedirectToPage("/Account/SignIn");

        string cleanName = name?.Trim() ?? "";
        string cleanPhone = phone?.Trim() ?? "";

        // ---------- Validation ----------
        if (cleanName.Length < 2 || cleanName.Length > 120)
        {
            TempData["UsersError"] = "Name must be between 2 and 120 characters.";
            return RedirectToPage(new { Search, RoleFilter, StatusFilter });
        }

        if (cleanPhone != "" && !Regex.IsMatch(cleanPhone, @"^\+?[0-9]{10,15}$"))
        {
            TempData["UsersError"] = "Phone number must contain 10 to 15 digits only.";
            return RedirectToPage(new { Search, RoleFilter, StatusFilter });
        }

        var roleName = _db.ExecuteScalar(
            "SELECT role_name FROM role WHERE role_id = @roleId",
            new SqlParameter("@roleId", roleId));

        if (roleName == null)
        {
            TempData["UsersError"] = "Selected role does not exist.";
            return RedirectToPage(new { Search, RoleFilter, StatusFilter });
        }

        // The administrator must not remove his own administrator role.
        if (userId == HttpContext.Session.GetInt32("UserId") && roleName.ToString() != "Administrator")
        {
            TempData["UsersError"] = "You cannot change your own administrator role.";
            return RedirectToPage(new { Search, RoleFilter, StatusFilter });
        }
        // --------------------------------

        int changed = _db.ExecuteNonQuery(
            "UPDATE users SET name = @name, phone = @phone, role_id = @roleId WHERE user_id = @id",
            new SqlParameter("@name", cleanName),
            new SqlParameter("@phone", cleanPhone == "" ? DBNull.Value : cleanPhone),
            new SqlParameter("@roleId", roleId),
            new SqlParameter("@id", userId));

        if (changed == 0)
            TempData["UsersError"] = "User not found.";
        else
            TempData["UsersOk"] = "User saved.";

        return RedirectToPage(new { Search, RoleFilter, StatusFilter });
    }
}
