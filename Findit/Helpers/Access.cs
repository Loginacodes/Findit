using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Helpers
{
    public static class Access
    {
        // Session keys shared across the application
        public const string SessionUserId = "UserId";
        public const string SessionRole = "UserRole";
        public const string SessionUserName = "UserName";

        // Role names matching the database role table
        public const string RoleRegisteredUser = "Registered User";
        public const string RoleStaffMember = "Staff Member";
        public const string RoleAdministrator = "Administrator";

        public static int? GetUserId(HttpContext context)
        {
            return context.Session.GetInt32(SessionUserId);
        }

        public static string? GetRole(HttpContext context)
        {
            return context.Session.GetString(SessionRole)
                ?? context.Session.GetString("RoleName");
        }

        public static string? GetUserName(HttpContext context)
        {
            return context.Session.GetString(SessionUserName);
        }

        public static bool IsLoggedIn(HttpContext context)
        {
            return GetUserId(context) != null && !string.IsNullOrEmpty(GetRole(context));
        }

        public static string GetHomePage(string? role)
        {
            if (role == RoleRegisteredUser) return "/User/Home";
            if (role == RoleStaffMember) return "/Staff/StaffHome";
            if (role == RoleAdministrator) return "/Admin/AdminHome";
            return "/Account/SignIn";
        }

        // Redirect signed-out users to Sign In
        public static IActionResult? RequireLogin(PageModel page)
        {
            if (!IsLoggedIn(page.HttpContext))
            {
                return page.RedirectToPage("/Account/SignIn");
            }

            return null;
        }

        // Verify the user is signed in and belongs to one of the allowed roles
        public static IActionResult? RequireRole(PageModel page, params string[] allowedRoles)
        {
            IActionResult? check = RequireLogin(page);
            if (check != null) return check;

            string? currentRole = GetRole(page.HttpContext);
            if (allowedRoles.Length > 0 && !allowedRoles.Contains(currentRole))
            {
                page.TempData["AccessError"] = "You do not have permission to access this page.";
                return page.RedirectToPage(GetHomePage(currentRole));
            }

            return null;
        }
    }
}
