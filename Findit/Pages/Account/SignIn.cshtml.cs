using Microsoft.Data.SqlClient;
using Findit.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Pages.Account;

public class SignInModel : PageModel
{
    private readonly DB _db;
    public SignInModel(DB db) => _db = db;
       
    [BindProperty] public string Email { get; set; } = "";
    [BindProperty] public string Password { get; set; } = "";
    public string? ErrorMessage { get; set; }

    public void OnGet(string? logout)
    {
        if (logout == "true") HttpContext.Session.Clear();
    }

    public IActionResult OnPost()
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Please enter your email and password.";
            return Page();
        }

        string sql = @"
            SELECT u.user_id, u.name, u.email, u.account_status, r.role_name
            FROM users u
            JOIN role r ON u.role_id = r.role_id
            WHERE u.email = @email AND u.password_hash = @hash";

        var dt = _db.ExecuteQuery(sql,
            new SqlParameter("@email", Email.Trim()),
            new SqlParameter("@hash", DB.HashPassword(Password)));

        if (dt.Rows.Count == 0)
        {
            ErrorMessage = "Invalid email or password.";
            return Page();
        }

        var row = dt.Rows[0];
        string status = row["account_status"].ToString()!;
        if (status != "active")
        {
            ErrorMessage = $"Your account is {status}. Please contact an administrator.";
            return Page();
        }

        string role = row["role_name"].ToString()!;
        HttpContext.Session.SetInt32("UserId", Convert.ToInt32(row["user_id"]));
        HttpContext.Session.SetString("UserName", row["name"].ToString()!);
        HttpContext.Session.SetString("UserRole", role);
        HttpContext.Session.SetString("RoleName", role);

        return role switch
        {
            "Administrator" => RedirectToPage("/Admin/AdminHome"),
            "Staff Member" => RedirectToPage("/Staff/StaffHome"),
            _ => RedirectToPage("/User/Home")
        };
    }
}