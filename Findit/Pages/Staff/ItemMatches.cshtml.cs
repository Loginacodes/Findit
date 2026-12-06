using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Findit.Pages.Staff;

public class ItemMatchesModel : PageModel
{
    public string LoggedInStaff { get; set; } = "Staff Member";

    public List<ReportOption> LostReports { get; set; } = new();
    public List<ReportOption> FoundReports { get; set; } = new();
    public List<MatchRecord> Matches { get; set; } = new();

    [BindProperty]
    public string SelectedLostId { get; set; } = string.Empty;

    [BindProperty]
    public string SelectedFoundId { get; set; } = string.Empty;

    [BindProperty]
    public string MatchDate { get; set; } = DateTime.Today.ToString("yyyy-MM-dd");

    public string? StatusMessage { get; set; }

    public void OnGet()
    {
        LoadSampleData();
        if (LostReports.Count > 0) SelectedLostId = LostReports[0].Id;
        if (FoundReports.Count > 0) SelectedFoundId = FoundReports[0].Id;
    }

    public IActionResult OnPostCreate()
    {
        LoadSampleData();

        var lost = LostReports.FirstOrDefault(r => r.Id == SelectedLostId) ?? LostReports.First();
        var found = FoundReports.FirstOrDefault(r => r.Id == SelectedFoundId) ?? FoundReports.First();
        var dateLabel = DateTime.TryParse(MatchDate, out var dt)
            ? dt.ToString("dd MMM yyyy")
            : DateTime.Today.ToString("dd MMM yyyy");

        Matches.Insert(0, new MatchRecord
        {
            LostId = lost.Id,
            LostItem = lost.Item,
            FoundId = found.Id,
            FoundItem = found.Item,
            MatchDate = dateLabel,
            Status = "suggested"
        });

        StatusMessage = $"Suggested match created between {lost.Id} ({lost.Item}) and {found.Id} ({found.Item}).";
        return Page();
    }

    public IActionResult OnPostUpdateStatus(string lostId, string foundId, string newStatus)
    {
        LoadSampleData();

        var target = Matches.FirstOrDefault(m => m.LostId == lostId && m.FoundId == foundId);
        if (target != null && (newStatus == "confirmed" || newStatus == "rejected" || newStatus == "suggested"))
        {
            target.Status = newStatus;
            StatusMessage = $"Match {lostId} / {foundId} updated to {newStatus}.";
        }

        return Page();
    }

    private void LoadSampleData()
    {
        LostReports = new List<ReportOption>
        {
            new("LR-3001", "Black leather wallet"),
            new("LR-3002", "Silver laptop"),
            new("LR-3003", "Blue water bottle"),
            new("LR-3004", "Grey backpack")
        };

        FoundReports = new List<ReportOption>
        {
            new("FR-2001", "Grey backpack"),
            new("FR-2002", "Blue water bottle"),
            new("FR-2003", "Black wallet"),
            new("FR-2004", "Aluminum laptop")
        };

        Matches = new List<MatchRecord>
        {
            new() { LostId = "LR-3001", LostItem = "Black leather wallet", FoundId = "FR-2003", FoundItem = "Black wallet", MatchDate = "02 Dec 2026", Status = "suggested" },
            new() { LostId = "LR-3002", LostItem = "Silver laptop", FoundId = "FR-2004", FoundItem = "Aluminum laptop", MatchDate = "03 Dec 2026", Status = "confirmed" },
            new() { LostId = "LR-3003", LostItem = "Blue water bottle", FoundId = "FR-2002", FoundItem = "Blue water bottle", MatchDate = "04 Dec 2026", Status = "rejected" },
            new() { LostId = "LR-3004", LostItem = "Grey backpack", FoundId = "FR-2001", FoundItem = "Grey backpack", MatchDate = "05 Dec 2026", Status = "suggested" }
        };
    }

    public record ReportOption(string Id, string Item);

    public class MatchRecord
    {
        public string LostId { get; set; } = string.Empty;
        public string LostItem { get; set; } = string.Empty;
        public string FoundId { get; set; } = string.Empty;
        public string FoundItem { get; set; } = string.Empty;
        public string MatchDate { get; set; } = string.Empty;
        public string Status { get; set; } = "suggested";
    }
}