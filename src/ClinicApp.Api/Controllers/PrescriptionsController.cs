//JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
using ClinicApp.Api.Sync;
//JJQR - END
using ClinicApp.Api.Auditing;
using ClinicApp.Api.Security;
using ClinicApp.Domain.Entities;
using ClinicApp.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using ClinicApp.Api.Validation;

namespace ClinicApp.Api.Controllers;

public record RxItemInput(
    Guid MedicineId, string GenericName, string Dosage, string Quantity,
    string? Instruction, bool IsControlledSubstance,
    // §16.8 Form 1 — structured Rx-pad fields, all optional.
    string? Timing = null, string? MealRelation = null,
    string? DurationKind = null, int? DurationValue = null, string? Indication = null,
    //JJQR - AI (Oct 31, 2026)
    string? Route = null,
    //JJQR - AI (Nov 20, 2026) - Rx pad "as needed" flag (nullable: older clients omit it)
    bool? AsNeeded = null,
    //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
    Guid? Id = null
    //JJQR - END
    );
//JJQR - END
public record UpsertRxGroupRequest(Guid PatientId, Guid DoctorId, Guid BookingId, List<RxItemInput> Items,
    //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
    Guid? GroupId = null
    //JJQR - END
    );
public record UpsertRxTemplateRequest(Guid DoctorId, string Title, bool IsSystemTemplate, List<RxItemInput> Items,
    //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
    Guid? TemplateId = null
    //JJQR - END
    );
public record FavoriteMedicineInput(Guid MedicineId, string GenericName, string Dosage, string Quantity, string? Instruction,
    //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
    Guid? Id = null
    //JJQR - END
    );

/// <summary>prescription_groups / _line_items / _templates / _template_items /
/// doctor_favorite_medicines (contract §4/§6).</summary>
[ApiController]
[Authorize]
[Route("api")]
public class PrescriptionsController(ClinicAppDbContext db, ActorResolver actors, BuiltInTemplateCopier copier) : ControllerBase
{
    //JJQR - AI (2026-11-29) - why: owner: "the printing on prescriptions should follow what I put first... they get shuffled". Every line of a save used to get the same CreatedAt and a random id, and the reads had no ORDER BY, so the database handed the lines back in whatever order it liked (SQL Server: by the random id). Now each line is stamped one MILLISECOND after the one before it (no new column, no migration; a single tick is not enough because the SQLite copy on the desktop keeps a time only to about 0.1 ms) and every read puts the lines back in that order (in memory: SQLite cannot ORDER BY a DateTimeOffset; the sort is stable, so old rows saved with equal times keep whatever order the database gave them).
    internal static DateTimeOffset LineTime(DateTimeOffset now, int position) => now.AddMilliseconds(position);

    internal static PrescriptionGroup InEnteredOrder(PrescriptionGroup g)
    {
        g.LineItems = g.LineItems.OrderBy(i => i.CreatedAt).ToList();
        return g;
    }

    internal static PrescriptionTemplate InEnteredOrder(PrescriptionTemplate t)
    {
        t.Items = t.Items.OrderBy(i => i.CreatedAt).ToList();
        return t;
    }
    //JJQR - END

    // ── prescription_groups (+ line items) ──────────────────────────────────
    // §6 embed: prescription_groups(bookings(appointment_date, doctors(staff_accounts(full_name)))).
    private IQueryable<PrescriptionGroup> Groups() =>
        db.PrescriptionGroups.AsNoTracking()
            .Include(g => g.LineItems)
            .Include(g => g.Booking).ThenInclude(b => b!.Doctor).ThenInclude(d => d!.StaffAccount);

    [HttpGet("prescription-groups")]
    public async Task<ActionResult<List<PrescriptionGroup>>> GetGroups(
        [FromQuery] Guid? patientId, [FromQuery] Guid? bookingId, [FromQuery] Guid? doctorId, CancellationToken ct)
    {
        var actor = await actors.ResolveAsync(User, ct);
        if (actor.IsPatient)
        {
            if (actor.PatientId is null || (patientId is not null && patientId != actor.PatientId)) return Forbid();
            patientId = actor.PatientId;
        }
        else if (!actor.IsStaffLike) return Forbid();
        //JJQR - AI (Nov 19, 2026) - a Doctor only ever lists their OWN rows: their id replaces whatever ?doctorId= says (Staff / Admin unchanged)
        if (actor.IsDoctor)
        {
            if (actor.StaffId is not { } ownDoctor) return Forbid();
            doctorId = ownDoctor;
        }
        //JJQR - END

        var q = Groups();
        if (patientId is not null) q = q.Where(g => g.PatientId == patientId);
        if (bookingId is not null) q = q.Where(g => g.BookingId == bookingId);
        if (doctorId is not null) q = q.Where(g => g.DoctorId == doctorId);
        var list = await q.OrderByDescending(g => g.CreatedAt).ToListAsync(ct);
        foreach (var g in list) InEnteredOrder(g); //JJQR - AI (2026-11-29) - why: lines in the order the doctor entered them //JJQR - END
        foreach (var pid in list.Select(g => g.PatientId).Distinct().Take(20)) await AccessLog.RecordAsync(db, actor, pid, "Prescriptions", ct); // JJQR - AI (Nov 20, 2026) - PV-5: access log
        return Ok(list);
    }

