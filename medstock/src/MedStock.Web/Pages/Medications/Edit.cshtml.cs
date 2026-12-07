using MedStock.Web.Data;
using MedStock.Web.Domain;
using MedStock.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace MedStock.Web.Pages.Medications;

/// <summary>One form for new and edit (§3.5).</summary>
public class EditModel(MedStockDb db, MedicationService service, IStringLocalizer<SharedResource> l) : PageModel
{
    public const string NewProfileValue = "new";

    [BindProperty] public MedicationInput Input { get; set; } = new();
    public List<Profile> Profiles { get; private set; } = [];
    public GlobalSettings Global { get; private set; } = new();
    public bool IsNew => Input.Id == 0;
    public string? Conflict { get; private set; }
    public string UnitNamesJson => Texts.NamesJson(System.Globalization.CultureInfo.CurrentUICulture);

    public async Task<IActionResult> OnGetAsync(int? id, int? profileId, string? barcode)
    {
        await LoadAsync();
        if (id is null)
        {
            if (Profiles.Count == 0) return RedirectToPage("/Settings/Profiles", new { next = "new" });
            Input = new MedicationInput
            {
                Profile = (Profiles.FirstOrDefault(p => p.Id == profileId) ?? Profiles[0]).Id.ToString(),
                Barcode = Barcodes.Normalize(barcode),
            };
            return Page();
        }

        var m = await db.Medications.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.Archived);
        if (m is null) return NotFound();
        Input = MedicationInput.From(m, (await service.LatestSnapshotAsync(m.Id))?.Id ?? 0);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadAsync();
        Validate();
        if (!ModelState.IsValid) return Page();

        // A new profile is attached through the navigation property so it is saved in the same SaveChanges as the
        // medication (one transaction, and no database lock held while waiting for the service lock).
        Profile? newProfile = null;
        if (Input.Profile == NewProfileValue)
            newProfile = new Profile
            {
                Name = Input.NewProfileName!.Trim(),
                Color = Settings.ProfilesModel.Palette[Profiles.Count % Settings.ProfilesModel.Palette.Length],
                SortOrder = Profiles.Count == 0 ? 0 : Profiles.Max(x => x.SortOrder) + 1,
            };
        void SetProfile(Medication m)
        {
            if (newProfile is null) m.ProfileId = int.Parse(Input.Profile!);
            else m.Profile = newProfile;
        }

