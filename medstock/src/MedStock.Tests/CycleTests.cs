using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using MedStock.Web.Domain;
using MedStock.Web.Services;

namespace MedStock.Tests;

/// <summary>A stop period: X days on, Y days off (e.g. a contraceptive pill, strips of 21 with a 7-day break).</summary>
public class CycleTests
{
    // 2026-11-30 (Monday): first pill of the current strip. 21 days on: 30 Nov – 20 Dec, stop 21 – 27 Dec, next strip 28 Dec.
    private static readonly DateOnly Anchor = T.D("2026-11-30");

    private static StockInput Pill(string date, decimal units) =>
        T.PerDay(1, date, units, upp: 21) with { EveryFrom = Anchor, CycleOnDays = 21, CycleOffDays = 7 };

    [Theory]
    [InlineData("2026-11-30", 1)] // first day of the strip
    [InlineData("2026-12-20", 1)] // 21st pill
    [InlineData("2026-12-21", 0)] // stop period
    [InlineData("2026-12-27", 0)]
    [InlineData("2026-12-28", 1)] // next strip
    [InlineData("2026-11-29", 0)] // before the anchor: the stop period of the previous cycle
    [InlineData("2026-11-02", 1)] // first day of the previous strip
    public void Only_the_on_days_use_stock(string day, decimal expected) =>
        Assert.Equal(expected, StockCalculator.Usage(Pill("2026-12-07", 50), T.D(day)));

    [Fact]
    public void Days_left_count_the_stop_period_as_calendar_days()
    {
        // End of 7 Dec (pill 8 taken): 13 left in the strip → last pill 20 Dec.
        var r = StockCalculator.Calculate(Pill("2026-12-07", 13), T.D("2026-12-07"), 7);
        Assert.Equal(T.D("2026-12-20"), r.LastDoseDate);
        Assert.Equal(13, r.DaysRemaining);

        // One more strip: 28 Dec – 17 Jan.
        r = StockCalculator.Calculate(Pill("2026-12-07", 34), T.D("2026-12-07"), 7);
        Assert.Equal(T.D("2027-01-17"), r.LastDoseDate);
        Assert.Equal(41, r.DaysRemaining);

        // During the stop week nothing is used.
        Assert.Equal(13m, StockCalculator.Remaining(Pill("2026-12-20", 13), T.D("2026-12-27")));
    }

    [Fact]
    public void Usage_over_months_follows_the_strips()
    {
        // 8 Dec – 1 Mar: 13 (rest of this strip) + 21 (28 Dec – 17 Jan) + 21 (25 Jan – 14 Feb) + 8 (22 Feb – 1 Mar).
        var need = StockCalculator.UsageBetween(Pill("2026-12-07", 0), T.D("2026-12-07"), T.D("2027-03-01"));
        Assert.Equal(13m + 21m + 21m + 8m, need);
    }

    [Fact]
    public void No_doses_and_no_reminders_in_the_stop_period()
    {
        var m = new Medication
        {
            UsageMode = UsageMode.PerDay, PerDay = 1, Moments = [new(new TimeOnly(21, 0), 1)], UnitsPerPackage = 21,
            EveryFrom = Anchor, CycleOnDays = 21, CycleOffDays = 7,
        };
        Assert.Empty(ReminderService.MomentsOn([m], T.D("2026-12-23")));
        Assert.Single(ReminderService.MomentsOn([m], T.D("2026-12-28")));
        Assert.Empty(DoseSchedule.PendingToday(m, new DateTime(2026, 12, 23, 8, 0, 0), new TimeOnly(20, 0)));
        Assert.Single(DoseSchedule.PendingToday(m, new DateTime(2026, 12, 7, 8, 0, 0), new TimeOnly(20, 0)));
    }

    [Fact]
    public void Status_says_where_the_cycle_stands()
    {
        var nl = CultureInfo.GetCultureInfo("nl-BE");
        var m = new Medication { UsageMode = UsageMode.PerDay, PerDay = 1, EveryFrom = Anchor, CycleOnDays = 21, CycleOffDays = 7 };
        var on = Texts.CycleStatus(m, T.D("2026-12-07"), nl)!;
        Assert.StartsWith("Dag 8 van 21 · stopperiode ", on);
        Assert.Contains(Texts.ShortDate(T.D("2026-12-21"), nl), on);
        Assert.EndsWith("opnieuw starten op " + Texts.ShortDate(T.D("2026-12-28"), nl), on);
        Assert.Equal("Stopperiode, dag 3 van 7 · opnieuw starten op " + Texts.ShortDate(T.D("2026-12-28"), nl),
            Texts.CycleStatus(m, T.D("2026-12-23"), nl));

        m.Paused = true;
        Assert.Null(Texts.CycleStatus(m, T.D("2026-12-07"), nl));
        Assert.Null(Texts.CycleStatus(new Medication { UsageMode = UsageMode.PerDay, PerDay = 1 }, T.D("2026-12-07"), nl));
    }

