using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Pages.Staff;

public class RecordRecievedItemModel : PageModel
{
    public string LoggedInStaff { get; set; } = "Staff Member";

    public List<ApprovedFoundReport> ApprovedReports { get; set; } = new();
    public List<StorageHistoryEntry> StorageHistory { get; set; } = new();

    [BindProperty]
    public string SelectedFoundId { get; set; } = string.Empty;

    [BindProperty]
    public string Building { get; set; } = string.Empty;

    [BindProperty]
    public string FloorRoom { get; set; } = string.Empty;

    [BindProperty]
    public string StoredOn { get; set; } = DateTime.Now.ToString("yyyy-MM-ddTHH:mm");

    public string? StatusMessage { get; set; }

    public void OnGet(string? foundId = null)
    {
        LoadSampleData();

        if (!string.IsNullOrWhiteSpace(foundId) && ApprovedReports.Any(r => r.FoundId == foundId))
        {
            SelectedFoundId = foundId;
        }
        else if (ApprovedReports.Count > 0)
        {
            SelectedFoundId = ApprovedReports[0].FoundId;
        }
    }

    public IActionResult OnPost()
    {
        LoadSampleData();

        var chosen = ApprovedReports.FirstOrDefault(r => r.FoundId == SelectedFoundId);
        var itemName = chosen?.Item ?? "Selected item";
        var foundId = chosen?.FoundId ?? "FR-0000";

        var formattedDate = DateTime.TryParse(StoredOn, out var parsed)
            ? parsed.ToString("dd MMM yyyy, HH:mm")
            : StoredOn;

        var locationText = string.IsNullOrWhiteSpace(FloorRoom)
            ? Building
            : $"{Building} - {FloorRoom}";

        StorageHistory.Insert(0, new StorageHistoryEntry
        {
            StorageId = $"ST-{100 + StorageHistory.Count + 1}",
            FoundId = foundId,
            Item = itemName,
            Location = string.IsNullOrWhiteSpace(locationText) ? "Main Storage" : locationText,
            StoredOn = string.IsNullOrWhiteSpace(formattedDate) ? "06 Dec 2026" : formattedDate,
            Staff = LoggedInStaff
        });

        StatusMessage = $"Preview updated: {foundId} ({itemName}) marked as in_storage.";
        return Page();
    }

    private void LoadSampleData()
    {
        ApprovedReports = new List<ApprovedFoundReport>
        {
            new("FR-2001", "Grey backpack", "02 Nov 2026", "approved"),
            new("FR-2002", "Blue water bottle", "30 Oct 2026", "approved"),
            new("FR-2003", "Student ID card", "01 Nov 2026", "approved"),
            new("FR-2004", "Black umbrella", "03 Nov 2026", "approved"),
            new("FR-2005", "Wireless earbuds case", "04 Nov 2026", "approved")
        };

        StorageHistory = new List<StorageHistoryEntry>
        {
            new() { StorageId = "ST-101", FoundId = "FR-1998", Item = "Blue university textbook", Location = "Main Library - Room 104", StoredOn = "28 Oct 2026", Staff = "Alex Rivera" },
            new() { StorageId = "ST-102", FoundId = "FR-1999", Item = "Black leather wallet", Location = "Student Center - Vault B", StoredOn = "29 Oct 2026", Staff = "Alex Rivera" },
            new() { StorageId = "ST-103", FoundId = "FR-2000", Item = "Silver laptop charger", Location = "Engineering Bldg - Locker 12", StoredOn = "01 Nov 2026", Staff = "Jordan Patel" }
        };
    }

    public record ApprovedFoundReport(string FoundId, string Item, string Date, string Status);

    public class StorageHistoryEntry
    {
        public string StorageId { get; set; } = string.Empty;
        public string FoundId { get; set; } = string.Empty;
        public string Item { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string StoredOn { get; set; } = string.Empty;
        public string Staff { get; set; } = string.Empty;
    }
}