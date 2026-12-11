using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Helpers
{
    public static class Access
    {
        // session keys - nafs el asma2 elly student A hy7otaha fel sign in
        public const string SessionUserId = "UserId";
        public const string SessionRole = "RoleName";
        public const string SessionUserName = "UserName";

        // roles zy ma hya fel database
        public const string RoleRegisteredUser = "Registered User";
        public const string RoleStaffMember = "Staff Member";
        public const string RoleAdministrator = "Administrator";

        public static int? GetUserId(HttpContext context)
        {
            return context.Session.GetInt32(SessionUserId);
        }

        public static string? GetRole(HttpContext context)
        {
            return context.Session.GetString(SessionRole);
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
            if (role == RoleStaffMember) return "/Staff/Home";
            if (role == RoleAdministrator) return "/Admin/Home";
            return "/Account/SignIn";
        }

        // law msh 3amel login yro7 3la sign in
        public static IActionResult? RequireLogin(PageModel page)
        {
            if (!IsLoggedIn(page.HttpContext))
            {
                return page.RedirectToPage("/Account/SignIn");
            }

            return null;
        }

        // bnt2aked eno 3amel login w el role bta3o masmo7 leh fel saf7a di
        public static IActionResult? RequireRole(PageModel page, params string[] allowedRoles)
        {
            var check = RequireLogin(page);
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