    [Fact]
    public async Task Form_saves_a_stop_period_and_asks_for_a_recount()
    {
        using var f = new AddonWebFactory();
        f.Clock.Now = new DateTime(2026, 12, 7, 10, 0, 0);
        var id = f.WithDb(db =>
        {
            var m = new Medication
            {
                Profile = new Profile { Name = "Wife" }, Name = "Cyclina", Type = MedicationType.Pill, UnitsPerPackage = 28,
                PerDay = 1, Moments = [new(new TimeOnly(21, 0), 1)],
                Snapshots = [new Snapshot { Date = T.D("2026-12-06"), TotalUnits = 48, Reason = SnapshotReason.Initial }],
            };
            db.Medications.Add(m);
            db.SaveChanges();
            return m.Id;
        });
        var c = f.Client(ingressPath: null);
        c.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl-BE");
        var html = WebUtility.HtmlDecode(await c.GetStringAsync($"/Medications/Edit?id={id}"));
        Assert.Contains("Met stopperiode", html);
        Assert.Contains("name=\"Input.Rhythm\" value=\"daily\" checked", html);
        Assert.Contains("name=\"Input.CycleOnDays\" value=\"21\"", html); // pre-filled
        var profileId = f.WithDb(db => db.Medications.Single(m => m.Id == id).ProfileId);
        var snapshotId = f.WithDb(db => db.Snapshots.Where(s => s.MedicationId == id).Max(s => s.Id));
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

        List<KeyValuePair<string, string>> fields =
        [
            new("__RequestVerificationToken", token), new("Input.Id", id.ToString()), new("Input.ExpectedSnapshotId", snapshotId.ToString()),
            new("Input.Profile", profileId.ToString()), new("Input.Name", "Cyclina"), new("Input.Type", "Pill"),
            new("Input.UnitsPerPackage", "21"), new("Input.UsageMode", "PerDay"), new("Input.NotificationsEnabled", "true"),
            new("Input.Moments[0].Time", "21:00"), new("Input.Moments[0].Amount", "1"), new("Input.Every", "1"),
            new("Input.Rhythm", "cycle"), new("Input.CycleOnDays", "21"), new("Input.CycleOffDays", "7"),
        ];

        // The first day of the strip is required.
        var resp = await c.PostAsync("/Medications/Edit", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        fields.Add(new("Input.EveryFrom", "2026-11-30"));
        resp = await c.PostAsync("/Medications/Edit", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.Contains("done=cycle", resp.Headers.Location!.ToString());
        f.WithDb(db =>
        {
            var m = db.Medications.Single(x => x.Id == id);
            Assert.Equal((21, 7, 1, (DateOnly?)Anchor), (m.CycleOnDays, m.CycleOffDays, m.Every, m.EveryFrom));
            Assert.Equal(SnapshotReason.DoseChange, db.Snapshots.Where(s => s.MedicationId == id).OrderByDescending(s => s.Id).First().Reason);
            return 0;
        });

        var detail = WebUtility.HtmlDecode(await c.GetStringAsync(resp.Headers.Location!.ToString()));
        Assert.Contains("Tel de voorraad nu even na", detail);
        Assert.Contains("<details class=\"recount\" open", detail);
        Assert.Contains("Dag 8 van 21", detail);

        // Back to every day: the stop period and its date are cleared.
        fields.RemoveAll(x => x.Key is "Input.Rhythm" or "Input.ExpectedSnapshotId");
        fields.Add(new("Input.Rhythm", "daily"));
        fields.Add(new("Input.ExpectedSnapshotId", f.WithDb(db => db.Snapshots.Where(s => s.MedicationId == id).Max(s => s.Id)).ToString()));
        resp = await c.PostAsync("/Medications/Edit", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        Assert.DoesNotContain("done=cycle", resp.Headers.Location!.ToString());
        f.WithDb(db =>
        {
            var m = db.Medications.Single(x => x.Id == id);
            Assert.Equal((0, 0, 1, (DateOnly?)null), (m.CycleOnDays, m.CycleOffDays, m.Every, m.EveryFrom));
            return 0;
        });
    }
}
