using Klaverjas.application.Commands;
using Klaverjas.application.Queries;
using static Klaverjas.test.TestHelpers.Fixtures;

namespace Klaverjas.test.Commands;

/// <summary>An evening's results can be entered from the day itself, on Amsterdam's clock (D21).</summary>
public sealed class NietTeVroeg_specs
{
    /// <summary>Sunday 15 November 2026, 23:30 in Amsterdam: half an hour before Wk47.</summary>
    private static readonly DateTime VlakErvoor = new DateTime(2026, 11, 15, 22, 30, 00, DateTimeKind.Utc);

    /// <summary>Monday 16 November 2026, 00:30 in Amsterdam: still Sunday in UTC.</summary>
    private static readonly DateTime DeDagZelf = new DateTime(2026, 11, 15, 23, 30, 00, DateTimeKind.Utc);

    private readonly Speler annie = Lid("Annie de Graaf");

    private async Task<(Result Result, int Avonden)> OpslaanAsync(DateTime nu)
    {
        var avonden = new InMemoryAvondStore();
        var handler = new UitslagOpslaanHandler(avonden, new InMemorySpelerStore(annie), new InMemoryInstellingenStore(), NullLogger<UitslagOpslaanHandler>.Instance);

        using (Clock.SetTimeForCurrentContext(() => nu))
        {
            var regel = new UitslagInvoer { SpelerId = annie.Id, Status = Status.Speelt, Punten = "0", Pitten = "0" };
            var result = await handler.HandleAsync(new UitslagOpslaan { Datum = Wk47, Regels = [regel] });
            return (result, avonden.Alle.Count);
        }
    }

    private async Task<UitslagFormulier> FormulierAsync(DateTime nu)
    {
        var handler = new UitslagOphalenHandler(new InMemoryAvondStore(), new InMemorySpelerStore(annie), new InMemoryInstellingenStore(), new InMemoryVoorbereidingStore());

        using (Clock.SetTimeForCurrentContext(() => nu))
        {
            return (await handler.HandleAsync(new UitslagOphalen { Datum = Wk47 })).Value;
        }
    }

    private async Task<AvondenOverzicht> OverzichtAsync(DateTime nu)
    {
        var avonden = new InMemoryAvondStore(Avond(Wk46, Speelt(annie, 4000)));
        var handler = new AvondenOphalenHandler(avonden, new InMemoryInstellingenStore(), new InMemoryVoorbereidingStore(), new InMemorySpelerStore(annie), new InMemoryOnlineStandStore(), new InMemoryVerzendingStore());

        using (Clock.SetTimeForCurrentContext(() => nu))
        {
            return (await handler.HandleAsync(new AvondenOphalen())).Value;
        }
    }

    [Test]
    public async Task an_evening_still_to_come_cannot_be_saved()
    {
        var (result, opgeslagen) = await OpslaanAsync(VlakErvoor);

        result.Messages.Should().ContainSingle().Which.Message.Should().Contain("nog niet geweest").And.Contain("Deze avond weghalen");
        opgeslagen.Should().Be(0);
    }

    [Test]
    public async Task from_the_day_itself_it_can()
    {
        var (result, opgeslagen) = await OpslaanAsync(DeDagZelf);

        result.IsValid.Should().BeTrue();
        opgeslagen.Should().Be(1);
    }

    [Test]
    public async Task the_entry_screen_knows_whether_the_evening_has_been()
    {
        (await FormulierAsync(VlakErvoor)).NogNietGeweest.Should().BeTrue();
        (await FormulierAsync(DeDagZelf)).NogNietGeweest.Should().BeFalse();
    }

    [Test]
    public async Task the_button_waits_for_the_day_itself()
    {
        var voor = await OverzichtAsync(VlakErvoor);
        voor.VolgendeAvond.Should().Be(Wk47);
        voor.VolgendeKanIngevuld.Should().BeFalse();
        voor.VolgendeBegintSeizoen.Should().BeFalse(because: "it is the same season");

        (await OverzichtAsync(DeDagZelf)).VolgendeKanIngevuld.Should().BeTrue();
    }
}
