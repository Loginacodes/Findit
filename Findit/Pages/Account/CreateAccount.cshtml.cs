using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Findit.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Pages.Account;

public class CreateAccountModel : PageModel
{
    private readonly DB _db;
    public CreateAccountModel(DB db) => _db = db;

    [BindProperty] public string FullName { get; set; } = "";
    [BindProperty] public string Email { get; set; } = "";
    [BindProperty] public string Password { get; set; } = "";
    [BindProperty] public string Phone { get; set; } = "";
    public string? ErrorMessage { get; set; }

    public IActionResult OnPost()
    {
        if (string.IsNullOrWhiteSpace(FullName) || string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Full name, email, and password are required.";
            return Page();
        }
        if (FullName.Trim().Length < 2 || FullName.Trim().Length > 120)
        {
            ErrorMessage = "Full name must be between 2 and 120 characters.";
            return Page();
        }

        if (!Regex.IsMatch(Email.Trim(), @"^[A-Za-z0-9._%+\-]+@zewailcity\.edu\.eg$", RegexOptions.IgnoreCase))
        {
            ErrorMessage = "Please use your university email (example: s-name@zewailcity.edu.eg).";
            return Page();
        }

        if (!string.IsNullOrWhiteSpace(Phone) && !Regex.IsMatch(Phone.Trim(), @"^\+?[0-9]{10,15}$"))
        {
            ErrorMessage = "Phone number must contain 10 to 15 digits only.";
            return Page();
        }

        if (Password.Length < 8 || !Regex.IsMatch(Password, "[A-Za-z]") || !Regex.IsMatch(Password, "[0-9]"))
        {
            ErrorMessage = "Password must be at least 8 characters and contain letters and numbers.";
            return Page();
        }
        var exists = Convert.ToInt32(_db.ExecuteScalar(
            "SELECT COUNT(*) FROM users WHERE email = @email",
            new SqlParameter("@email", Email.Trim())));

        if (exists > 0)
        {
            ErrorMessage = "An account with this email already exists.";
            return Page();
        }
        //linked with role_id 1 for registered user, you can change it based on your requirements
        var roleObj = _db.ExecuteScalar("SELECT role_id FROM role WHERE role_name = 'Registered User'");
        int roleId = roleObj != null ? Convert.ToInt32(roleObj) : 1;
        int newId = _db.GetNextId("users", "user_id");

        string sql = @"
            INSERT INTO users (user_id, name, email, phone, password_hash, account_status, role_id)
            VALUES (@id, @name, @email, @phone, @hash, 'active', @roleId)";
        //insert on database
        _db.ExecuteNonQuery(sql,
            new SqlParameter("@id", newId),
            new SqlParameter("@name", FullName.Trim()),
            new SqlParameter("@email", Email.Trim()),
            new SqlParameter("@phone", string.IsNullOrWhiteSpace(Phone) ? DBNull.Value : Phone.Trim()),
            new SqlParameter("@hash", DB.HashPassword(Password)),
            new SqlParameter("@roleId", roleId));

        return RedirectToPage("/Account/SignIn");
    }
}