        int id;
        bool cycleStarted = false;
        if (IsNew)
        {
            var m = new Medication();
            SetProfile(m);
            Input.ApplyTo(m);
            m.Barcode = Barcodes.Normalize(Input.Barcode);
            id = await service.CreateAsync(m, Input.OpenUnits ?? 0, Input.SealedPackages ?? 0);
        }
        else
        {
            id = Input.Id;
            try
            {
                await service.UpdateAsync(id, Input.ExpectedSnapshotId, m =>
                {
                    var before = (m.CycleOnDays, m.CycleOffDays, m.EveryFrom);
                    SetProfile(m);
                    Input.ApplyTo(m);
                    cycleStarted = m.CycleOffDays > 0 && before != (m.CycleOnDays, m.CycleOffDays, m.EveryFrom);
                });
            }
            catch (KeyNotFoundException) { return NotFound(); }
            catch (StaleSnapshotException)
            {
                Conflict = l["Conflict"];
                Input.ExpectedSnapshotId = (await service.LatestSnapshotAsync(id))?.Id ?? 0;
                ModelState.Remove($"{nameof(Input)}.{nameof(Input.ExpectedSnapshotId)}");
                Response.StatusCode = StatusCodes.Status409Conflict;
                return Page();
            }
        }
        // A new or changed stop period changes the expected stock (e.g. a workaround with extra units per strip): ask for a recount.
        return cycleStarted
            ? RedirectToPage("/Medications/Details", new { id, done = "cycle" })
            : RedirectToPage("/Medications/Details", new { id });
    }

    private void Validate()
    {
        void Err(string field, string key, params object[] args) =>
            ModelState.AddModelError($"{nameof(Input)}.{field}", l[key, args]);

        if (Input.Profile == NewProfileValue)
        {
            var name = Input.NewProfileName?.Trim();
            if (string.IsNullOrEmpty(name)) Err(nameof(Input.NewProfileName), "Val_Required");
            else if (name.Length > 50) Err(nameof(Input.NewProfileName), "Val_MaxLength", 50);
            else if (Profiles.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
                Err(nameof(Input.NewProfileName), "Profile_NameExists");
        }
        else if (!int.TryParse(Input.Profile, out var pid) || Profiles.All(p => p.Id != pid))
            Err(nameof(Input.Profile), "Val_Required");

        var nameValue = Input.Name?.Trim();
        if (string.IsNullOrEmpty(nameValue)) Err(nameof(Input.Name), "Val_Required");
        else if (nameValue.Length > 100) Err(nameof(Input.Name), "Val_MaxLength", 100);
        if (Input.Strength?.Trim().Length > 50) Err(nameof(Input.Strength), "Val_MaxLength", 50);
        if (Input.UnitsPerPackage is not > 0) Err(nameof(Input.UnitsPerPackage), "Val_Positive");
        for (var i = 0; i < Input.Moments.Count; i++)
            if (Input.Moments[i].Amount < 0) Err($"{nameof(Input.Moments)}[{i}].{nameof(MomentInput.Amount)}", "Val_NonNegative");
        if (Input.UsageMode != UsageMode.AsNeeded)
        {
            if (Input.IsCycle)
            {
                if (Input.CycleOnDays is not (>= 1 and <= 365)) Err(nameof(Input.CycleOnDays), "Val_Range");
                if (Input.CycleOffDays is not (>= 1 and <= 365)) Err(nameof(Input.CycleOffDays), "Val_Range");
                if (Input.EveryFrom is null) Err(nameof(Input.EveryFrom), "Val_Required");
            }
            else if (Input.UsageMode == UsageMode.Weekly || Input.Kind == MedicationInput.EveryN)
            {
                if (Input.Every is < 1 or > 365) Err(nameof(Input.Every), "Val_Range");
                else if (Input.Every > 1 && Input.EveryFrom is null) Err(nameof(Input.EveryFrom), "Val_Required");
            }
        }
        if (Input.Weekly.Length != 7) Input.Weekly = [.. Input.Weekly.Concat(new decimal[7]).Take(7)];
        for (var i = 0; i < 7; i++)
            if (Input.Weekly[i] < 0) Err($"{nameof(Input.Weekly)}[{i}]", "Val_NonNegative");
        if (Input.TakeAlongUnits is <= 0) Err(nameof(Input.TakeAlongUnits), "Val_Positive");
        else if (Input.TakeAlongUnits > Input.UnitsPerPackage) Err(nameof(Input.TakeAlongUnits), "Val_TakeAlongMax");
        if (Input.MinStockUnits < 0) Err(nameof(Input.MinStockUnits), "Val_NonNegative");
        if (Input.AlertDays is < 0 or > 3650) Err(nameof(Input.AlertDays), "Val_Range");
        if (Input.CoverageDays is < 0 or > 3650) Err(nameof(Input.CoverageDays), "Val_Range");
        if (IsNew)
        {
            if (Input.OpenUnits < 0) Err(nameof(Input.OpenUnits), "Val_NonNegative");
            if (Input.SealedPackages < 0) Err(nameof(Input.SealedPackages), "Val_NonNegative");
        }
    }

    private async Task LoadAsync()
    {
        Profiles = await db.Profiles.AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync();
        Global = await db.GlobalSettings.AsNoTracking().SingleAsync();
    }
}

