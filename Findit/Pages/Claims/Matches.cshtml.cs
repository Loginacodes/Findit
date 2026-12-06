using Findit.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace Findit.Pages.Claims
{
    public class MatchesModel : PageModel
    {
        private readonly IConfiguration _config;

        public MatchesModel(IConfiguration config)
        {
            _config = config;
        }

        [BindProperty(SupportsGet = true)]
        public string StatusFilter { get; set; } = "all"; // all | suggested | confirmed | rejected

        [BindProperty]
        public int SelectedLostId { get; set; }

        [BindProperty]
        public int SelectedFoundId { get; set; }

        [BindProperty]
        public DateTime MatchDate { get; set; } = DateTime.Today;

        public List<OptionItem> LostReports { get; set; } = new();
        public List<OptionItem> FoundReports { get; set; } = new();
        public List<MatchRow> AllMatches { get; set; } = new();

        public IActionResult OnGet()
        {
            // el saf7a di mshtaraka ben el staff w el admin
            var guard = Access.RequireRole(this, Access.RoleStaffMember, Access.RoleAdministrator);
            if (guard != null) return guard;

            LoadDropdowns();
            LoadMatches();
            return Page();
        }

        // create match gdeda b status suggested
        public IActionResult OnPostCreate()
        {
            var guard = Access.RequireRole(this, Access.RoleStaffMember, Access.RoleAdministrator);
            if (guard != null) return guard;

            if (SelectedLostId <= 0 || SelectedFoundId <= 0)
            {
                TempData["ErrorMessage"] = "Please select both a lost report and a found report.";
                return RedirectToPage(new { StatusFilter });
            }

            string connStr = _config.GetConnectionString("DefaultConnection")!;
            using var conn = new SqlConnection(connStr);
            conn.Open();

            // bnt2aked en el match di msh mawgoda abl keda
            using (var chk = new SqlCommand("SELECT COUNT(*) FROM matches WHERE lost_id = @lid AND found_id = @fid", conn))
            {
                chk.Parameters.AddWithValue("@lid", SelectedLostId);
                chk.Parameters.AddWithValue("@fid", SelectedFoundId);
                if ((int)chk.ExecuteScalar()! > 0)
                {
                    TempData["ErrorMessage"] = "This lost and found pair is already matched.";
                    return RedirectToPage(new { StatusFilter });
                }
            }

            using (var ins = new SqlCommand(@"
                INSERT INTO matches (lost_id, found_id, match_date, match_status)
                VALUES (@lid, @fid, @dt, 'suggested')", conn))
            {
                ins.Parameters.AddWithValue("@lid", SelectedLostId);
                ins.Parameters.AddWithValue("@fid", SelectedFoundId);
                ins.Parameters.AddWithValue("@dt", MatchDate.Date);
                ins.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Match created as suggested.";
            return RedirectToPage(new { StatusFilter });
        }

        // confirm aw reject lel match
        public IActionResult OnPostUpdateStatus(int lostId, int foundId, string newStatus)
        {
            var guard = Access.RequireRole(this, Access.RoleStaffMember, Access.RoleAdministrator);
            if (guard != null) return guard;

            if (newStatus != "confirmed" && newStatus != "rejected")
                return RedirectToPage(new { StatusFilter });

            string connStr = _config.GetConnectionString("DefaultConnection")!;
            using var conn = new SqlConnection(connStr);
            conn.Open();

            using (var cmd = new SqlCommand(
                "UPDATE matches SET match_status = @st WHERE lost_id = @lid AND found_id = @fid", conn))
            {
                cmd.Parameters.AddWithValue("@st", newStatus);
                cmd.Parameters.AddWithValue("@lid", lostId);
                cmd.Parameters.AddWithValue("@fid", foundId);
                cmd.ExecuteNonQuery();
            }

            // law confirmed n7adeth el lost_report w neb3at notification l sa7bo
            if (newStatus == "confirmed")
            {
                using (var upLost = new SqlCommand(
                    "UPDATE lost_report SET report_status = 'matched' WHERE lost_id = @lid AND report_status = 'approved'", conn))
                {
                    upLost.Parameters.AddWithValue("@lid", lostId);
                    upLost.ExecuteNonQuery();
                }

                int? ownerId = null;
                string lostName = "";
                using (var getOwner = new SqlCommand("SELECT user_id, item_name FROM lost_report WHERE lost_id = @lid", conn))
                {
                    getOwner.Parameters.AddWithValue("@lid", lostId);
                    using var r = getOwner.ExecuteReader();
                    if (r.Read())
                    {
                        ownerId = Convert.ToInt32(r["user_id"]);
                        lostName = r["item_name"].ToString() ?? "";
                    }
                }

                if (ownerId.HasValue)
                {
                    int nextNotifId;
                    using (var nid = new SqlCommand("SELECT ISNULL(MAX(notification_id), 500) + 1 FROM notification", conn))
                        nextNotifId = Convert.ToInt32(nid.ExecuteScalar());

                    using var insNotif = new SqlCommand(@"
                        INSERT INTO notification (notification_id, type, message, sent_on, user_id)
                        VALUES (@nid, 'potential_match', @msg, GETDATE(), @uid)", conn);
                    insNotif.Parameters.AddWithValue("@nid", nextNotifId);
                    insNotif.Parameters.AddWithValue("@msg", $"A match was confirmed for your lost item: {lostName} (FR-{foundId}).");
                    insNotif.Parameters.AddWithValue("@uid", ownerId.Value);
                    insNotif.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = $"Match updated to {newStatus}.";
            return RedirectToPage(new { StatusFilter });
        }

        private void LoadDropdowns()
        {
            string connStr = _config.GetConnectionString("DefaultConnection")!;
            using var conn = new SqlConnection(connStr);
            conn.Open();

            using (var cmd = new SqlCommand(
                "SELECT lost_id, item_name FROM lost_report WHERE report_status IN ('approved', 'matched', 'pending_review') ORDER BY lost_id DESC", conn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    LostReports.Add(new OptionItem
                    {
                        Id = Convert.ToInt32(r["lost_id"]),
                        Label = $"LR-{r["lost_id"]} — {r["item_name"]}"
                    });
                }
            }

            using (var cmd = new SqlCommand(
                "SELECT found_id, item_name FROM found_report WHERE report_status IN ('approved', 'in_storage') ORDER BY found_id DESC", conn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    FoundReports.Add(new OptionItem
                    {
                        Id = Convert.ToInt32(r["found_id"]),
                        Label = $"FR-{r["found_id"]} — {r["item_name"]}"
                    });
                }
            }
        }

        private void LoadMatches()
        {
            string connStr = _config.GetConnectionString("DefaultConnection")!;
            using var conn = new SqlConnection(connStr);
            conn.Open();

            string sql = @"
                SELECT m.lost_id, lr.item_name AS lost_item,
                       m.found_id, fr.item_name AS found_item,
                       m.match_date, m.match_status
                FROM matches m
                JOIN lost_report lr ON m.lost_id = lr.lost_id
                JOIN found_report fr ON m.found_id = fr.found_id";

            if (StatusFilter == "suggested" || StatusFilter == "confirmed" || StatusFilter == "rejected")
                sql += " WHERE m.match_status = @st";

            sql += " ORDER BY m.match_date DESC";

            using var cmd = new SqlCommand(sql, conn);
            if (StatusFilter == "suggested" || StatusFilter == "confirmed" || StatusFilter == "rejected")
                cmd.Parameters.AddWithValue("@st", StatusFilter);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                AllMatches.Add(new MatchRow
                {
                    LostId = Convert.ToInt32(r["lost_id"]),
                    LostItem = r["lost_item"].ToString() ?? "",
                    FoundId = Convert.ToInt32(r["found_id"]),
                    FoundItem = r["found_item"].ToString() ?? "",
                    MatchDateText = Convert.ToDateTime(r["match_date"]).ToString("dd MMM yyyy"),
                    Status = r["match_status"].ToString() ?? ""
                });
            }
        }

        public class OptionItem
        {
            public int Id { get; set; }
            public string Label { get; set; } = "";
        }

        public class MatchRow
        {
            public int LostId { get; set; }
            public string LostItem { get; set; } = "";
            public int FoundId { get; set; }
            public string FoundItem { get; set; } = "";
            public string MatchDateText { get; set; } = "";
            public string Status { get; set; } = "";
        }
    }
}
