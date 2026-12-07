using static GemberFit.test.TestHelpers.ModelFixtures;

namespace GemberFit.test.Model;

public sealed class SleepDays_specs
{
    private static readonly DateOnly Friday = Saturday.AddDays(-1);

    [Test]
    public void a_night_belongs_to_the_day_it_ends_on()
    {
        var sleep = SleepDays.Build([Night("n", At(Friday, 23), At(Saturday, 7))], Zone);

        sleep.AsleepMinutes(Saturday).Should().Be(8 * 60);
        sleep.AsleepMinutes(Friday).Should().Be(0);
    }

    [Test]
    public void only_the_asleep_stages_count()
    {
        var sleep = SleepDays.Build(
            [
                Night(
                    "n",
                    At(Friday, 23),
                    At(Saturday, 7),
                    Stage(At(Friday, 23), At(Saturday, 1), 4),
                    Stage(At(Saturday, 1), At(Saturday, 2), 7),
                    Stage(At(Saturday, 2), At(Saturday, 3), 5),
                    Stage(At(Saturday, 3), At(Saturday, 4), 1),
                    Stage(At(Saturday, 4), At(Saturday, 6), 6),
                    Stage(At(Saturday, 6), At(Saturday, 7), 2)),
            ],
            Zone);

        sleep.AsleepMinutes(Saturday).Should().Be(6 * 60);
    }

    [Test]
    public void overlapping_sessions_of_two_apps_count_each_minute_once()
    {
        var sleep = SleepDays.Build([Night("band", At(Friday, 23), At(Saturday, 7)), Night("old-app", At(Saturday, 1), At(Saturday, 8))], Zone);

        sleep.AsleepMinutes(Saturday).Should().Be(9 * 60);
    }

    [Test]
    public void awake_is_outside_every_session()
    {
        var sleep = SleepDays.Build([Night("n", At(Friday, 23), At(Saturday, 7))], Zone);

        sleep.IsAwake(Minutes.Of(At(Saturday, 6, 59))).Should().BeFalse();
        sleep.IsAwake(Minutes.Of(At(Saturday, 7))).Should().BeTrue();
        sleep.IsAwake(Minutes.Of(At(Friday, 22, 59))).Should().BeTrue();
    }
}