public sealed class MedicationInput
{
    public int Id { get; set; }
    public int ExpectedSnapshotId { get; set; }
    /// <summary>Profile id, or <see cref="EditModel.NewProfileValue"/> to create one in the same POST.</summary>
    public string? Profile { get; set; }
    public string? NewProfileName { get; set; }
    public string? Name { get; set; }
    public string? Strength { get; set; }
    public MedicationType Type { get; set; } = MedicationType.Pill;
    public decimal? UnitsPerPackage { get; set; }
    public decimal? TakeAlongUnits { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool OverTheCounter { get; set; }
    /// <summary>Only for a new medication created from a scan of an unknown code.</summary>
    public string? Barcode { get; set; }
    public UsageMode UsageMode { get; set; } = UsageMode.PerDay;
    /// <summary>Intake moments (PerDay mode); rows without an amount are ignored. Usage per day = their sum.</summary>
    public List<MomentInput> Moments { get; set; } = [new()];
    /// <summary>Index 0 = Monday, regardless of the UI order.</summary>
    public decimal[] Weekly { get; set; } = new decimal[7];
    public TimeOnly? WeeklyTime { get; set; }
    public const string Daily = "daily", EveryN = "every", Cycle = "cycle";
    public static readonly string[] RhythmKinds = [Daily, EveryN, Cycle];

    /// <summary>Rhythm of a daily schedule (PerDay): every day, every N days, or a stop period. Weekly mode uses <see cref="Every"/>.</summary>
    public string? Rhythm { get; set; }
    /// <summary><see cref="Rhythm"/>, or derived from <see cref="Every"/> when the form did not send it.</summary>
    public string Kind => Rhythm is Daily or EveryN or Cycle ? Rhythm : Every > 1 ? EveryN : Daily;
    /// <summary>Every N days (PerDay) or weeks (Weekly).</summary>
    public int? Every { get; set; } = 1;
    /// <summary>Anchor of the rhythm; with a stop period the first dose day of the current cycle (first pill of the strip).</summary>
    public DateOnly? EveryFrom { get; set; }
    /// <summary>Stop period: dose days, then days without (pre-filled with the usual 21/7 of a contraceptive pill).</summary>
    public int? CycleOnDays { get; set; } = 21;
    public int? CycleOffDays { get; set; } = 7;

    public bool IsCycle => UsageMode == UsageMode.PerDay && Kind == Cycle;
    /// <summary>Whether the start date field is needed (initial visibility; the script keeps it in sync).</summary>
    public bool UsesFromDate => UsageMode switch
    {
        UsageMode.PerDay => Kind == Cycle || (Kind == EveryN && Every > 1),
        UsageMode.Weekly => Every > 1,
        _ => false,
    };
    public decimal MinStockUnits { get; set; }
    public int? AlertDays { get; set; }
    public int? CoverageDays { get; set; }
    public bool NotificationsEnabled { get; set; } = true;
    public decimal? OpenUnits { get; set; }
    public int? SealedPackages { get; set; }

    public static MedicationInput From(Medication m, int latestSnapshotId) => new()
    {
        Id = m.Id, ExpectedSnapshotId = latestSnapshotId, Profile = m.ProfileId.ToString(), Name = m.Name,
        Strength = m.Strength, Type = m.Type, UnitsPerPackage = m.UnitsPerPackage, TakeAlongUnits = m.TakeAlongUnits, EndDate = m.EndDate, OverTheCounter = m.OverTheCounter, UsageMode = m.UsageMode,
        Moments = DoseSchedule.MomentsOf(m) is { Count: > 0 } moments
            ? moments.Select(x => new MomentInput { Time = x.Time, Amount = x.Amount }).ToList()
            : [new()],
        Weekly = (decimal[])m.Weekly.Clone(), WeeklyTime = m.WeeklyTime, Every = m.Every, EveryFrom = m.EveryFrom,
        Rhythm = m.CycleOffDays > 0 ? Cycle : m.Every > 1 ? EveryN : Daily,
        CycleOnDays = m.CycleOffDays > 0 ? m.CycleOnDays : 21, CycleOffDays = m.CycleOffDays > 0 ? m.CycleOffDays : 7, MinStockUnits = m.MinStockUnits, AlertDays = m.AlertDays,
        CoverageDays = m.CoverageDays, NotificationsEnabled = m.NotificationsEnabled,
    };

    public void ApplyTo(Medication m)
    {
        m.Name = Name!.Trim();
        m.Strength = string.IsNullOrWhiteSpace(Strength) ? null : Strength.Trim();
        m.Type = Type;
        m.UnitsPerPackage = UnitsPerPackage!.Value;
        m.TakeAlongUnits = TakeAlongUnits;
        m.EndDate = UsageMode == UsageMode.AsNeeded ? null : EndDate;
        m.OverTheCounter = OverTheCounter;
        m.UsageMode = UsageMode;
        // Only the active mode's values are kept, so switching modes back and forth leaves no stale usage behind.
        var moments = Moments.Where(x => x.Amount is > 0).Select(x => new DoseMoment(x.Time, x.Amount!.Value))
            .OrderBy(x => x.Time ?? TimeOnly.MaxValue).ToList();
        m.Moments = UsageMode == UsageMode.PerDay ? moments : [];
        m.PerDay = UsageMode == UsageMode.PerDay ? moments.Sum(x => x.Amount) : 0;
        m.Weekly = UsageMode == UsageMode.Weekly ? (decimal[])Weekly.Clone() : new decimal[7];
        m.WeeklyTime = UsageMode == UsageMode.Weekly ? WeeklyTime : null;
        bool cycle = IsCycle;
        m.Every = UsageMode == UsageMode.AsNeeded || cycle || (UsageMode == UsageMode.PerDay && Kind == Daily) ? 1 : Math.Max(1, Every ?? 1);
        m.CycleOnDays = cycle ? CycleOnDays!.Value : 0;
        m.CycleOffDays = cycle ? CycleOffDays!.Value : 0;
        m.EveryFrom = m.Every > 1 || cycle ? EveryFrom : null;
        m.MinStockUnits = MinStockUnits;
        m.AlertDays = AlertDays;
        m.CoverageDays = CoverageDays;
        m.NotificationsEnabled = NotificationsEnabled;
    }
}

public sealed class MomentInput
{
    public TimeOnly? Time { get; set; }
    public decimal? Amount { get; set; }
}
