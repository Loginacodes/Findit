using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using Findit.Pages.Models;

namespace Findit.Pages.Staff;

public class RecordRecievedItemModel : PageModel
{
    private readonly string _connectionString;

    public RecordRecievedItemModel(DB db)
    {
        _connectionString = db.con.ConnectionString;
    }

    public string LoggedInStaff { get; set; } = "Staff Member";
    public int StaffUserId { get; set; } = 1;

    public List<ApprovedFoundReport> ApprovedReports { get; set; } = new();
    public List<LocationOption> Locations { get; set; } = new();
    public List<StorageHistoryEntry> StorageHistory { get; set; } = new();

    [BindProperty]
    public int SelectedFoundId { get; set; }

    [BindProperty]
    public int SelectedLocationId { get; set; }

    [BindProperty]
    public DateTime StoredOn { get; set; } = DateTime.Now;

    public string? StatusMessage { get; set; }
    public string? ErrorMessage { get; set; }

    public void OnGet(int? foundId = null)
    {
        LoadPageData();

        if (foundId.HasValue && ApprovedReports.Any(r => r.FoundId == foundId.Value))
        {
            SelectedFoundId = foundId.Value;
        }
        else if (ApprovedReports.Count > 0 && SelectedFoundId == 0)
        {
            SelectedFoundId = ApprovedReports[0].FoundId;
        }
    }

    public IActionResult OnPost()
    {
        if (SelectedFoundId <= 0 || SelectedLocationId <= 0)
        {
            ErrorMessage = "Please select an approved found report and a storage location.";
            LoadPageData();
            return Page();
        }

        try
        {
            using var con = new SqlConnection(_connectionString);
            con.Open();

            using var tx = con.BeginTransaction();

            int nextStorageId;
            const string nextIdSql = "SELECT ISNULL(MAX(storage_id), 0) + 1 FROM storage_record;";
            using (var nextIdCmd = new SqlCommand(nextIdSql, con, tx))
            {
                nextStorageId = Convert.ToInt32(nextIdCmd.ExecuteScalar());
            }

            const string insertSql = @"
                INSERT INTO storage_record (storage_id, stored_on, found_id, location_id, staff_user_id)
                VALUES (@storage_id, @stored_on, @found_id, @location_id, @staff_user_id);";

            using (var insertCmd = new SqlCommand(insertSql, con, tx))
            {
                insertCmd.Parameters.Add("@storage_id", System.Data.SqlDbType.Int).Value = nextStorageId;
                insertCmd.Parameters.Add("@stored_on", System.Data.SqlDbType.DateTime).Value = StoredOn;
                insertCmd.Parameters.Add("@found_id", System.Data.SqlDbType.Int).Value = SelectedFoundId;
                insertCmd.Parameters.Add("@location_id", System.Data.SqlDbType.Int).Value = SelectedLocationId;
                insertCmd.Parameters.Add("@staff_user_id", System.Data.SqlDbType.Int).Value = StaffUserId;
                insertCmd.ExecuteNonQuery();
            }

            const string updateSql = @"
                UPDATE found_report
                SET report_status = 'in_storage'
                WHERE found_id = @found_id;";

            using (var updateCmd = new SqlCommand(updateSql, con, tx))
            {
                updateCmd.Parameters.Add("@found_id", System.Data.SqlDbType.Int).Value = SelectedFoundId;
                updateCmd.ExecuteNonQuery();
            }

            tx.Commit();
            StatusMessage = $"Storage record #{nextStorageId} saved and found report #{SelectedFoundId} marked as in_storage.";
            SelectedFoundId = 0;
        }
        catch (SqlException ex)
        {
            ErrorMessage = $"Database error: {ex.Message}";
        }

        LoadPageData();
        if (ApprovedReports.Count > 0 && SelectedFoundId == 0)
        {
            SelectedFoundId = ApprovedReports[0].FoundId;
        }

        return Page();
    }

    private void LoadPageData()
    {
        ApprovedReports.Clear();
        Locations.Clear();
        StorageHistory.Clear();

        using var con = new SqlConnection(_connectionString);
        con.Open();

        const string staffSql = "SELECT name FROM users WHERE user_id = @user_id;";
        using (var staffCmd = new SqlCommand(staffSql, con))
        {
            staffCmd.Parameters.Add("@user_id", System.Data.SqlDbType.Int).Value = StaffUserId;
            var staffName = staffCmd.ExecuteScalar()?.ToString();
            if (!string.IsNullOrWhiteSpace(staffName))
            {
                LoggedInStaff = staffName;
            }
        }

        const string reportsSql = @"
            SELECT found_id, item_name, date_found, report_status
            FROM found_report
            WHERE report_status = 'approved'
            ORDER BY date_found DESC, found_id DESC;";

        using (var cmd = new SqlCommand(reportsSql, con))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                ApprovedReports.Add(new ApprovedFoundReport(
                    FoundId: Convert.ToInt32(reader["found_id"]),
                    Item: reader["item_name"]?.ToString() ?? "",
                    Date: reader["date_found"] is DateTime dt ? dt.ToString("dd MMM yyyy") : reader["date_found"]?.ToString() ?? "",
                    Status: reader["report_status"]?.ToString() ?? "approved"
                ));
            }
        }

        const string locSql = @"
            SELECT location_id, building, floor, room
            FROM location
            ORDER BY building, floor, room;";

        using (var cmd = new SqlCommand(locSql, con))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                var id = Convert.ToInt32(reader["location_id"]);
                var building = reader["building"]?.ToString() ?? "";
                var floor = reader["floor"]?.ToString() ?? "";
                var room = reader["room"]?.ToString() ?? "";
                var label = string.Join(" - ", new[] { building, floor, room }.Where(s => !string.IsNullOrWhiteSpace(s)));
                Locations.Add(new LocationOption(id, label));
            }
        }

        const string historySql = @"
            SELECT TOP 20
                sr.storage_id,
                sr.found_id,
                fr.item_name,
                l.building,
                l.floor,
                l.room,
                sr.stored_on,
                u.name AS staff_name
            FROM storage_record sr
            INNER JOIN found_report fr ON sr.found_id = fr.found_id
            INNER JOIN location l ON sr.location_id = l.location_id
            INNER JOIN users u ON sr.staff_user_id = u.user_id
            ORDER BY sr.storage_id DESC;";

        using (var cmd = new SqlCommand(historySql, con))
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                var locText = string.Join(" - ", new[]
                {
                    reader["building"]?.ToString(),
                    reader["floor"]?.ToString(),
                    reader["room"]?.ToString()
                }.Where(s => !string.IsNullOrWhiteSpace(s)));

                StorageHistory.Add(new StorageHistoryEntry
                {
                    StorageId = Convert.ToInt32(reader["storage_id"]),
                    FoundId = Convert.ToInt32(reader["found_id"]),
                    Item = reader["item_name"]?.ToString() ?? "",
                    Location = locText,
                    StoredOn = reader["stored_on"] is DateTime sdt ? sdt.ToString("dd MMM yyyy, HH:mm") : reader["stored_on"]?.ToString() ?? "",
                    Staff = reader["staff_name"]?.ToString() ?? LoggedInStaff
                });
            }
        }
    }

    public record ApprovedFoundReport(int FoundId, string Item, string Date, string Status);
    public record LocationOption(int LocationId, string DisplayName);

    public class StorageHistoryEntry
    {
        public int StorageId { get; set; }
        public int FoundId { get; set; }
        public string Item { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string StoredOn { get; set; } = string.Empty;
        public string Staff { get; set; } = string.Empty;
    }
}