    [HttpGet("prescription-groups/{id:guid}")]
    public async Task<ActionResult<PrescriptionGroup>> GetGroup(Guid id, CancellationToken ct)
    {
        var g = await Groups().SingleOrDefaultAsync(x => x.GroupId == id, ct);
        if (g is null) return NotFound();
        var actorG = await actors.ResolveAsync(User, ct);
        if (!actorG.CanAccessPatient(g.PatientId)) return NotFound();
        if (actorG.IsDoctor && actorG.StaffId != g.DoctorId) return NotFound(); //JJQR - AI (Nov 22, 2026) - QA high #7: a doctor opens only their own prescriptions //JJQR - END
        await AccessLog.RecordAsync(db, actorG, g.PatientId, "Prescriptions", ct); // JJQR - AI (Nov 20, 2026) - PV-5: access log
        return Ok(InEnteredOrder(g)); //JJQR - AI (2026-11-29) - why: lines in the order the doctor entered them //JJQR - END
    }

    [Authorize(Roles = "Doctor,Admin")]
    [HttpDelete("prescription-groups/{id:guid}")]
    public async Task<IActionResult> DeleteGroup(Guid id, CancellationToken ct)
    {
        var g = await db.PrescriptionGroups.SingleOrDefaultAsync(x => x.GroupId == id, ct);
        if (g is null) return NotFound();
        if (!(await actors.ResolveAsync(User, ct)).ActsAsDoctor(g.DoctorId)) return Forbid();
        db.PrescriptionGroups.Remove(g); // line items cascade
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Upsert the (one) Rx group for a booking + replace its line items.</summary>
    [Authorize(Roles = "Doctor,Admin")]
    [HttpPut("prescription-groups/by-booking/{bookingId:guid}")]
    public async Task<ActionResult<PrescriptionGroup>> UpsertGroupByBooking(Guid bookingId, UpsertRxGroupRequest req, CancellationToken ct)
    {
        // Patient / doctor come from the booking, not the body; a doctor only writes their own visits.
        var ownerBooking = await db.Bookings.AsNoTracking().SingleOrDefaultAsync(b => b.BookingId == bookingId, ct);
        if (ownerBooking is null) return NotFound(new { message = "Booking not found." });
        if (!(await actors.ResolveAsync(User, ct)).ActsAsDoctor(ownerBooking.DoctorId)) return Forbid();
        if (req.PatientId != ownerBooking.PatientId || req.DoctorId != ownerBooking.DoctorId)
            return BadRequest(new { message = "Patient / doctor do not match the booking." });

        //JJQR - AI (Nov 22, 2026) - QA high #6: refuse nonsense lines before anything is touched
        var rxNumber = 0;
        foreach (var line in req.Items)
            if (Rules.RxItem(line, ++rxNumber).Result() is { } invalidLine) return invalidLine;
        //JJQR - END
        var now = DateTimeOffset.UtcNow;
        var g = await db.PrescriptionGroups.Include(x => x.LineItems).SingleOrDefaultAsync(x => x.BookingId == bookingId, ct);
        if (g is null)
        {
            //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
            if (await ClientIds.TakenAsync<PrescriptionGroup>(db, req.GroupId, ct)) return ClientIds.Conflict();
            g = new PrescriptionGroup { GroupId = ClientIds.Use(req.GroupId), BookingId = bookingId, CreatedAt = now };
            //JJQR - END
            db.PrescriptionGroups.Add(g);
        }
        g.PatientId = req.PatientId;
        g.DoctorId = req.DoctorId;
        g.UpdatedAt = now;

        db.PrescriptionLineItems.RemoveRange(g.LineItems);
        var position = 0; //JJQR - AI (2026-11-29) - why: each line one millisecond after the previous = the doctor's order //JJQR - END
        foreach (var i in req.Items)
        {
            db.PrescriptionLineItems.Add(new PrescriptionLineItem
            {
                //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
                Id = await ClientIds.FreshAsync<PrescriptionLineItem>(db, i.Id, ct),
                //JJQR - END
                GroupId = g.GroupId, MedicineId = i.MedicineId,
                GenericName = i.GenericName, Dosage = i.Dosage, Quantity = i.Quantity,
                Instruction = i.Instruction, IsControlledSubstance = i.IsControlledSubstance,
                Timing = i.Timing, MealRelation = i.MealRelation,
                DurationKind = i.DurationKind, DurationValue = i.DurationValue, Indication = i.Indication,
                //JJQR - AI (Oct 31, 2026)
                Route = i.Route,
                //JJQR - END
                //JJQR - AI (Nov 20, 2026)
                AsNeeded = i.AsNeeded,
                //JJQR - END
                CreatedAt = LineTime(now, position++) //JJQR - AI (2026-11-29) - why: was "now" for every line, which lost the order //JJQR - END
            });
        }
        await db.SaveChangesAsync(ct);
        return Ok(InEnteredOrder(await db.PrescriptionGroups.AsNoTracking().Include(x => x.LineItems).SingleAsync(x => x.GroupId == g.GroupId, ct))); //JJQR - AI (2026-11-29) - why: reply in the entered order //JJQR - END
    }

    // ── prescription_templates (+ items) ───────────────────────────────────
    [Authorize(Roles = "Admin,Staff,Doctor")]
    [HttpGet("prescription-templates")]
    public async Task<ActionResult<List<PrescriptionTemplate>>> GetTemplates([FromQuery] Guid? doctorId, CancellationToken ct)
    {
        var actor = await actors.ResolveAsync(User, ct);
        if (actor.IsDoctor)
        {
            // A doctor sees only their own sets + system sets, never another doctor's.
            if (doctorId is not null && !actor.ActsAsDoctor(doctorId.Value)) return Forbid();
            doctorId = actor.StaffId;
        }

        var q = db.PrescriptionTemplates.AsNoTracking().Include(t => t.Items).AsQueryable();
        //JJQR - AI (Nov 19, 2026) - Staff must never read a doctor's private Rx sets: system sets only
        if (actor.IsStaff) q = q.Where(t => t.IsSystemTemplate);
        //JJQR - AI (Nov 20, 2026) A2 — doctor / admin-acting-for-her: copies then only her own non-system rows
        else if (doctorId is not null && actor.ActsAsDoctor(doctorId.Value))
        {
            await copier.EnsureCopiesAsync(doctorId.Value, BuiltInTemplateKind.Rx, ct);
            q = q.Where(t => t.DoctorId == doctorId && !t.IsSystemTemplate);
        }
        else if (doctorId is not null) q = q.Where(t => t.DoctorId == doctorId || t.IsSystemTemplate);
        //JJQR - END
        return Ok((await q.OrderBy(t => t.Title).ToListAsync(ct)).Select(InEnteredOrder).ToList()); //JJQR - AI (2026-11-29) - why: a set's medicines in the order the doctor typed them //JJQR - END
    }

    [Authorize(Roles = "Doctor,Admin")]
    [HttpPost("prescription-templates")]
    public async Task<ActionResult<PrescriptionTemplate>> CreateTemplate(UpsertRxTemplateRequest req, CancellationToken ct)
    {
        var actor = await actors.ResolveAsync(User, ct);
        if (!actor.ActsAsDoctor(req.DoctorId)) return Forbid();
        if (req.IsSystemTemplate && !actor.IsAdmin) return Forbid(); // system sets are Admin-managed

        //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
        if (await ClientIds.TakenAsync<PrescriptionTemplate>(db, req.TemplateId, ct)) return ClientIds.Conflict();
        //JJQR - END
        var now = DateTimeOffset.UtcNow;
        var t = new PrescriptionTemplate
        {
            //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
            TemplateId = ClientIds.Use(req.TemplateId),
            //JJQR - END
            DoctorId = req.DoctorId, Title = req.Title,
            IsSystemTemplate = req.IsSystemTemplate, CreatedAt = now, UpdatedAt = now
        };
        db.PrescriptionTemplates.Add(t);
        var itemPosition = 0; //JJQR - AI (2026-11-29) - why: each item one millisecond after the previous = the doctor's order //JJQR - END
        foreach (var i in req.Items)
            db.PrescriptionTemplateItems.Add(new PrescriptionTemplateItem
            {
                //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
                Id = await ClientIds.FreshAsync<PrescriptionTemplateItem>(db, i.Id, ct),
                //JJQR - END
                TemplateId = t.TemplateId, MedicineId = i.MedicineId,
                GenericName = i.GenericName, Dosage = i.Dosage, Quantity = i.Quantity,
                Instruction = i.Instruction, IsControlledSubstance = i.IsControlledSubstance,
                //JJQR - AI (Nov 19, 2026) - persist the structured Rx-pad fields instead of dropping them
                Timing = i.Timing, MealRelation = i.MealRelation, DurationKind = i.DurationKind,
                DurationValue = i.DurationValue, Indication = i.Indication, Route = i.Route,
                //JJQR - END
                //JJQR - AI (Nov 20, 2026)
                AsNeeded = i.AsNeeded,
                //JJQR - END
                CreatedAt = LineTime(now, itemPosition++) //JJQR - AI (2026-11-29) - why: was "now" for every item //JJQR - END
            });
        await db.SaveChangesAsync(ct);
        return Ok(InEnteredOrder(await db.PrescriptionTemplates.AsNoTracking().Include(x => x.Items).SingleAsync(x => x.TemplateId == t.TemplateId, ct))); //JJQR - AI (2026-11-29) - why: reply in the entered order //JJQR - END
    }

    [Authorize(Roles = "Doctor,Admin")]
    [HttpPut("prescription-templates/{id:guid}")]
    public async Task<ActionResult<PrescriptionTemplate>> UpdateTemplate(Guid id, UpsertRxTemplateRequest req, CancellationToken ct)
    {
        var t = await db.PrescriptionTemplates.Include(x => x.Items).SingleOrDefaultAsync(x => x.TemplateId == id, ct);
        if (t is null) return NotFound();
        var actor = await actors.ResolveAsync(User, ct);
        if (!actor.ActsAsDoctor(t.DoctorId) || ((t.IsSystemTemplate || req.IsSystemTemplate) && !actor.IsAdmin)) return Forbid();

        var now = DateTimeOffset.UtcNow;
        t.Title = req.Title;
        t.IsSystemTemplate = req.IsSystemTemplate;
        t.UpdatedAt = now;
        db.PrescriptionTemplateItems.RemoveRange(t.Items);
        var itemPosition = 0; //JJQR - AI (2026-11-29) - why: each item one millisecond after the previous = the doctor's order //JJQR - END
        foreach (var i in req.Items)
            db.PrescriptionTemplateItems.Add(new PrescriptionTemplateItem
            {
                //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
                Id = await ClientIds.FreshAsync<PrescriptionTemplateItem>(db, i.Id, ct),
                //JJQR - END
                TemplateId = t.TemplateId, MedicineId = i.MedicineId,
                GenericName = i.GenericName, Dosage = i.Dosage, Quantity = i.Quantity,
                Instruction = i.Instruction, IsControlledSubstance = i.IsControlledSubstance,
                //JJQR - AI (Nov 19, 2026) - persist the structured Rx-pad fields instead of dropping them
                Timing = i.Timing, MealRelation = i.MealRelation, DurationKind = i.DurationKind,
                DurationValue = i.DurationValue, Indication = i.Indication, Route = i.Route,
                //JJQR - END
                //JJQR - AI (Nov 20, 2026)
                AsNeeded = i.AsNeeded,
                //JJQR - END
                CreatedAt = LineTime(now, itemPosition++) //JJQR - AI (2026-11-29) - why: was "now" for every item //JJQR - END
            });
        await db.SaveChangesAsync(ct);
        return Ok(InEnteredOrder(await db.PrescriptionTemplates.AsNoTracking().Include(x => x.Items).SingleAsync(x => x.TemplateId == t.TemplateId, ct))); //JJQR - AI (2026-11-29) - why: reply in the entered order //JJQR - END
    }

    [Authorize(Roles = "Doctor,Admin")]
    [HttpDelete("prescription-templates/{id:guid}")]
    public async Task<IActionResult> DeleteTemplate(Guid id, CancellationToken ct)
    {
        var t = await db.PrescriptionTemplates.SingleOrDefaultAsync(x => x.TemplateId == id, ct);
        if (t is null) return NotFound();
        var actor = await actors.ResolveAsync(User, ct);
        if (!actor.ActsAsDoctor(t.DoctorId) || (t.IsSystemTemplate && !actor.IsAdmin)) return Forbid();
        db.PrescriptionTemplates.Remove(t);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // ── doctor_favorite_medicines ─────────────────────────────────────────
    [Authorize(Roles = "Doctor,Admin")]
    [HttpGet("doctor-favorite-medicines")]
    public async Task<ActionResult<List<DoctorFavoriteMedicine>>> GetFavorites([FromQuery] Guid doctorId, CancellationToken ct)
    {
        if (!(await actors.ResolveAsync(User, ct)).ActsAsDoctor(doctorId)) return Forbid();
        return Ok(await db.DoctorFavoriteMedicines.AsNoTracking().Where(f => f.DoctorId == doctorId)
            //JJQR - AI (Nov 19, 2026) - doctor-chosen order first, then name (JSON gains sort_order)
            .OrderBy(f => f.SortOrder).ThenBy(f => f.GenericName).ToListAsync(ct));
            //JJQR - END
    }

    [Authorize(Roles = "Doctor,Admin")]
    [HttpPost("doctor-favorite-medicines")]
    public async Task<ActionResult<DoctorFavoriteMedicine>> AddFavorite([FromQuery] Guid doctorId, FavoriteMedicineInput input, CancellationToken ct)
    {
        if (!(await actors.ResolveAsync(User, ct)).ActsAsDoctor(doctorId)) return Forbid();
        //JJQR - AI (Nov 19, 2026) - new favorites go to the end of the doctor's list
        var last = await db.DoctorFavoriteMedicines.Where(x => x.DoctorId == doctorId).MaxAsync(x => (int?)x.SortOrder, ct) ?? 0;
        //JJQR - END
        //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
        if (await ClientIds.TakenAsync<DoctorFavoriteMedicine>(db, input.Id, ct)) return ClientIds.Conflict();
        //JJQR - END
        var f = new DoctorFavoriteMedicine
        {
            //JJQR - AI (Nov 21, 2026) client-supplied id (offline sync)
            Id = ClientIds.Use(input.Id),
            //JJQR - END
            DoctorId = doctorId, MedicineId = input.MedicineId,
            GenericName = input.GenericName, Dosage = input.Dosage, Quantity = input.Quantity,
            Instruction = input.Instruction, SortOrder = last + 1, CreatedAt = DateTimeOffset.UtcNow
        };
        db.DoctorFavoriteMedicines.Add(f);
        await db.SaveChangesAsync(ct);
        return Ok(f);
    }

    //JJQR - AI (Nov 19, 2026) - PUT /api/doctor-favorite-medicines/order?doctorId= — body {ids:[…]}; own favorites only (403 otherwise, nothing changes)
    [Authorize(Roles = "Doctor,Admin")]
    [HttpPut("doctor-favorite-medicines/order")]
    public async Task<IActionResult> ReorderFavorites([FromQuery] Guid doctorId, OrderInput input, CancellationToken ct)
    {
        if (!(await actors.ResolveAsync(User, ct)).ActsAsDoctor(doctorId)) return Forbid();
        var ids = (input.Ids ?? new()).Distinct().ToList();
        var rows = await db.DoctorFavoriteMedicines.Where(f => ids.Contains(f.Id)).ToListAsync(ct);
        if (rows.Count != ids.Count || rows.Any(f => f.DoctorId != doctorId)) return Forbid();
        for (var i = 0; i < ids.Count; i++) rows.Single(f => f.Id == ids[i]).SortOrder = i + 1;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
    //JJQR - END

    [Authorize(Roles = "Doctor,Admin")]
    [HttpPut("doctor-favorite-medicines/{id:guid}")]
    public async Task<ActionResult<DoctorFavoriteMedicine>> UpdateFavorite(Guid id, FavoriteMedicineInput input, CancellationToken ct)
    {
        var f = await db.DoctorFavoriteMedicines.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (f is null) return NotFound();
        if (!(await actors.ResolveAsync(User, ct)).ActsAsDoctor(f.DoctorId)) return Forbid();
        f.MedicineId = input.MedicineId;
        f.GenericName = input.GenericName;
        f.Dosage = input.Dosage;
        f.Quantity = input.Quantity;
        f.Instruction = input.Instruction;
        await db.SaveChangesAsync(ct);
        return Ok(f);
    }

    [Authorize(Roles = "Doctor,Admin")]
    [HttpDelete("doctor-favorite-medicines/{id:guid}")]
    public async Task<IActionResult> DeleteFavorite(Guid id, CancellationToken ct)
    {
        var f = await db.DoctorFavoriteMedicines.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (f is null) return NotFound();
        if (!(await actors.ResolveAsync(User, ct)).ActsAsDoctor(f.DoctorId)) return Forbid();
        db.DoctorFavoriteMedicines.Remove(f);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
