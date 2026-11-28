//JJQR - AI (2026-11-29) - why: owner: "the printing on prescriptions should follow what I put first... they get shuffled". Medicines come back in the order the doctor entered them (Z, A, M stays Z, A, M), also after an amend, a reload (GET), rows written by another path, and for Rx sets (templates).
using System.Net;
using System.Text.Json;
using ClinicApp.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ClinicApp.Api.Tests;

[Collection("api")]
public class RxOrderTests(ApiFixture api) : ApiTestBase(api)
{
    private HttpClient DocA() => F.As(W.DoctorA, "Doctor");

    private static object Item(string name) => new Dictionary<string, object?>
    {
        ["medicine_id"] = Guid.NewGuid(), ["generic_name"] = name, ["dosage"] = "500 mg", ["quantity"] = "10",
        ["instruction"] = "1 tab once a day", ["is_controlled_substance"] = false, ["route"] = "PO",
    };

    private static List<string> Names(JsonElement group, string prop = "prescription_line_items") =>
        group.GetProperty(prop).EnumerateArray().Select(i => i.GetProperty("generic_name").GetString()!).ToList();

    private object Body(params string[] names) => new
    {
        patient_id = W.PatientA.RowId, doctor_id = W.DoctorA.RowId, booking_id = W.BookingA,
        items = names.Select(Item).ToArray(),
    };

    [Fact]
    public async Task Medicines_keep_the_entered_order_on_save_reload_and_amend()
    {
        using var a = DocA();
        var res = await a.PutAsync($"/api/prescription-groups/by-booking/{W.BookingA}", ApiFactory.Body(Body("Zinc", "Amoxicillin", "Metformin", "Losartan", "Cetirizine")));
        await ShouldBe(HttpStatusCode.OK, res);
        var saved = await JsonOf(res);
        Assert.Equal(["Zinc", "Amoxicillin", "Metformin", "Losartan", "Cetirizine"], Names(saved));

        // each line has its own time, one after the other (this is what keeps the order in the database)
        var times = saved.GetProperty("prescription_line_items").EnumerateArray().Select(i => i.GetProperty("created_at").GetDateTimeOffset()).ToList();
        Assert.Equal(times.Count, times.Distinct().Count());
        Assert.Equal(times.OrderBy(t => t).ToList(), times);

        // reload: the list for the visit, and the one group by id
        var listed = (await ListOf(await a.GetAsync($"/api/prescription-groups?bookingId={W.BookingA}"))).Single();
        Assert.Equal(["Zinc", "Amoxicillin", "Metformin", "Losartan", "Cetirizine"], Names(listed));
        var one = await JsonOf(await a.GetAsync($"/api/prescription-groups/{saved.GetProperty("group_id").GetGuid()}"));
        Assert.Equal(["Zinc", "Amoxicillin", "Metformin", "Losartan", "Cetirizine"], Names(one));

        // an amend (replace-all) keeps the NEW order
        var again = await a.PutAsync($"/api/prescription-groups/by-booking/{W.BookingA}", ApiFactory.Body(Body("Metformin", "Zinc", "Amoxicillin")));
        await ShouldBe(HttpStatusCode.OK, again);
        Assert.Equal(["Metformin", "Zinc", "Amoxicillin"], Names(await JsonOf(again)));
        var reload = (await ListOf(await a.GetAsync($"/api/prescription-groups?bookingId={W.BookingA}"))).Single();
        Assert.Equal(["Metformin", "Zinc", "Amoxicillin"], Names(reload));
    }

