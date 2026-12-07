namespace GemberFit.test.Commands;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class SaveProfile_specs
{
    private readonly InMemoryProfileStore profiles = new InMemoryProfileStore();
    private readonly CountingTrigger trigger = new CountingTrigger();

    [Test]
    public async Task a_new_profile_is_stored_and_asks_for_a_recompute()
    {
        var saved = await Handler().HandleAsync(new SaveProfile { Age = 40, StrengthPerWeek = 3 });

        saved.IsValid.Should().BeTrue();
        profiles.Profile.Should().Be(new Profile { Age = 40, StrengthPerWeek = 3 });
        trigger.Requests.Should().Be(1);
    }

    [Test]
    public async Task the_same_profile_again_changes_nothing()
    {
        await Handler().HandleAsync(new SaveProfile { Age = 40, StrengthPerWeek = 3 });

        await Handler().HandleAsync(new SaveProfile { Age = 40, StrengthPerWeek = 3 });

        profiles.Saves.Should().Be(1);
        trigger.Requests.Should().Be(1);
    }

    [Test]
    public async Task switching_on_equipment_is_a_change_that_asks_for_a_recompute()
    {
        await Handler().HandleAsync(new SaveProfile { Age = 40, StrengthPerWeek = 3 });

        await Handler().HandleAsync(new SaveProfile { Age = 40, StrengthPerWeek = 3, HasBand = true, HasDoorAnchor = true });

        profiles.Profile.Should().Be(new Profile { Age = 40, StrengthPerWeek = 3, HasBand = true, HasDoorAnchor = true });
        trigger.Requests.Should().Be(2, "the recompute makes the plan again (D46)");
    }

    [Test]
    public async Task a_profile_without_equipment_has_none()
    {
        await Handler().HandleAsync(new SaveProfile { Age = 40 });

        Gear.Of(profiles.Profile).Should().Be(Gear.Nothing);
    }

    [TestCase(9, 0, 3)]
    [TestCase(101, 0, 3)]
    [TestCase(40, 119, 3)]
    [TestCase(40, 231, 3)]
    [TestCase(40, 0, 8)]
    [TestCase(40, 0, -1)]
    public async Task values_outside_what_the_app_offers_are_refused(int age, int maxHeartRate, int strength)
    {
        var saved = await Handler().HandleAsync(new SaveProfile { Age = age, MaxHeartRateOverride = maxHeartRate, StrengthPerWeek = strength });

        saved.IsValid.Should().BeFalse();
        profiles.Saves.Should().Be(0);
    }

    [Test]
    public async Task nothing_entered_is_a_valid_profile()
    {
        (await Handler().HandleAsync(new SaveProfile())).IsValid.Should().BeTrue();
    }

    private SaveProfileHandler Handler() => new SaveProfileHandler(profiles, trigger, NullLogger<SaveProfileHandler>.Instance);
}
