using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Findit.Data;
using Findit.Helpers;

namespace Findit.Pages.Admin
{
    // Screen 32 - Statistics: totals of lost, found, successful returns, unresolved; by month and by category
    public class StatisticsModel : PageModel
    {
        private readonly AdminData data;

        // all / year / semester
        [BindProperty(SupportsGet = true)]
        public string? period { get; set; }

        public int lostTotal { get; set; }
        public int foundTotal { get; set; }
        public int returnsTotal { get; set; }
        public int unresolvedTotal { get; set; }

        public DataTable perMonth { get; set; } = new DataTable();
        public DataTable byCategory { get; set; } = new DataTable();
        public int maxMonth { get; set; } = 1;
        public string err_msg { get; set; } = "";

        public StatisticsModel(DB db)
        {
            data = new AdminData(db);
        }

        public IActionResult OnGet()
        {
            var guard = Access.RequireRole(this, Access.RoleAdministrator);
            if (guard != null) return guard;

            if (period != "all" && period != "year") period = "semester";
            DateTime from = StartDate(period);

            // Counters - one ExecuteScalar each (Lab 9 Part 1, 17:10)
            lostTotal = data.Count("SELECT COUNT(*) FROM lost_report WHERE date_lost >= @from", AdminData.P("@from", from));
            foundTotal = data.Count("SELECT COUNT(*) FROM found_report WHERE date_found >= @from", AdminData.P("@from", from));

            // Successful return = an item_return that has a return_date (handover done)
            returnsTotal = data.Count("SELECT COUNT(*) FROM item_return WHERE return_date IS NOT NULL AND return_date >= @from",
                                      AdminData.P("@from", from));

            // Unresolved = reports still open (not resolved / returned / archived / rejected / cancelled)
            unresolvedTotal = data.Count(@"SELECT (SELECT COUNT(*) FROM lost_report
                                                   WHERE report_status IN ('pending_review', 'approved', 'matched') AND date_lost >= @from)
                                                + (SELECT COUNT(*) FROM found_report
                                                   WHERE report_status IN ('pending_review', 'approved', 'in_storage', 'claimed') AND date_found >= @from)",
                                         AdminData.P("@from", from));

            // Reports per month (lost and found side by side)
            perMonth = data.Read(@"SELECT YEAR(d) AS y, MONTH(d) AS m, SUM(is_lost) AS lost, SUM(is_found) AS found
                                   FROM (SELECT date_lost AS d, 1 AS is_lost, 0 AS is_found FROM lost_report WHERE date_lost >= @from
                                         UNION ALL
                                         SELECT date_found, 0, 1 FROM found_report WHERE date_found >= @from) AS x
                                   GROUP BY YEAR(d), MONTH(d)
                                   ORDER BY y, m", AdminData.P("@from", from));

            // By category
            byCategory = data.Read(@"SELECT c.name AS category,
                                        (SELECT COUNT(*) FROM lost_report l
                                         WHERE l.category_id = c.category_id AND l.date_lost >= @from) AS lost,
                                        (SELECT COUNT(*) FROM found_report f
                                         WHERE f.category_id = c.category_id AND f.date_found >= @from) AS found,
                                        (SELECT COUNT(*) FROM item_return r
                                         JOIN claim cl ON cl.claim_id = r.claim_id
                                         JOIN found_report f ON f.found_id = cl.found_id
                                         WHERE f.category_id = c.category_id
                                           AND r.return_date IS NOT NULL AND r.return_date >= @from) AS returned
                                     FROM category c
                                     ORDER BY c.name", AdminData.P("@from", from));

            // Tallest bar, so the other bars can be drawn as a percentage of it
            for (int i = 0; i < perMonth.Rows.Count; i++)
            {
                maxMonth = Math.Max(maxMonth, Convert.ToInt32(perMonth.Rows[i]["lost"]));
                maxMonth = Math.Max(maxMonth, Convert.ToInt32(perMonth.Rows[i]["found"]));
            }

            err_msg = data.LastError;
            return Page();
        }

        // ASSUMPTION about semesters: Fall = September to January, Spring = February to August.
        private static DateTime StartDate(string? period)
        {
            DateTime today = DateTime.Today;
            if (period == "all") return new DateTime(1900, 1, 1);
            if (period == "year") return new DateTime(today.Year, 1, 1);

            if (today.Month >= 9) return new DateTime(today.Year, 9, 1);
            if (today.Month >= 2) return new DateTime(today.Year, 2, 1);
            return new DateTime(today.Year - 1, 9, 1);
        }
    }
}