    [Fact]
    public async Task Rows_written_in_any_database_order_are_read_back_by_their_time_not_by_id()
    {
        using var a = DocA();
        var first = await a.PutAsync($"/api/prescription-groups/by-booking/{W.BookingA}", ApiFactory.Body(Body("Seed")));
        await ShouldBe(HttpStatusCode.OK, first);
        var gid = (await JsonOf(first)).GetProperty("group_id").GetGuid();
        var t0 = DateTimeOffset.UtcNow;
        // inserted LAST-first, with ids that sort the other way round (the random-id order SQL Server would hand back)
        var entered = new[] { "Zinc", "Amoxicillin", "Metformin" };
        await WithDb(async db =>
        {
            db.PrescriptionLineItems.RemoveRange(await db.PrescriptionLineItems.Where(l => l.GroupId == gid).ToListAsync());
            for (var i = entered.Length - 1; i >= 0; i--)
                db.PrescriptionLineItems.Add(new PrescriptionLineItem
                {
                    Id = new Guid($"0000000{entered.Length - i}-0000-0000-0000-000000000000"), GroupId = gid, MedicineId = Guid.NewGuid(),
                    GenericName = entered[i], Dosage = "1 mg", Quantity = "1", CreatedAt = t0.AddMilliseconds(i),
                });
            await db.SaveChangesAsync();
            return 0;
        });
        var listed = (await ListOf(await a.GetAsync($"/api/prescription-groups?bookingId={W.BookingA}"))).Single();
        Assert.Equal(["Zinc", "Amoxicillin", "Metformin"], Names(listed));
    }

    [Fact]
    public async Task Old_rows_saved_with_the_same_time_still_all_come_back_in_a_steady_order()
    {
        using var a = DocA();
        var first = await a.PutAsync($"/api/prescription-groups/by-booking/{W.BookingA}", ApiFactory.Body(Body("Seed")));
        var gid = (await JsonOf(first)).GetProperty("group_id").GetGuid();
        var t0 = DateTimeOffset.UtcNow;
        await WithDb(async db =>
        {
            db.PrescriptionLineItems.RemoveRange(await db.PrescriptionLineItems.Where(l => l.GroupId == gid).ToListAsync());
            foreach (var n in new[] { "C", "A", "B" })
                db.PrescriptionLineItems.Add(new PrescriptionLineItem { Id = Guid.NewGuid(), GroupId = gid, MedicineId = Guid.NewGuid(), GenericName = n, Dosage = "1", Quantity = "1", CreatedAt = t0 });
            await db.SaveChangesAsync();
            return 0;
        });
        var one = Names((await ListOf(await a.GetAsync($"/api/prescription-groups?bookingId={W.BookingA}"))).Single());
        var two = Names((await ListOf(await a.GetAsync($"/api/prescription-groups?bookingId={W.BookingA}"))).Single());
        Assert.Equal(3, one.Count);
        Assert.Equal(["A", "B", "C"], one.OrderBy(x => x).ToList());
        Assert.Equal(one, two); // the same order every time (old rows have no entered order to recover)
    }

    [Fact]
    public async Task Rx_set_medicines_keep_the_typed_order_on_create_list_and_edit()
    {
        using var a = DocA();
        var res = await a.PostAsync("/api/prescription-templates", ApiFactory.Body(new
        {
            doctor_id = W.DoctorA.RowId, title = "Order kit", is_system_template = false,
            items = new[] { "Zinc", "Amoxicillin", "Metformin" }.Select(Item).ToArray(),
        }));
        await ShouldBe(HttpStatusCode.OK, res);
        var created = await JsonOf(res);
        var id = created.GetProperty("template_id").GetGuid();
        Assert.Equal(["Zinc", "Amoxicillin", "Metformin"], Names(created, "prescription_template_items"));
        var listed = (await ListOf(await a.GetAsync("/api/prescription-templates"))).Single(t => t.GetProperty("template_id").GetGuid() == id);
        Assert.Equal(["Zinc", "Amoxicillin", "Metformin"], Names(listed, "prescription_template_items"));
        var put = await a.PutAsync($"/api/prescription-templates/{id}", ApiFactory.Body(new
        {
            doctor_id = W.DoctorA.RowId, title = "Order kit", is_system_template = false,
            items = new[] { "Metformin", "Zinc", "Amoxicillin" }.Select(Item).ToArray(),
        }));
        await ShouldBe(HttpStatusCode.OK, put);
        Assert.Equal(["Metformin", "Zinc", "Amoxicillin"], Names(await JsonOf(put), "prescription_template_items"));
    }
}
//JJQR - END
